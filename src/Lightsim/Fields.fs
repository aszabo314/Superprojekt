namespace Lightsim

type Illum = { Edir : float[]; Eind : float[]; E : float[] }

module Fields =

    let lightPowers (s : SceneState) : float[] =
        s.Lights |> Array.map (fun l -> Emission.power (Catalog.lightType l.Type) l.D)

    let totalPower (s : SceneState) = Array.sum (lightPowers s)

    let investment (s : SceneState) =
        s.Lights |> Array.sumBy (fun l -> (Catalog.lightType l.Type).Price)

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

    let dims (s : SceneState) = s.Lights |> Array.map (fun l -> l.D)
