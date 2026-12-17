namespace Lightsim

type Illum = { Edir : float[]; Eind : float[]; E : float[] }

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
      Need : float[]; Over : float[]; Off : float[]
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

    let totalPower (s : SceneState) = Array.sum (lightPowers s)

    let investment (s : SceneState) =
        s.Lights |> Array.sumBy (fun l -> (Catalog.lightType l.Type).Price)

    let dims (s : SceneState) = s.Lights |> Array.map (fun l -> l.D)

    let illuminance (l : Layout) (cols : Columns[]) (d : float[]) : Illum =
        let n = l.N
        let edir = Array.zeroCreate<float> n
        let eind = Array.zeroCreate<float> n
        for j in 0 .. cols.Length - 1 do
            let dj = d.[j]
            if dj > 0.0 then
                let adir = cols.[j].Adir
                let aind = cols.[j].Aind
                for i in 0 .. n - 1 do
                    edir.[i] <- edir.[i] + dj * float adir.[i]
                    eind.[i] <- eind.[i] + dj * float aind.[i]
        let e = Array.init n (fun i -> edir.[i] + eind.[i])
        { Edir = edir; Eind = eind; E = e }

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

    // The sums over the lights: Edir, Eind, Gocc, C.
    let private accumulate (s : SceneState) (l : Layout) (cols : Columns[]) (stats : ColStats) (p : float[]) =
        let n = l.N
        let nl = cols.Length
        let edir = Array.zeroCreate<float> n
        let eind = Array.zeroCreate<float> n
        let gocc = Array.zeroCreate<float> n
        let c = Array.zeroCreate<float> n
        for j in 0 .. nl - 1 do
            let dj = s.Lights.[j].D
            let adir = cols.[j].Adir
            let aind = cols.[j].Aind
            let blk = cols.[j].Blk
            let k = if stats.S.[j] > 0.0 then p.[j] / stats.S.[j] else 0.0
            if dj > 0.0 then
                for i in 0 .. n - 1 do
                    let a = float adir.[i]
                    edir.[i] <- edir.[i] + dj * a
                    eind.[i] <- eind.[i] + dj * float aind.[i]
                    gocc.[i] <- gocc.[i] + dj * float blk.[i]
                    c.[i] <- c.[i] + k * a
            elif k > 0.0 then
                for i in 0 .. n - 1 do
                    c.[i] <- c.[i] + k * float adir.[i]
        edir, eind, gocc, c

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
        let need = Array.zeroCreate<float> n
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
            gdim.[i] <- stats.ASum.[i] - ei
            gboth.[i] <- stats.ASum.[i] + stats.BSum.[i] - ei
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
                    need.[i] <- c.[i] * f
                    over.[i] <- c.[i] - need.[i]
                    pNeed <- pNeed + a * need.[i]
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
          C = c; Need = need; Over = over; Off = off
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
        let edir, eind, gocc, c = accumulate s l cols stats p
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
            let dd = s.Lights.[j].D - before.Lights.[j].D
            let dk = if stats.S.[j] > 0.0 then (p.[j] - f.P.[j]) / stats.S.[j] else 0.0
            if dd <> 0.0 || dk <> 0.0 then
                let adir = cols.[j].Adir
                let aind = cols.[j].Aind
                let blk = cols.[j].Blk
                for i in 0 .. l.N - 1 do
                    let a = float adir.[i]
                    edir.[i] <- edir.[i] + dd * a
                    eind.[i] <- eind.[i] + dd * float aind.[i]
                    gocc.[i] <- gocc.[i] + dd * float blk.[i]
                    c.[i] <- c.[i] + dk * a
        finish s l cols stats p edir eind gocc c

    // Share of the allocated power of one light that lands on the texels
    // selected by `keep` (texel index).
    let lightShareOn (l : Layout) (col : Columns) (keep : int -> bool) : float =
        let mutable all = 0.0
        let mutable part = 0.0
        for i in 0 .. l.N - 1 do
            let w = l.Area.[i] * float col.Adir.[i]
            all <- all + w
            if w > 0.0 && keep i then part <- part + w
        if all > 0.0 then part / all else 0.0

    let computeFull (sim : FullSim) (s : SceneState) : Fields =
        compute s sim.Geo.Layout sim.Cols (colStats sim.Geo.Layout sim.Cols)
