namespace Lightsim

type OptResult =
    { D : float[]                 // new dimming levels, aligned with the lights
      PowerBefore : float; PowerAfter : float
      FulfilmentBefore : float; FulfilmentAfter : float
      Unreachable : int }

module Optimizer =

    let private powerAt (s : SceneState) (d : float[]) =
        let mutable p = 0.0
        for j in 0 .. d.Length - 1 do p <- p + Emission.power (Catalog.lightType s.Lights.[j].Type) d.[j]
        p

    // `excludeZone` leaves the texels of one zone without a target (-1 = none).
    let runExcluding (excludeZone : int) (s : SceneState) (l : Layout) (cols : Columns[]) : OptResult =
        let nl = s.Lights.Length
        let d0 = s.Lights |> Array.map (fun x -> x.D)
        let zone = Layout.zoneOfTexels s l
        let targets = [| for i in 0 .. l.N - 1 do if zone.[i] >= 0 && zone.[i] <> excludeZone then yield i |]
        let nt = targets.Length
        let tgt = targets |> Array.map (fun i -> s.Zones.[zone.[i]].Target)
        let area = targets |> Array.map (fun i -> l.Area.[i])
        let free = [| for j in 0 .. nl - 1 do if not s.Lights.[j].Locked then yield j |]
        let nu = free.Length
        // a.[i·nu + u] = A of unlocked light u on target texel i
        let a = Array.zeroCreate<float> (nt * nu)
        let fixedE = Array.zeroCreate<float> nt
        for j in 0 .. nl - 1 do
            let adir = cols.[j].Adir
            let aind = cols.[j].Aind
            let u = System.Array.IndexOf(free, j)
            if u >= 0 then
                for i in 0 .. nt - 1 do a.[i * nu + u] <- float adir.[targets.[i]] + float aind.[targets.[i]]
            elif d0.[j] > 0.0 then
                for i in 0 .. nt - 1 do fixedE.[i] <- fixedE.[i] + d0.[j] * (float adir.[targets.[i]] + float aind.[targets.[i]])
        let illum (d : float[]) =
            let e = Array.copy fixedE
            for i in 0 .. nt - 1 do
                let row = i * nu
                let mutable acc = 0.0
                for u in 0 .. nu - 1 do acc <- acc + a.[row + u] * d.[u]
                e.[i] <- e.[i] + acc
            e
        let fulfilment (e : float[]) =
            let mutable all = 0.0
            let mutable ok = 0.0
            for i in 0 .. nt - 1 do
                all <- all + area.[i]
                if Fields.met e.[i] tgt.[i] then ok <- ok + area.[i]
            if all > 0.0 then ok / all else 1.0
        let start = free |> Array.map (fun j -> d0.[j])
        let fulfilmentBefore = fulfilment (illum start)
        let powerBefore = powerAt s d0

        // 1. Reachability.
        let emax = illum (Array.create nu 1.0)
        let mutable unreachable = 0
        let tp =
            Array.init nt (fun i ->
                if emax.[i] >= tgt.[i] then tgt.[i]
                else
                    unreachable <- unreachable + 1
                    UNREACHABLE_KEEP * emax.[i])
        // Texels that no light reaches impose no constraint.
        let rows = [| for i in 0 .. nt - 1 do if tp.[i] > 0.0 then yield i |]

        // 2. Linear cost.
        let cost = free |> Array.map (fun j -> let t = Catalog.lightType s.Lights.[j].Type in Emission.power t 1.0 - Emission.power t 0.0)
        let costSum = Array.sum cost
        let areaSum = Array.sum area

        let d = Array.create nu 1.0
        if nu > 0 && costSum > 0.0 then
            if rows.Length = 0 then
                for u in 0 .. nu - 1 do d.[u] <- 0.0
            else
                // 3. Penalty descent on m.[i·nu + u] = A / T'.
                let m = Array.zeroCreate<float> (nt * nu)
                let e0 = Array.zeroCreate<float> nt
                for i in rows do
                    e0.[i] <- fixedE.[i] / tp.[i]
                    for u in 0 .. nu - 1 do m.[i * nu + u] <- a.[i * nu + u] / tp.[i]
                let lambdaMax =
                    let mutable v = Array.create nu 1.0
                    let mutable lambda = 0.0
                    for _ in 1 .. 30 do
                        let w = Array.zeroCreate<float> nu
                        for i in rows do
                            let row = i * nu
                            let mutable acc = 0.0
                            for u in 0 .. nu - 1 do acc <- acc + m.[row + u] * v.[u]
                            let c = area.[i] * acc
                            for u in 0 .. nu - 1 do w.[u] <- w.[u] + c * m.[row + u]
                        let norm = sqrt (Array.sumBy (fun x -> x * x) w)
                        let vnorm = sqrt (Array.sumBy (fun x -> x * x) v)
                        lambda <- if vnorm > 0.0 then norm / vnorm else 0.0
                        v <- if norm > 0.0 then Array.map (fun x -> x / norm) w else w
                    lambda
                if lambdaMax > 0.0 then
                    let prev = Array.copy d
                    let y = Array.zeroCreate<float> nu
                    let grad = Array.zeroCreate<float> nu
                    for mu in [ 10.0; 100.0; 1000.0; 10000.0 ] do
                        let k = 2.0 * mu / areaSum
                        let step = 1.0 / (k * lambdaMax)
                        for n in 1 .. 300 do
                            let beta = float (n - 1) / float (n + 2)
                            for u in 0 .. nu - 1 do
                                y.[u] <- d.[u] + beta * (d.[u] - prev.[u])
                                grad.[u] <- cost.[u] / costSum
                            for i in rows do
                                let row = i * nu
                                let mutable acc = e0.[i]
                                for u in 0 .. nu - 1 do acc <- acc + m.[row + u] * y.[u]
                                let r = 1.0 - acc
                                if r > 0.0 then
                                    let c = k * area.[i] * r
                                    for u in 0 .. nu - 1 do grad.[u] <- grad.[u] - c * m.[row + u]
                            for u in 0 .. nu - 1 do
                                prev.[u] <- d.[u]
                                let x = y.[u] - step * grad.[u]
                                d.[u] <- if x < 0.0 then 0.0 elif x > 1.0 then 1.0 else x

                // 4. Repair.
                for u in 0 .. nu - 1 do d.[u] <- max d.[u] 0.001
                let scaled (sc : float) = d |> Array.map (fun x -> min 1.0 (sc * x))
                let feasible (sc : float) =
                    let e = illum (scaled sc)
                    rows |> Array.forall (fun i -> e.[i] >= tp.[i] * (1.0 - 1e-6))
                let sc =
                    if feasible 1.0 then 1.0
                    else
                        let mutable lo = 1.0
                        let mutable hi = 1000.0
                        for _ in 1 .. 40 do
                            let mid = 0.5 * (lo + hi)
                            if feasible mid then hi <- mid else lo <- mid
                        hi
                let repaired = scaled sc
                for u in 0 .. nu - 1 do d.[u] <- repaired.[u]

                // 5. Polish.
                let e = illum d
                let order = [| 0 .. nu - 1 |] |> Array.sortBy (fun u -> -cost.[u], u)
                for _ in 1 .. 3 do
                    for u in order do
                        let mutable lb = -infinity
                        for i in rows do
                            let aiu = a.[i * nu + u]
                            if aiu > 1e-9 then
                                let need = (tp.[i] - (e.[i] - d.[u] * aiu)) / aiu
                                if need > lb then lb <- need
                        let nd = if lb < 0.0 then 0.0 elif lb > d.[u] then d.[u] else lb
                        if nd <> d.[u] then
                            let delta = nd - d.[u]
                            for i in 0 .. nt - 1 do e.[i] <- e.[i] + delta * a.[i * nu + u]
                            d.[u] <- nd

                // 6.
                for u in 0 .. nu - 1 do if d.[u] < 0.005 then d.[u] <- 0.0
        elif nu > 0 then
            for u in 0 .. nu - 1 do d.[u] <- start.[u]

        let result = Array.copy d0
        for u in 0 .. nu - 1 do result.[free.[u]] <- d.[u]
        { D = result
          PowerBefore = powerBefore; PowerAfter = powerAt s result
          FulfilmentBefore = fulfilmentBefore; FulfilmentAfter = fulfilment (illum d)
          Unreachable = unreachable }

    let run (s : SceneState) (l : Layout) (cols : Columns[]) : OptResult = runExcluding -1 s l cols

    // Counterfactual cost per zone in W: optimum with all targets minus the
    // optimum without the texels of the zone.
    let zoneCosts (s : SceneState) (l : Layout) (cols : Columns[]) (all : OptResult) : float[] =
        let costs = Array.zeroCreate<float> s.Zones.Length
        System.Threading.Tasks.Parallel.For(0, s.Zones.Length, fun z ->
            costs.[z] <- max 0.0 (all.PowerAfter - (runExcluding z s l cols).PowerAfter)) |> ignore
        costs

    let levels (s : SceneState) (r : OptResult) : Map<string, float> =
        s.Lights |> Array.mapi (fun j x -> x.Id, r.D.[j]) |> Map.ofArray
