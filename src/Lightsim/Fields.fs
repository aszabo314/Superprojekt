namespace Lightsim

// Sums over the lights at d = 1; they change only with the columns.
type ColStats =
    { ASum : float[]       // per texel: sum over j of Adir + Aind
      BSum : float[]       // per texel: sum over j of Blk
      S : float[] }        // per light: sum over i of a_i · Adir

type ZoneStat =
    { Zone : int
      Area : float
      Target : float
      Mean : float
      Min : float
      Uniformity : float
      Fulfilled : float      // share of the area with E >= Tgt
      Power : float          // allocated W
      Overshoot : float }    // W

type Fields =
    { Edir : float[]; Eind : float[]; E : float[]
      Zone : int[]           // zone index per texel, -1 = no target (or invalid)
      Tgt : float[]          // 0 = no target
      Targets : int[]        // indices of the target texels
      Gdim : float[]; Gocc : float[]; Gboth : float[]
      Cause : int[]          // -1 no target, 0 no deficit, 1 DIM, 2 OCC, 3 DIM_OCC, 4 COVERAGE
      Status : int[]         // -1 no target, 0 UNMET, 1 BINDING, 2 SLACK
      C : float[]            // cost density W/m²
      Over : float[]; Off : float[]
      P : float[]            // W per light
      PTotal : float; PNeed : float; POver : float; POff : float
      BySurface : float[]    // W on floor, walls, ceiling, box tops, box sides
      LightNeed : float[]; LightOver : float[]; LightOff : float[]
      Util : float[]
      Removal : int[]        // target texels that fall below target without the light
      Zones : ZoneStat[]
      Fulfilment : float
      WorstZone : int }

module Fields =

    let lightPowers (s : SceneState) : float[] =
        s.Lights |> Array.map (fun l -> Emission.power (Catalog.lightType l.Type) l.D)

    let investment (s : SceneState) =
        s.Lights |> Array.sumBy (fun l -> (Catalog.lightType l.Type).Price)

    let dims (s : SceneState) = s.Lights |> Array.map (fun l -> l.D)

    let colStats (l : Layout) (cols : Columns[]) : ColStats =
        let n = l.N
        let asum = Array.zeroCreate<float> n
        let bsum = Array.zeroCreate<float> n
        let s = Array.zeroCreate<float> cols.Length
        for j in 0 .. cols.Length - 1 do
            let adir = cols.[j].Adir
            let aind = cols.[j].Aind
            let blk = cols.[j].Blk
            let mutable acc = 0.0
            for i in 0 .. n - 1 do
                let a = float adir.[i]
                asum.[i] <- asum.[i] + a + float aind.[i]
                bsum.[i] <- bsum.[i] + float blk.[i]
                acc <- acc + l.Area.[i] * a
            s.[j] <- acc
        { ASum = asum; BSum = bsum; S = s }

    let met (e : float) (tgt : float) = e >= tgt * (1.0 - MET_TOL)

    // First match wins: 1 DIM, 2 OCC, 3 DIM_OCC, 4 COVERAGE; 0 = no deficit.
    let causeOf (e : float) (tgt : float) (gdim : float) (gocc : float) (gboth : float) : int =
        if met e tgt then 0
        else
            let deficit = tgt - e
            if gdim >= deficit then 1
            elif gocc >= deficit then 2
            elif gboth >= deficit then 3
            else 4

    let statusOf (e : float) (tgt : float) : int =
        if not (met e tgt) then 0
        elif e <= tgt * (1.0 + BINDING_TOL) then 1
        else 2

    // edir, eind, gocc += dd · column and c += dk · Adir. Clamped at 0: a sum
    // that is stepped back to zero keeps a rounding residue of either sign.
    let private addLight (n : int) (col : Columns) (dd : float) (dk : float)
                         (edir : float[]) (eind : float[]) (gocc : float[]) (c : float[]) =
        let adir = col.Adir
        if dd <> 0.0 then
            let aind = col.Aind
            let blk = col.Blk
            for i in 0 .. n - 1 do
                let a = float adir.[i]
                edir.[i] <- max 0.0 (edir.[i] + dd * a)
                eind.[i] <- max 0.0 (eind.[i] + dd * float aind.[i])
                gocc.[i] <- max 0.0 (gocc.[i] + dd * float blk.[i])
                c.[i] <- max 0.0 (c.[i] + dk * a)
        elif dk <> 0.0 then
            for i in 0 .. n - 1 do
                c.[i] <- max 0.0 (c.[i] + dk * float adir.[i])

    let private costPerLux (stats : ColStats) (j : int) (watt : float) =
        if stats.S.[j] > 0.0 then watt / stats.S.[j] else 0.0

    // Everything that is per texel, per zone or per light once the sums exist.
    let private finish (s : SceneState) (l : Layout) (cols : Columns[]) (stats : ColStats) (p : float[])
                       (edir : float[]) (eind : float[]) (gocc : float[]) (c : float[]) : Fields =
        let n = l.N
        let nl = cols.Length
        let e = Array.zeroCreate<float> n
        let gdim = Array.zeroCreate<float> n
        let gboth = Array.zeroCreate<float> n
        let zone = Layout.zoneOfTexels s l
        let tgt = Array.zeroCreate<float> n
        let cause = Array.create n -1
        let status = Array.create n -1
        let over = Array.zeroCreate<float> n
        let off = Array.zeroCreate<float> n
        let bySurface = Array.zeroCreate<float> 5
        let faceSurface = l.Faces |> Array.map (fun f -> f.Surface)
        let nz = s.Zones.Length
        let zArea = Array.zeroCreate<float> nz
        let zSum = Array.zeroCreate<float> nz
        let zMin = Array.create nz infinity
        let zMet = Array.zeroCreate<float> nz
        let zPower = Array.zeroCreate<float> nz
        let zOver = Array.zeroCreate<float> nz
        let targets = ResizeArray<int>()
        let mutable pNeed = 0.0
        let mutable pOver = 0.0
        let mutable pOff = 0.0
        // need-factor min(1, Tgt/E) per texel, 0 off-target: reused per light below
        let factor = Array.zeroCreate<float> n
        for i in 0 .. n - 1 do
            let ei = edir.[i] + eind.[i]
            e.[i] <- ei
            gdim.[i] <- max 0.0 (stats.ASum.[i] - ei)
            gboth.[i] <- max 0.0 (stats.ASum.[i] + stats.BSum.[i] - ei)
            if l.Valid.[i] then
                let a = l.Area.[i]
                bySurface.[faceSurface.[l.FaceOf.[i]]] <- bySurface.[faceSurface.[l.FaceOf.[i]]] + a * c.[i]
                let z = zone.[i]
                if z >= 0 then
                    let t = s.Zones.[z].Target
                    tgt.[i] <- t
                    targets.Add i
                    cause.[i] <- causeOf ei t gdim.[i] gocc.[i] gboth.[i]
                    status.[i] <- statusOf ei t
                    let f = if ei <= 0.0 then 0.0 elif t >= ei then 1.0 else t / ei
                    factor.[i] <- f
                    let need = c.[i] * f
                    over.[i] <- c.[i] - need
                    pNeed <- pNeed + a * need
                    pOver <- pOver + a * over.[i]
                    zArea.[z] <- zArea.[z] + a
                    zSum.[z] <- zSum.[z] + a * ei
                    if ei < zMin.[z] then zMin.[z] <- ei
                    if met ei t then zMet.[z] <- zMet.[z] + a
                    zPower.[z] <- zPower.[z] + a * c.[i]
                    zOver.[z] <- zOver.[z] + a * over.[i]
                else
                    off.[i] <- c.[i]
                    pOff <- pOff + a * c.[i]
        let targets = targets.ToArray()
        let lightNeed = Array.zeroCreate<float> nl
        let lightOver = Array.zeroCreate<float> nl
        let lightOff = Array.zeroCreate<float> nl
        let util = Array.zeroCreate<float> nl
        let removal = Array.zeroCreate<int> nl
        for j in 0 .. nl - 1 do
            let adir = cols.[j].Adir
            let aind = cols.[j].Aind
            let dj = s.Lights.[j].D
            let mutable needShare = 0.0
            let mutable tgtShare = 0.0
            let mutable fall = 0
            for i in targets do
                let w = l.Area.[i] * float adir.[i]
                needShare <- needShare + w * factor.[i]
                tgtShare <- tgtShare + w
                if met e.[i] tgt.[i] && not (met (e.[i] - dj * (float adir.[i] + float aind.[i])) tgt.[i]) then fall <- fall + 1
            removal.[j] <- fall
            if stats.S.[j] > 0.0 then
                lightNeed.[j] <- p.[j] * needShare / stats.S.[j]
                lightOver.[j] <- p.[j] * (tgtShare - needShare) / stats.S.[j]
                lightOff.[j] <- p.[j] - lightNeed.[j] - lightOver.[j]
                util.[j] <- if p.[j] > 0.0 then lightNeed.[j] / p.[j] else 0.0
        let zones =
            Array.init nz (fun z ->
                let mean = if zArea.[z] > 0.0 then zSum.[z] / zArea.[z] else 0.0
                let mn = if zArea.[z] > 0.0 then zMin.[z] else 0.0
                { Zone = z; Area = zArea.[z]; Target = s.Zones.[z].Target; Mean = mean; Min = mn
                  Uniformity = (if mean > 0.0 then mn / mean else 0.0)
                  Fulfilled = (if zArea.[z] > 0.0 then zMet.[z] / zArea.[z] else 1.0)
                  Power = zPower.[z]; Overshoot = zOver.[z] })
        let areaAll = Array.sum zArea
        let worst =
            let withArea = zones |> Array.filter (fun z -> z.Area > 0.0)
            if withArea.Length = 0 then -1 else (withArea |> Array.minBy (fun z -> z.Fulfilled)).Zone
        { Edir = edir; Eind = eind; E = e
          Zone = zone; Tgt = tgt; Targets = targets
          Gdim = gdim; Gocc = gocc; Gboth = gboth
          Cause = cause; Status = status
          C = c; Over = over; Off = off
          P = p; PTotal = Array.sum p; PNeed = pNeed; POver = pOver; POff = pOff
          BySurface = bySurface
          LightNeed = lightNeed; LightOver = lightOver; LightOff = lightOff
          Util = util; Removal = removal
          Zones = zones
          Fulfilment = (if areaAll > 0.0 then Array.sum zMet / areaAll else 1.0)
          WorstZone = worst }

    // `cols` and `stats` are aligned with s.Lights.
    let compute (s : SceneState) (l : Layout) (cols : Columns[]) (stats : ColStats) : Fields =
        let p = lightPowers s
        let edir = Array.zeroCreate<float> l.N
        let eind = Array.zeroCreate<float> l.N
        let gocc = Array.zeroCreate<float> l.N
        let c = Array.zeroCreate<float> l.N
        for j in 0 .. cols.Length - 1 do
            addLight l.N cols.[j] s.Lights.[j].D (costPerLux stats j p.[j]) edir eind gocc c
        finish s l cols stats p edir eind gocc c

    // The fields of `s` from the fields `f` of `before`, for two scenes that
    // differ only in dimming levels: O(texels) per changed light instead of
    // O(texels × lights). Equal to `compute` up to rounding.
    let redim (before : SceneState) (f : Fields) (s : SceneState) (l : Layout) (cols : Columns[]) (stats : ColStats) : Fields =
        let p = lightPowers s
        let edir = Array.copy f.Edir
        let eind = Array.copy f.Eind
        let gocc = Array.copy f.Gocc
        let c = Array.copy f.C
        for j in 0 .. cols.Length - 1 do
            addLight l.N cols.[j] (s.Lights.[j].D - before.Lights.[j].D) (costPerLux stats j (p.[j] - f.P.[j])) edir eind gocc c
        finish s l cols stats p edir eind gocc c

    let computeFull (sim : FullSim) (s : SceneState) : Fields =
        compute s sim.Geo.Layout sim.Cols (colStats sim.Geo.Layout sim.Cols)
