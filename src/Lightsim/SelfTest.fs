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
        let count = float (Numerics.BitOperations.PopCount o)
        let shap k = if o &&& (1UL <<< k) <> 0UL then w / count else 0.0
        let sole k = if o = (1UL <<< k) then w else 0.0
        let joint k = if o &&& (1UL <<< k) <> 0UL then w else 0.0
        let without (ids : string list) =
            let s' = { s with Boxes = s.Boxes |> Array.filter (fun b -> not (List.contains b.Id ids)) }
            let l' = Layout.build s'
            float (Rays.build l' s' "TESTLAMB" 10 0).Adir.[i]
        let noB1 = without [ "B1" ]
        let none = without [ "B1"; "B2" ]
        let ok =
            abs (c.X - 4.625) < 1e-9 && abs (c.Y - 3.125) < 1e-9
            && w > 0.0 && o = 3UL
            && rel (shap 0) (w / 2.0) <= 1e-9 && rel (shap 1) (w / 2.0) <= 1e-9
            && sole 0 = 0.0 && sole 1 = 0.0
            && joint 0 = w && joint 1 = w
            && noB1 = 0.0 && rel none w <= 1e-5
        check ok (sprintf "set=%d w=%.4f shap=(%.4f, %.4f) sole=(%.1f, %.1f) joint=(%.4f, %.4f) withoutB1=%.4f withoutBoth=%.4f"
                    o w (shap 0) (shap 1) (sole 0) (sole 1) (joint 0) (joint 1) noB1 none)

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

    let private tests : Map<int, unit -> Outcome> =
        Map.ofList [
            1, t1; 2, t2; 3, t3; 4, t4; 5, t5; 7, t7; 9, t9; 11, t11; 15, t15; 18, t18; 20, t20 ]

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
