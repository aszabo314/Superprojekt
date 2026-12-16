namespace Lightsim

open System.Threading.Tasks

type SuggestionKind =
    | Raise
    | Add
    | Move
    | RemoveBox
    | Optimize
    | RemoveLight
    | LowUtil

type Suggestion =
    { Kind : SuggestionKind
      Light : string option
      Type : string option
      Mount : int option
      Box : string option
      Gain : float               // predicted gain on E_R in lx
      GainMax : float option     // joint value of a REMOVE_BOX suggestion
      Coverage : float
      AddedPower : float         // W
      SideEffect : int option
      Text : string }

type PreviewResult =
    { State : SceneState; Sim : FullSim; Fields : Fields
      Predicted : float; Simulated : float }

module Suggest =

    let kindName (k : SuggestionKind) =
        match k with
        | Raise -> "RAISE"
        | Add -> "ADD"
        | Move -> "MOVE"
        | RemoveBox -> "REMOVE_BOX"
        | Optimize -> "OPTIMIZE"
        | RemoveLight -> "REMOVE_LIGHT"
        | LowUtil -> "LOW_UTIL"

    let parseKind (name : string) =
        match name with
        | "RAISE" -> Some Raise
        | "ADD" -> Some Add
        | "MOVE" -> Some Move
        | "REMOVE_BOX" -> Some RemoveBox
        | "OPTIMIZE" -> Some Optimize
        | "REMOVE_LIGHT" -> Some RemoveLight
        | "LOW_UTIL" -> Some LowUtil
        | _ -> None

    let private kindOrder (k : SuggestionKind) =
        match k with
        | Raise -> 0
        | Move -> 1
        | Add -> 2
        | RemoveBox -> 3
        | _ -> 4

    let private blank kind text =
        { Kind = kind; Light = None; Type = None; Mount = None; Box = None
          Gain = 0.0; GainMax = None; Coverage = 0.0; AddedPower = 0.0; SideEffect = None; Text = text }

    let private mountText (s : SceneState) (m : int) =
        let struct (x, y) = Layout.mountPos s.Mount m
        sprintf "%d (%.1f, %.1f)" m x y

    // List 1: edits that fix the deficit of the region. `sim` holds the ray
    // records of the lights of `s`, in the same order.
    let list1 (sim : FullSim) (s : SceneState) (f : Fields) (rs : RegionStats) : Suggestion[] =
        if rs.Texels.Length = 0 || rs.Deficit <= 0.0 then [||]
        else
            let l = sim.Geo.Layout
            let texels = rs.Texels
            let deficit = rs.Deficit
            let weights = texels |> Array.map (fun i -> l.Area.[i] / rs.Area)
            let adirR, aindR, _ = Region.lightMeans l sim.Cols texels
            let aR j = adirR.[j] + aindR.[j]
            let rad = 2.0 * s.Room.Size.Z
            let hdist (m : int) =
                let struct (x, y) = Layout.mountPos s.Mount m
                sqrt ((x - rs.Centroid.X) * (x - rs.Centroid.X) + (y - rs.Centroid.Y) * (y - rs.Centroid.Y))
            let mounts =
                [| for m in 0 .. Layout.mountCount s.Mount - 1 do
                    if Edit.mountFree s None m && hdist m <= rad then yield m |]
            let virtualMean typeKey mount yaw =
                let e = Rays.directOn l s typeKey mount yaw texels
                let mutable acc = 0.0
                for k in 0 .. e.Length - 1 do acc <- acc + weights.[k] * e.[k]
                acc

            let raise =
                [| for j in 0 .. s.Lights.Length - 1 do
                    let x = s.Lights.[j]
                    if not x.Locked && x.D < 1.0 && aR j > 0.0 then
                        let t = Catalog.lightType x.Type
                        yield { blank Raise (sprintf "Raise %s (%s) from %.0f %% to 100 %%." x.Id x.Type (x.D * 100.0)) with
                                    Light = Some x.Id; Type = Some x.Type
                                    Gain = (1.0 - x.D) * aR j
                                    AddedPower = Emission.power t 1.0 - Emission.power t x.D } |]

            let addCandidates = [| for m in mounts do for t in Catalog.lightTypes do yield m, t |]
            let addGain = Array.zeroCreate<float> addCandidates.Length
            Parallel.For(0, addCandidates.Length, fun c ->
                let (m, t) = addCandidates.[c]
                addGain.[c] <- virtualMean t.Key m 0) |> ignore
            let add =
                addCandidates |> Array.mapi (fun c (m, t) ->
                    { blank Add (sprintf "Add %s at mounting point %s." t.Key (mountText s m)) with
                        Type = Some t.Key; Mount = Some m
                        Gain = addGain.[c]; AddedPower = Emission.power t 1.0 })

            let nearest =
                [| for j in 0 .. s.Lights.Length - 1 do if not s.Lights.[j].Locked then yield j |]
                |> Array.sortBy (fun j -> hdist s.Lights.[j].Mount, j)
                |> Array.truncate 6
            let moveCandidates = [| for j in nearest do for m in mounts do yield j, m |]
            let moveGain = Array.zeroCreate<float> moveCandidates.Length
            Parallel.For(0, moveCandidates.Length, fun c ->
                let (j, m) = moveCandidates.[c]
                let x = s.Lights.[j]
                if x.D > 0.0 then moveGain.[c] <- x.D * virtualMean x.Type m x.Yaw - x.D * aR j) |> ignore
            let move =
                moveCandidates |> Array.mapi (fun c (j, m) ->
                    let x = s.Lights.[j]
                    { blank Move (sprintf "Move %s (%s) to mounting point %s." x.Id x.Type (mountText s m)) with
                        Light = Some x.Id; Type = Some x.Type; Mount = Some m; Gain = moveGain.[c] })

            let att = Attribution.region l sim.Lights (Fields.dims s) texels
            let removeBox =
                [| for k in 0 .. s.Boxes.Length - 1 do
                    let b = s.Boxes.[k]
                    if b.Movable && att.Joint.[k] > 0.0 then
                        yield { blank RemoveBox (sprintf "Remove or relocate %s (%s)." b.Id b.Kind) with
                                    Box = Some b.Id; Gain = att.Sole.[k]; GainMax = Some att.Joint.[k] } |]

            let sortId (g : Suggestion) =
                (match g.Kind with
                 | RemoveBox -> defaultArg g.Box ""
                 | Add -> defaultArg g.Type ""
                 | _ -> defaultArg g.Light ""), defaultArg g.Mount -1
            // A box is kept when the upper end of its range reaches the limit:
            // boxes that block only together have sole = 0.
            let reach (g : Suggestion) = defaultArg g.GainMax g.Gain
            let sorted =
                Array.concat [ raise; move; add; removeBox ]
                |> Array.filter (fun g -> reach g >= 0.05 * deficit)
                |> Array.map (fun g -> { g with Coverage = (min g.Gain deficit) / deficit })
                |> Array.sortWith (fun a b ->
                    let c = compare b.Coverage a.Coverage
                    if c <> 0 then c
                    else
                        let c = compare a.AddedPower b.AddedPower
                        if c <> 0 then c
                        else
                            let c = compare (kindOrder a.Kind) (kindOrder b.Kind)
                            if c <> 0 then c
                            else
                                let c = compare b.Gain a.Gain
                                if c <> 0 then c else compare (sortId a) (sortId b))
            let perKind = System.Collections.Generic.Dictionary<SuggestionKind, int>()
            let kept =
                sorted
                |> Array.filter (fun g ->
                    let n = match perKind.TryGetValue g.Kind with | true, n -> n | _ -> 0
                    perKind.[g.Kind] <- n + 1
                    n < 3)
                |> Array.truncate TOP_N

            let inRegion = System.Collections.Generic.HashSet<int>(texels)
            kept |> Array.map (fun g ->
                match g.Kind, g.Light, g.Mount with
                | Move, Some id, Some m ->
                    let j = s.Lights |> Array.findIndex (fun x -> x.Id = id)
                    let x = s.Lights.[j]
                    let dirV = Rays.directOn l s x.Type m x.Yaw f.Targets
                    let col = sim.Cols.[j]
                    let mutable fall = 0
                    for k in 0 .. f.Targets.Length - 1 do
                        let i = f.Targets.[k]
                        if not (inRegion.Contains i) && Fields.met f.E.[i] f.Tgt.[i] then
                            let e = f.E.[i] - x.D * (float col.Adir.[i] + float col.Aind.[i]) + x.D * dirV.[k]
                            if not (Fields.met e f.Tgt.[i]) then fall <- fall + 1
                    { g with SideEffect = Some fall }
                | _ -> g)

    // List 2: edits that reduce cost.
    let list2 (s : SceneState) (f : Fields) : Suggestion[] =
        let removable =
            [| for j in 0 .. s.Lights.Length - 1 do
                if not s.Lights.[j].Locked && f.Removal.[j] = 0 then yield j |]
            |> Array.sortBy (fun j -> -f.P.[j], j)
        let low =
            [| for j in 0 .. s.Lights.Length - 1 do
                if not (Array.contains j removable) && f.Util.[j] < 0.25 then yield j |]
            |> Array.sortBy (fun j -> f.Util.[j], j)
        Array.concat [
            [| blank Optimize "Optimize dimming." |]
            removable |> Array.map (fun j ->
                let x = s.Lights.[j]
                { blank RemoveLight (sprintf "Remove %s (%s). No target falls below its level. Saves %s." x.Id x.Type (Fmt.power s.View.Unit f.P.[j])) with
                    Light = Some x.Id; Type = Some x.Type; AddedPower = -f.P.[j] })
            low |> Array.map (fun j ->
                let x = s.Lights.[j]
                { blank LowUtil (sprintf "%s delivers %.0f %% of its power to target need." x.Id (f.Util.[j] * 100.0)) with
                    Light = Some x.Id; Type = Some x.Type }) ]
        |> Array.truncate TOP_N

    let apply (g : Suggestion) (s : SceneState) : Result<SceneState, string> =
        match g.Kind, g.Light, g.Type, g.Mount, g.Box with
        | Raise, Some id, _, _, _ -> Edit.setDimming id 1.0 s
        | Add, _, Some t, Some m, _ -> Edit.addLight t m s
        | Move, Some id, _, Some m, _ -> Edit.moveLight id m s
        | RemoveBox, _, _, _, Some id -> Edit.deleteBox id s
        | RemoveLight, Some id, _, _, _ -> Edit.deleteLight id s
        | _ -> Error "This suggestion cannot be applied directly."

    // Applies `edit` to a copy, simulates it in full and measures the gain of
    // E on the texels of the region.
    let preview (before : FullSim) (fBefore : Fields) (texels : int[]) (predicted : float)
                (edit : SceneState -> Result<SceneState, string>) : Result<PreviewResult, string> =
        match edit before.Scene with
        | Error e -> Error e
        | Ok state ->
            let sim = Sim.buildAll state
            let fields = Fields.computeFull sim state
            let after = Region.remap before.Geo.Layout texels sim.Geo.Layout
            let eBefore = Region.meanOf before.Geo.Layout texels fBefore.E
            let eAfter = Region.meanOf sim.Geo.Layout after fields.E
            Ok { State = state; Sim = sim; Fields = fields; Predicted = predicted; Simulated = eAfter - eBefore }
