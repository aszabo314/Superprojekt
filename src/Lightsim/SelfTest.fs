namespace Lightsim

open System
open System.Diagnostics
open System.Runtime.InteropServices

module SelfTest =

    type Outcome =
        | Pass of string
        | Fail of string
        | NotRun of string

    let private check (ok : bool) (msg : string) = if ok then Pass msg else Fail msg

    let private rel (a : float) (b : float) =
        let m = max (abs a) (abs b)
        if m = 0.0 then 0.0 else abs (a - b) / m

    let private timed (f : unit -> 'T) : 'T * float =
        let sw = Stopwatch.StartNew()
        let r = f ()
        r, sw.Elapsed.TotalMilliseconds

    let private officeScene = lazy (Presets.office ())
    let private hallScene = lazy (Presets.hall ())
    let private officeSim = lazy (Sim.buildAll officeScene.Value)
    let private hallSim = lazy (Sim.buildAll hallScene.Value)

    let private officeFields = lazy (Fields.computeFull officeSim.Value officeScene.Value)
    let private hallFields = lazy (Fields.computeFull hallSim.Value hallScene.Value)

    let private illum (sim : FullSim) (s : SceneState) =
        Fields.illuminance sim.Geo.Layout sim.Cols (Fields.dims s)

    let private get (r : Result<'T, string>) : 'T =
        match r with
        | Ok v -> v
        | Error e -> failwithf "unexpected error: %s" e

    let private directFlux (l : Layout) (adir : float32[]) =
        let mutable acc = 0.0
        for i in 0 .. l.N - 1 do
            if l.Valid.[i] then acc <- acc + l.Area.[i] * float adir.[i]
        acc

    let private t1 () =
        let types = Array.append Catalog.lightTypes [| Catalog.TESTLAMB |]
        let errs = types |> Array.map (fun t -> t.Key, abs (Emission.integratedFlux t 3600 - t.Flux) / t.Flux)
        let (worstKey, worst) = errs |> Array.maxBy snd
        check (worst <= 0.005) (sprintf "types=%d maxErr=%.4f%% (%s) limit=0.5%%" types.Length (worst * 100.0) worstKey)

    let private t2 () =
        let s = Presets.unitScene ()
        let l = Layout.build s
        let r = Rays.build l s "TESTLAMB" 12 0
        let f = l.Faces.[0]
        let h = 2.95 - EPS
        let mutable count = 0
        let mutable worst = 0.0
        for iv in 0 .. f.Nv - 1 do
            for iu in 0 .. f.Nu - 1 do
                let c = Layout.texelCenter f iu iv
                let d = sqrt ((c.X - 3.0) * (c.X - 3.0) + (c.Y - 3.0) * (c.Y - 3.0))
                if d <= h then
                    let expected = 1000.0 / Math.PI * h * h / ((h * h + d * d) * (h * h + d * d))
                    let err = abs (float r.Adir.[f.Offset + iv * f.Nu + iu] - expected) / expected
                    count <- count + 1
                    if err > worst then worst <- err
        check (count > 0 && worst <= 0.015) (sprintf "texels=%d maxErr=%.3f%% limit=1.5%%" count (worst * 100.0))

    let private t3 () =
        let u = Presets.unitScene ()
        let lu = Layout.build u
        let fluxU = directFlux lu (Rays.build lu u "TESTLAMB" 12 0).Adir
        let errU = abs (fluxU - 1000.0) / 1000.0
        let mutable worst = 0.0
        let mutable worstName = ""
        for preset in [ officeScene.Value; hallScene.Value ] do
            let s = { preset with Boxes = [||]; Lights = [||] }
            let l = Layout.build s
            let cx, cy = s.Room.Size.X * 0.5, s.Room.Size.Y * 0.5
            let m =
                [| 0 .. Layout.mountCount s.Mount - 1 |]
                |> Array.minBy (fun m ->
                    let struct (x, y) = Layout.mountPos s.Mount m
                    (x - cx) * (x - cx) + (y - cy) * (y - cy))
            for t in Catalog.lightTypes do
                let flux = directFlux l (Rays.build l s t.Key m 0).Adir
                let err = abs (flux - t.Flux) / t.Flux
                if err > worst then
                    worst <- err
                    worstName <- sprintf "%s/%s" s.Name t.Key
        check (errU <= 0.03 && worst <= 0.10)
            (sprintf "U flux=%.1f lm err=%.2f%% limit=3%%; presets maxErr=%.2f%% (%s) limit=10%%" fluxU (errU * 100.0) (worst * 100.0) worstName)

    let private t4 () =
        let sb = Presets.unitT4 ()
        let lb = Layout.build sb
        let rb = Rays.build lb sb "TESTLAMB" 12 0
        let su = Presets.unitScene ()
        let lu = Layout.build su
        let ru = Rays.build lu su "TESTLAMB" 12 0
        let setsOk = rb.O |> Array.forall (fun o -> o = 0UL || o = 1UL)
        let floorB = lb.Faces.[0]
        let mutable blocked = 0
        let mutable worst = 0.0
        for j in 0 .. floorB.Nu * floorB.Nv - 1 do
            if rb.Blk.[j] > 0.0f then blocked <- blocked + 1
            if lb.Valid.[j] && lu.Valid.[j] then
                let e = rel (float rb.Adir.[j] + float rb.Blk.[j]) (float ru.Adir.[j])
                if e > worst then worst <- e
        check (setsOk && blocked >= 12 && worst <= 1e-5)
            (sprintf "setsAre{0}=%b blockedFloorTexels=%d (min 12) maxRel=%.2e limit=1e-5" setsOk blocked worst)

    let private t5 () =
        let s = Presets.unitT5 ()
        let l = Layout.build s
        let r = Rays.build l s "TESTLAMB" 10 0
        let f = l.Faces.[0]
        let i = f.Offset + 12 * f.Nu + 18
        let c = Layout.texelCenter f 18 12
        let w = float r.W.[i]
        let o = r.O.[i]
        let att = Attribution.region l [| { Rays = r; D = [||] } |] [| 1.0 |] [| i |]
        let without (ids : string list) =
            let s' = { s with Boxes = s.Boxes |> Array.filter (fun b -> not (List.contains b.Id ids)) }
            let l' = Layout.build s'
            float (Rays.build l' s' "TESTLAMB" 10 0).Adir.[i]
        let noB1 = without [ "B1" ]
        let none = without [ "B1"; "B2" ]
        let ok =
            abs (c.X - 4.625) < 1e-9 && abs (c.Y - 3.125) < 1e-9
            && w > 0.0 && o = 3UL
            && rel att.Shap.[0] (w / 2.0) <= 1e-9 && rel att.Shap.[1] (w / 2.0) <= 1e-9
            && att.Sole.[0] = 0.0 && att.Sole.[1] = 0.0
            && att.Joint.[0] = w && att.Joint.[1] = w
            && noB1 = 0.0 && rel none w <= 1e-5
        check ok (sprintf "set=%d w=%.4f shap=(%.4f, %.4f) sole=(%.1f, %.1f) joint=(%.4f, %.4f) withoutB1=%.4f withoutBoth=%.4f"
                    o w att.Shap.[0] att.Shap.[1] att.Sole.[0] att.Sole.[1] att.Joint.[0] att.Joint.[1] noB1 none)

    let private t6 () =
        let sim = officeSim.Value
        let f = officeFields.Value
        let l = sim.Geo.Layout
        let att = Attribution.region l sim.Lights (Fields.dims sim.Scene) f.Targets
        let gocc = Region.meanOf l f.Targets f.Gocc
        let sumShap = Array.sum att.Shap
        let mutable worst = 0.0
        for k in 0 .. att.Boxes - 1 do
            worst <- max worst (max (att.Sole.[k] - att.Shap.[k]) (att.Shap.[k] - att.Joint.[k]))
        check (rel sumShap gocc <= 1e-5 && worst <= 1e-6)
            (sprintf "targetTexels=%d sumShap=%.6f meanGocc=%.6f rel=%.2e limit=1e-5; maxOrderViolation=%.2e limit=1e-6"
                f.Targets.Length sumShap gocc (rel sumShap gocc) worst)

    let private t7 () =
        let s0 = officeScene.Value
        let sim0 = officeSim.Value
        let s1 = { s0 with Lights = s0.Lights |> Array.mapi (fun j l -> { l with D = float ((7 * j) % 11) / 10.0 }) }
        let stored = Fields.illuminance sim0.Geo.Layout sim0.Cols (Fields.dims s1)
        let full = Sim.buildAll s1
        let rebuilt = illum full s1
        let mutable worst = 0.0
        let mutable count = 0
        for i in 0 .. stored.E.Length - 1 do
            if stored.E.[i] > 1.0 || rebuilt.E.[i] > 1.0 then
                count <- count + 1
                let e = rel stored.E.[i] rebuilt.E.[i]
                if e > worst then worst <- e
        check (count > 0 && worst <= 1e-5) (sprintf "texels=%d maxRel=%.2e limit=1e-5" count worst)

    let private t9 () =
        let sim = officeSim.Value
        let l = sim.Geo.Layout
        let rho = Bounce.patchRho sim.Scene l
        let active = [| 0 .. l.NP - 1 |] |> Array.filter (fun p -> l.PatchArea.[p] > 0.0)
        let zeroS = active |> Array.filter (fun p -> sim.Geo.S.[p] <= 0.0)
        let mutable worstPatch = 0.0
        let mutable worstTexel = 0.0
        for j in 0 .. sim.Lights.Length - 1 do
            let d = sim.Lights.[j].D
            let g = Bounce.gather l sim.Geo.F rho d
            let mutable received = 0.0
            let mutable sent = 0.0
            for p in active do
                received <- received + l.PatchArea.[p] * g.[p]
                if sim.Geo.S.[p] > 0.0 then sent <- sent + l.PatchArea.[p] * rho.[p] * d.[p]
            worstPatch <- max worstPatch (rel received sent)
            worstTexel <- max worstTexel (abs (directFlux l sim.Cols.[j].Aind - sent) / sent)
        let zeroRho = Array.zeroCreate<float> l.NP
        let dark = sim.Lights |> Array.forall (fun ld -> Sim.indirectRho sim.Geo zeroRho ld |> Array.forall (fun v -> v = 0.0f))
        let zeroShare = float zeroS.Length / float active.Length
        check (worstPatch <= 1e-5 && zeroShare < 0.01 && worstTexel <= 0.15 && dark)
            (sprintf "patchFluxMaxRel=%.2e limit=1e-5; patches=%d zeroS=%d (%.2f%%, limit 1%%); texelFluxMaxErr=%.2f%% limit=15%%; rho0→Aind=0: %b"
                worstPatch active.Length zeroS.Length (zeroShare * 100.0) (worstTexel * 100.0) dark)

    let private sameE (a : SceneState) (b : SceneState) : float * bool =
        let sa = Sim.buildAll a
        let sb = Sim.buildAll b
        let ea = (illum sa a).E
        let eb = (illum sb b).E
        let diff =
            if ea.Length <> eb.Length then infinity
            else Array.fold2 (fun m x y -> max m (abs (x - y))) 0.0 ea eb
        diff, Layout.zoneOfTexels a sa.Geo.Layout = Layout.zoneOfTexels b sb.Geo.Layout

    let private t11 () =
        let s = officeScene.Value
        let s2 = get (Json.stateOfJson (Json.stateToJson s))
        let diff, zonesSame = sameE s s2
        let edited =
            s
            |> Edit.setDimming "L-4-2" 0.35 |> get
            |> Edit.paintDisc 0 (V3.mk 3.0 3.0 0.0) 0.8 0 |> get
            |> Edit.moveBox "M1" 7.75 4.0 |> get
        let summary = { Power = 1.0; Fulfilment = 0.5; WorstZone = 0.25; Lights = 25; Investment = 100.0; Unneeded = 0.125 }
        let file =
            { Current = edited
              Scenarios = [| { Id = "S1"; Name = "First"; State = s; Summary = summary }
                             { Id = "S2"; Name = "Second"; State = hallScene.Value; Summary = summary } |]
              Reference = Some "S2" }
        let file2 = get (Json.fileOfJson (Json.fileToJson file))
        let d0, z0 = sameE file.Current file2.Current
        let d1, z1 = sameE file.Scenarios.[0].State file2.Scenarios.[0].State
        let d2, z2 = sameE file.Scenarios.[1].State file2.Scenarios.[1].State
        let meta =
            file2.Scenarios.Length = 2 && file2.Reference = Some "S2"
            && file2.Scenarios.[0].Id = "S1" && file2.Scenarios.[1].Name = "Second"
            && file2.Scenarios.[0].Summary = summary
        let worst = List.max [ diff; d0; d1; d2 ]
        check (worst <= 1e-9 && zonesSame && z0 && z1 && z2 && meta)
            (sprintf "maxDiffE=%.2e limit=1e-9 zonesIdentical=%b fileScenarios=%d fileMeta=%b statesEqual=%b"
                worst (zonesSame && z0 && z1 && z2) file2.Scenarios.Length meta (s2 = s && file2.Current = edited))

    let private t15 () =
        let s0 = officeScene.Value
        let edits : (SceneState -> Result<SceneState, string>) list =
            [ Edit.moveLight "L-0-0" 1
              Edit.setDimming "L-4-0" 0.5
              Edit.moveBox "M1" 7.75 4.0
              Edit.paintDisc 0 (V3.mk 3.0 3.0 0.0) 0.5 0
              Edit.deleteBox "SA1" ]
        let mutable s = s0
        let mutable h = History.empty
        let mutable changed = 0
        for e in edits do
            let s' = get (e s)
            if s' <> s then changed <- changed + 1
            h <- History.push s h
            s <- s'
        let edited = s
        for _ in 1 .. 5 do
            match History.undo s h with
            | Some (s', h') ->
                s <- s'
                h <- h'
            | None -> failwith "undo stack empty"
        let undone = s = s0
        for _ in 1 .. 5 do
            match History.redo s h with
            | Some (s', h') ->
                s <- s'
                h <- h'
            | None -> failwith "redo stack empty"
        let redone = s = edited
        check (changed = 5 && undone && redone && edited <> s0)
            (sprintf "editsApplied=%d undoRestoresInitial=%b redoRestoresEdited=%b" changed undone redone)

    let private t18 () =
        let bad32 (a : float32[]) = a |> Array.exists (fun v -> Single.IsNaN v || v < 0.0f)
        let bad64 (a : float[]) = a |> Array.exists (fun v -> Double.IsNaN v || v < 0.0)
        let mutable problems = []
        for sim in [ officeSim.Value; hallSim.Value ] do
            let name = sim.Scene.Name
            let l = sim.Geo.Layout
            if bad32 sim.Geo.F then problems <- (name + ":F") :: problems
            if bad64 l.Area || bad64 l.PatchArea then problems <- (name + ":areas") :: problems
            for j in 0 .. sim.Lights.Length - 1 do
                let ld = sim.Lights.[j]
                let c = sim.Cols.[j]
                if bad32 ld.Rays.W || bad32 c.Adir || bad32 c.Aind || bad32 c.Blk || bad64 ld.D then
                    problems <- (sprintf "%s:light%d" name j) :: problems
            let e = illum sim sim.Scene
            if bad64 e.E || bad64 e.Edir || bad64 e.Eind then problems <- (name + ":E") :: problems
            for slot in 0 .. 5 do
                let f = l.Faces.[slot]
                let valid = Seq.init (f.Nu * f.Nv) (fun j -> l.Valid.[f.Offset + j]) |> Seq.filter id |> Seq.length
                if valid = 0 then problems <- (sprintf "%s:%s has no valid texel" name f.Name) :: problems
        check (List.isEmpty problems)
            (sprintf "office texels=%d patches=%d lights=%d; hall texels=%d patches=%d lights=%d; problems=%s"
                officeSim.Value.Geo.Layout.N officeSim.Value.Geo.Layout.NP officeSim.Value.Lights.Length
                hallSim.Value.Geo.Layout.N hallSim.Value.Geo.Layout.NP hallSim.Value.Lights.Length
                (if List.isEmpty problems then "none" else String.Join(", ", List.rev problems)))

    let private t20 () =
        let sim = officeSim.Value
        let n = sim.Geo.Layout.N
        let input = Array.zip (sim.Scene.Lights |> Array.map (fun l -> l.Id)) sim.Cols
        let bytes = Sim.encode n input
        match Sim.decode bytes with
        | Error e -> Fail e
        | Ok (n2, output) ->
            let same (a : float32[]) (b : float32[]) =
                MemoryMarshal.AsBytes(ReadOnlySpan<float32>(a)).SequenceEqual(MemoryMarshal.AsBytes(ReadOnlySpan<float32>(b)))
            let ok =
                n2 = n && output.Length = input.Length
                && Array.forall2 (fun (ida, (a : Columns)) (idb, (b : Columns)) ->
                    ida = idb && same a.Adir b.Adir && same a.Aind b.Aind && same a.Blk b.Blk) input output
            check ok (sprintf "bytes=%d N=%d lights=%d bitIdentical=%b" bytes.Length n2 output.Length ok)

    let private t8 () =
        let sim = officeSim.Value
        let f = officeFields.Value
        let l = sim.Geo.Layout
        let p = f.PTotal
        let mutable sumC = 0.0
        for i in 0 .. l.N - 1 do
            if l.Valid.[i] then sumC <- sumC + l.Area.[i] * f.C.[i]
        let split = f.PNeed + f.POver + f.POff
        let surfaces = Array.sum f.BySurface
        check (rel sumC p <= 1e-6 && rel split p <= 1e-6 && rel surfaces p <= 1e-6)
            (sprintf "P=%.4f W sum(a·c)=%.4f need+over+off=%.4f (%.2f + %.2f + %.2f) surfaces=%.4f maxRel=%.2e limit=1e-6"
                p sumC split f.PNeed f.POver f.POff surfaces (List.max [ rel sumC p; rel split p; rel surfaces p ]))

    let private t10 () =
        let s = Presets.unitT10 ()
        let sim = Sim.buildAll s
        let l = sim.Geo.Layout
        let f = Fields.computeFull sim s
        let a = sim.Cols |> Array.map (fun c -> f.Targets |> Array.map (fun i -> float c.Adir.[i] + float c.Aind.[i]))
        let tgt = f.Targets |> Array.map (fun i -> f.Tgt.[i])
        let cost = s.Lights |> Array.map (fun x -> let t = Catalog.lightType x.Type in Emission.power t 1.0 - Emission.power t 0.0)
        let feasible (d : float[]) =
            let mutable ok = true
            let mutable k = 0
            while ok && k < tgt.Length do
                if not (Fields.met (d.[0] * a.[0].[k] + d.[1] * a.[1].[k] + d.[2] * a.[2].[k]) tgt.[k]) then ok <- false
                k <- k + 1
            ok
        let linear (d : float[]) = d.[0] * cost.[0] + d.[1] * cost.[1] + d.[2] * cost.[2]
        let mutable best = infinity
        let mutable bestD = [| nan; nan; nan |]
        for i0 in 0 .. 50 do
            for i1 in 0 .. 50 do
                for i2 in 0 .. 50 do
                    let d = [| float i0 * 0.02; float i1 * 0.02; float i2 * 0.02 |]
                    let c = linear d
                    if c < best && feasible d then
                        best <- c
                        bestD <- d
        let r = Optimizer.run s l sim.Cols
        let optCost = linear r.D
        let optFeasible = feasible r.D
        check (tgt.Length > 0 && best < infinity && optFeasible && optCost <= 1.05 * best)
            (sprintf "zoneTexels=%d bruteForce cost=%.4f d=(%.2f, %.2f, %.2f); optimizer cost=%.4f d=(%.4f, %.4f, %.4f) feasible=%b ratio=%.4f limit=1.05 unreachable=%d"
                tgt.Length best bestD.[0] bestD.[1] bestD.[2] optCost r.D.[0] r.D.[1] r.D.[2] optFeasible (optCost / best) r.Unreachable)

    type private Case =
        { RS : RegionStats; Att : AttributionData; VM : ExplainVM; List1 : Lazy<Suggestion[]> }

    let private case (sim : FullSim) (f : Fields) (name : string) : Case =
        let s = sim.Scene
        let l = sim.Geo.Layout
        let texels = Region.resolve s l f (Region.named name).Value
        let rs = Region.stats s l f texels
        let att = Attribution.region l sim.Lights (Fields.dims s) texels
        { RS = rs; Att = att
          VM = Panels.explain s l sim.Cols rs true (Some (Attribution.shares s att))
          List1 = lazy (Suggest.list1 sim s f rs) }

    let private officeCase = [ "P1"; "P2"; "P3"; "P4"; "P5"; "BASE" ] |> List.map (fun n -> n, lazy (case officeSim.Value officeFields.Value n)) |> Map.ofList
    let private hallCase = lazy (case hallSim.Value hallFields.Value "H1")

    let private mountDist (s : SceneState) (m : int) (c : V3) =
        let struct (x, y) = Layout.mountPos s.Mount m
        sqrt ((x - c.X) * (x - c.X) + (y - c.Y) * (y - c.Y))

    let private t12 () =
        let parts = Collections.Generic.List<string>()
        let mutable ok = true
        let fail (msg : string) =
            ok <- false
            parts.Add msg
        let previewOf (sim : FullSim) (f : Fields) (c : Case) (g : Suggestion) =
            get (Suggest.preview sim f c.RS.Texels g.Gain (Suggest.apply g))
        // (a)
        let p3 = officeCase.["P3"].Value
        match p3.List1.Value |> Array.tryFind (fun g -> g.Kind = Raise) with
        | None -> fail "(a) no RAISE suggestion"
        | Some g ->
            let r = previewOf officeSim.Value officeFields.Value p3 g
            let e = rel r.Simulated r.Predicted
            if e > 1e-4 then ok <- false
            parts.Add (sprintf "(a) P3 RAISE %s predicted=%.4f simulated=%.4f rel=%.2e limit=1e-4" (defaultArg g.Light "") r.Predicted r.Simulated e)
        // (b)
        let p2 = officeCase.["P2"].Value
        match p2.List1.Value |> Array.tryFind (fun g -> g.Kind = Add) with
        | None -> fail "(b) no ADD suggestion"
        | Some g ->
            let r = previewOf officeSim.Value officeFields.Value p2 g
            let ratio = r.Simulated / r.Predicted
            if not (ratio >= 1.0 && ratio <= 1.6) then ok <- false
            parts.Add (sprintf "(b) P2 ADD %s@%d predicted=%.2f simulated=%.2f ratio=%.3f range=[1.0, 1.6]" (defaultArg g.Type "") (defaultArg g.Mount -1) r.Predicted r.Simulated ratio)
        // (c)
        let p1 = officeCase.["P1"].Value
        let k = officeScene.Value.Boxes |> Array.findIndex (fun b -> b.Id = "SB1")
        let sole = p1.Att.Sole.[k]
        let r = get (Suggest.preview officeSim.Value officeFields.Value p1.RS.Texels sole (Edit.deleteBox "SB1"))
        if not (r.Simulated >= 0.9 * sole - 1.0) then ok <- false
        parts.Add (sprintf "(c) P1 without SB1 sole=%.2f simulated=%.2f limit>=%.2f" sole r.Simulated (0.9 * sole - 1.0))
        // (d)
        let h1 = hallCase.Value
        match h1.List1.Value |> Array.tryFind (fun g -> g.Kind = Move) with
        | None -> fail "(d) no MOVE suggestion"
        | Some g ->
            let r = previewOf hallSim.Value hallFields.Value h1 g
            if not (r.Simulated >= 0.9 * r.Predicted) then ok <- false
            parts.Add (sprintf "(d) H1 MOVE %s→%d predicted=%.2f simulated=%.2f limit>=%.2f" (defaultArg g.Light "") (defaultArg g.Mount -1) r.Predicted r.Simulated (0.9 * r.Predicted))
        check ok (String.Join("; ", parts))

    let private suggestionText (g : Suggestion) =
        sprintf "%s gain=%.1f coverage=%.2f +%.1f W" g.Text g.Gain g.Coverage g.AddedPower

    let private t13 () =
        let s = officeScene.Value
        let sim = officeSim.Value
        let f = officeFields.Value
        let l = sim.Geo.Layout
        let parts = Collections.Generic.List<string>()
        let mutable ok = true
        let row (name : string) (pass : bool) (msg : string) =
            if not pass then ok <- false
            parts.Add (sprintf "%s %s %s" name (if pass then "ok" else "FAILED") msg)
        // Baseline
        let b = officeCase.["BASE"].Value
        let share = float (b.RS.Texels |> Array.filter (fun i -> f.E.[i] >= 500.0) |> Array.length) / float b.RS.Texels.Length
        row "Baseline" (share >= 0.95) (sprintf "[texels>=500lx: %.1f%% (min 95%%), E_R=%.0f]" (share * 100.0) b.RS.E)
        // P1
        let p1 = officeCase.["P1"].Value
        let occ = p1.VM.Occluders |> Option.defaultValue [||]
        let topTwoShelves = occ.Length >= 2 && occ.[0].Kind = "shelf" && occ.[1].Kind = "shelf"
        let jointOverSole = occ |> Array.exists (fun o -> o.Kind = "shelf" && o.BoxId <> "" && o.Joint > 1.5 * o.Sole)
        row "P1" (p1.RS.Deficit > 0.0 && p1.RS.Cause = 2 && topTwoShelves && jointOverSole)
            (sprintf "[deficit=%.1f cause=%s E=%.0f gdim=%.1f gocc=%.1f top=%s jointOver1.5sole=%b]"
                p1.RS.Deficit p1.VM.CauseName p1.RS.E p1.RS.Gdim p1.RS.Gocc
                (String.Join(",", occ |> Array.truncate 3 |> Array.map (fun o -> sprintf "%s(shap %.1f sole %.1f joint %.1f)" o.Label o.Shap o.Sole o.Joint)))
                jointOverSole)
        // P2
        let p2 = officeCase.["P2"].Value
        let first = p2.List1.Value |> Array.tryHead
        let firstOk =
            match first with
            | Some g when (g.Kind = Add || g.Kind = Move) && g.Mount.IsSome -> mountDist s g.Mount.Value p2.RS.Centroid <= 2.5
            | _ -> false
        row "P2" (p2.RS.Deficit > 0.0 && p2.RS.Cause = 4 && firstOk)
            (sprintf "[deficit=%.1f cause=%s E=%.0f gboth=%.1f first=%s dist=%s]"
                p2.RS.Deficit p2.VM.CauseName p2.RS.E p2.RS.Gboth
                (match first with Some g -> suggestionText g | None -> "none")
                (match first with
                 | Some g when g.Mount.IsSome -> sprintf "%.2f m (max 2.5)" (mountDist s g.Mount.Value p2.RS.Centroid)
                 | _ -> "-"))
        // P3
        let p3 = officeCase.["P3"].Value
        let hasRaise = p3.List1.Value |> Array.exists (fun g -> g.Kind = Raise)
        row "P3" (p3.RS.Deficit > 0.0 && p3.RS.Cause = 1 && hasRaise)
            (sprintf "[deficit=%.1f cause=%s E=%.0f gdim=%.1f raise=%b]" p3.RS.Deficit p3.VM.CauseName p3.RS.E p3.RS.Gdim hasRaise)
        // P4
        let p4 = officeCase.["P4"].Value
        let overshoot = p4.RS.Texels |> Array.sumBy (fun i -> l.Area.[i] * f.Over.[i])
        let opt = Optimizer.run s l sim.Cols
        let s2 = get (Edit.setDimmings (Optimizer.levels s opt) s)
        let f2 = Fields.compute s2 l sim.Cols (Fields.colStats l sim.Cols)
        let nearest = [| 0 .. s.Lights.Length - 1 |] |> Array.sortBy (fun j -> mountDist s s.Lights.[j].Mount p4.RS.Centroid, j) |> Array.truncate 6
        let dBefore = nearest |> Array.sumBy (fun j -> s.Lights.[j].D)
        let dAfter = nearest |> Array.sumBy (fun j -> s2.Lights.[j].D)
        row "P4" (p4.RS.Fulfilment >= 1.4 && overshoot > 0.0 && dAfter <= 0.75 * dBefore && f2.PTotal < f.PTotal && f2.Fulfilment >= f.Fulfilment)
            (sprintf "[fulfilment=%.0f%% (min 140) overshoot=%.2f W; optimize: sumD6 %.2f→%.2f (max %.2f) P %.1f→%.1f W fulfilment %.4f→%.4f unreachable=%d]"
                (p4.RS.Fulfilment * 100.0) overshoot dBefore dAfter (0.75 * dBefore) f.PTotal f2.PTotal f.Fulfilment f2.Fulfilment opt.Unreachable)
        // P5
        let p5 = officeCase.["P5"].Value
        let shareP5 = p5.RS.Eind / p5.RS.E
        let shareBase = b.RS.Eind / b.RS.E
        let ceiling (i : int) = l.Faces.[l.FaceOf.[i]].Surface = 2
        let pendants = [| for j in 0 .. s.Lights.Length - 1 do if s.Lights.[j].Type = "PENDANT" then yield j |]
        let ceilingShares = pendants |> Array.map (fun j -> Fields.lightShareOn l sim.Cols.[j] ceiling)
        row "P5" (shareP5 > shareBase && pendants.Length = 4 && ceilingShares |> Array.forall (fun x -> x >= 0.30))
            (sprintf "[indirectShare K4=%.3f K3=%.3f; pendant ceiling shares=%s (min 0.30)]"
                shareP5 shareBase (String.Join(",", ceilingShares |> Array.map (sprintf "%.3f"))))
        check ok (String.Join("; ", parts))

    let private t14 () =
        let s = hallScene.Value
        let sim = hallSim.Value
        let l = sim.Geo.Layout
        let h1 = hallCase.Value
        let occ = h1.VM.Occluders |> Option.defaultValue [||]
        let topTwo = occ |> Array.truncate 2 |> Array.map (fun o -> o.BoxId) |> Array.sort
        let j = s.Lights |> Array.findIndex (fun x -> x.Id = "L-4-2")
        let r2 = s.Boxes |> Array.findIndex (fun b -> b.Id = "R2")
        let onR2 = Fields.lightShareOn l sim.Cols.[j] (fun i -> l.Faces.[l.FaceOf.[i]].Box = r2)
        let first = h1.List1.Value |> Array.tryHead
        let firstOk =
            match first with
            | Some g when g.Kind = Move && g.Mount.IsSome ->
                let struct (x, _) = Layout.mountPos s.Mount g.Mount.Value
                abs (x - 7.0) < 1e-9
            | _ -> false
        check (h1.RS.Deficit > 0.0 && h1.RS.Cause = 2 && topTwo = [| "R1"; "R2" |] && onR2 >= 0.40 && firstOk)
            (sprintf "H1 deficit=%.1f cause=%s E=%.0f gdim=%.1f gocc=%.1f top=%s L-4-2 on R2=%.3f (min 0.40) first=%s"
                h1.RS.Deficit h1.VM.CauseName h1.RS.E h1.RS.Gdim h1.RS.Gocc
                (String.Join(",", occ |> Array.truncate 3 |> Array.map (fun o -> sprintf "%s(shap %.1f)" o.Label o.Shap)))
                onR2
                (match first with Some g -> suggestionText g | None -> "none"))

    let private t16 () =
        let s = officeScene.Value
        let l = officeSim.Value.Geo.Layout
        let aspect = 16.0 / 9.0
        let hit1 = Pick.pick s l false None (Pick.ray s.View.Camera FOV aspect 0.0 0.0)
        let top = { s.View.Camera with El = 89.0; Az = -90.0 }
        let hit2 = Pick.pick s l false None (Pick.ray top FOV aspect 0.0 0.0)
        let ok1 = hit1.FaceKey = "room:floor" || (hit1.Kind = PickBoxFace && hit1.FaceKey.EndsWith ":top")
        let ok2 = hit2.Face >= 0 && l.Faces.[hit2.Face].N.Z = 1.0
        check (ok1 && ok2)
            (sprintf "default camera → %s at (%.2f, %.2f, %.2f); top view → %s at (%.2f, %.2f, %.2f)"
                hit1.FaceKey hit1.Point.X hit1.Point.Y hit1.Point.Z hit2.FaceKey hit2.Point.X hit2.Point.Y hit2.Point.Z)

    let private median3 (f : unit -> unit) : float =
        f ()
        let times = Array.init 3 (fun _ -> snd (timed f))
        (Array.sort times).[1]

    let private t17 () =
        let s = officeScene.Value
        let sim = officeSim.Value
        let l = sim.Geo.Layout
        let f = officeFields.Value
        let rho = Bounce.patchRho s l
        let stats = Fields.colStats l sim.Cols
        let p1 = (Region.named "P1").Value
        let s2 = get (Edit.setDimming "L-4-2" 0.6 s)
        let display (fields : Fields) : DisplayInput =
            { Scene = { s2 with View = { s2.View with Mode = 2 } }; Layout = l; Fields = fields
              Light = None; JointMap = None; Reference = None; Region = [||]; Tints = [||] }
        let tAll = median3 (fun () -> Sim.buildAll s |> ignore)
        let tLight = median3 (fun () -> Sim.columns sim.Geo rho (Sim.buildLight sim.Geo s "PANEL" 12 0) |> ignore)
        let tAttr =
            median3 (fun () ->
                let texels = Region.resolve s l f p1
                let rs = Region.stats s l f texels
                let att = Attribution.region l sim.Lights (Fields.dims s) texels
                Panels.explain s l sim.Cols rs true (Some (Attribution.shares s att)) |> ignore)
        let tOpt = median3 (fun () -> Optimizer.run s l sim.Cols |> ignore)
        let tFields = median3 (fun () -> Display.colors (display (Fields.compute s2 l sim.Cols stats)) |> ignore)
        let rows =
            [ "all columns", tAll, 3000.0
              "one light", tLight, 150.0
              "attribution P1", tAttr, 50.0
              "optimizer", tOpt, 2000.0
              "fields+colors after dimming", tFields, 50.0 ]
        let ok = rows |> List.forall (fun (_, t, budget) -> t <= 2.0 * budget)
        check ok (String.Join("; ", rows |> List.map (fun (n, t, b) -> sprintf "%s=%.1f ms (budget %.0f)" n t b)) + "; median of 3 after one warm-up run")

    let private t19 () =
        let snapshot (id : string) (sim : FullSim) (s : SceneState) : Scenario =
            { Id = id; Name = id; State = s; Summary = Panels.summary s (Fields.computeFull sim s) }
        // Office
        let s =
            Presets.office ()
            |> Edit.setMode 1 |> get
            |> Edit.moveLight "L-0-0" 1 |> get
            |> Edit.setDimming "L-4-0" 0.5 |> get
            |> Edit.moveBox "M1" 7.75 4.0 |> get
            |> Edit.paintDisc 0 (V3.mk 3.0 3.0 0.0) 0.5 0 |> get
        let sim = Sim.buildAll s
        let l = sim.Geo.Layout
        let f = Fields.computeFull sim s
        let texels = Region.resolve s l f (Region.named "P1").Value
        let rs = Region.stats s l f texels
        let att = Attribution.region l sim.Lights (Fields.dims s) texels
        let vm = Panels.explain s l sim.Cols rs true (Some (Attribution.shares s att))
        let sb1 = s.Boxes |> Array.findIndex (fun b -> b.Id = "SB1")
        let preview = get (Suggest.preview sim f texels att.Sole.[sb1] (Edit.deleteBox "SB1"))
        let opt = Optimizer.run s l sim.Cols
        let s = get (Edit.setDimmings (Optimizer.levels s opt) s)
        let costVm = Panels.cost s l sim.Cols (Fields.colStats l sim.Cols) (Fields.computeFull sim s) texels None
        let sc1 = snapshot "S1" sim s
        // Hall
        let h = Presets.hall ()
        let hsim = Sim.buildAll h
        let hf = Fields.computeFull hsim h
        let htexels = Region.resolve h hsim.Geo.Layout hf (Region.named "H1").Value
        let hrs = Region.stats h hsim.Geo.Layout hf htexels
        let list1 = Suggest.list1 hsim h hf hrs
        let list2 = Suggest.list2 h hf
        let rows = Panels.suggestions h (Some hrs) (Some list1) list2
        if list1.Length = 0 then Fail "no suggestion for H1"
        else
            let h2 = get (Suggest.apply list1.[0] h)
            let hsim2 = Sim.buildAll h2
            let sc2 = snapshot "S2" hsim2 h2
            let colors =
                Display.colors { Scene = h2; Layout = hsim2.Geo.Layout; Fields = Fields.computeFull hsim2 h2
                                 Light = None; JointMap = None; Reference = None; Region = htexels; Tints = vm.Tints }
            let text = Json.fileToJson { Current = h2; Scenarios = [| sc1; sc2 |]; Reference = None }
            let file = get (Json.fileOfJson text)
            let scenVm = Panels.scenarios h2.View.Unit file.Scenarios file.Reference sc2.Summary
            check (file.Scenarios.Length = 2 && file.Current = h2)
                (sprintf "scenarios=%d; office: P1 cause=%s previewWithoutSB1 simulated=%.1f lx, optimize P %.0f→%.0f W, cost rows=%d; hall: applied \"%s\", suggestion rows=%d+%d, colours=%d bytes, file=%d chars, scatter dots=%d"
                    file.Scenarios.Length vm.CauseName preview.Simulated opt.PowerBefore opt.PowerAfter costVm.Lights.Length
                    list1.[0].Text rows.List1.Length rows.List2.Length colors.Length text.Length scenVm.Dots.Length)

    let private tests : Map<int, unit -> Outcome> =
        Map.ofList [
            1, t1; 2, t2; 3, t3; 4, t4; 5, t5; 6, t6; 7, t7; 8, t8; 9, t9; 10, t10
            11, t11; 12, t12; 13, t13; 14, t14; 15, t15; 16, t16; 17, t17; 18, t18; 19, t19; 20, t20 ]

    let runTo (out : IO.TextWriter) : int =
        let mutable passed = 0
        let mutable failed = 0
        let mutable notrun = 0
        for id in 1 .. 20 do
            let outcome =
                match Map.tryFind id tests with
                | Some f -> (try f () with e -> Fail ("exception: " + e.Message))
                | None -> NotRun "not implemented yet"
            let word, msg =
                match outcome with
                | Pass m -> passed <- passed + 1; "PASS", m
                | Fail m -> failed <- failed + 1; "FAIL", m
                | NotRun m -> notrun <- notrun + 1; "NOT RUN", m
            out.WriteLine(sprintf "T%02d %s %s" id word msg)
        let _, msOffice = timed (fun () -> Sim.buildAll officeScene.Value)
        let _, msHall = timed (fun () -> Sim.buildAll hallScene.Value)
        out.WriteLine(sprintf "TIMING Sim.buildAll office=%.0f ms hall=%.0f ms" msOffice msHall)
        out.WriteLine(sprintf "SUMMARY passed=%d failed=%d notrun=%d" passed failed notrun)
        failed

    let run () : int = runTo Console.Out
