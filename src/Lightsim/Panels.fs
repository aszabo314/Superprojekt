namespace Lightsim

type StatusVM =
    { Power : string; Fulfilment : string; Lights : string; Investment : string; Scenario : string }

type HoverVM = { Title : string; Lines : (string * string)[] }

type LightPropsVM =
    { Id : string; Type : string; Mount : string; Yaw : int; D : float; Locked : bool
      Power : string; Utilisation : string; Removal : string }

type BoxPropsVM =
    { Id : string; Kind : string; Position : string; Size : string
      TopZone : int      // zone index, -1 = none
      Movable : bool }

type ExplainLightRow =
    { LightId : string           // "" on the row "other (n)"
      Label : string
      TypeKey : string
      Dim : string
      Direct : float; Indirect : float; Blocked : float; Headroom : float
      Distance : string }

type ExplainOccluderRow =
    { BoxId : string             // "" on the row "other (n)"
      Label : string
      Kind : string
      Movable : bool
      Shap : float; Sole : float; Joint : float }

type LinkVM = { LightId : string; Color : string; Width : float; From : V3; To : V3[] }

type ExplainVM =
    { HasRegion : bool
      FromProbe : bool
      Header : (string * string)[]
      Tgt : float; E : float; Deficit : float; Fulfilment : float
      Cause : int
      CauseName : string
      CauseColor : string
      Sentence : string
      Direct : float; Indirect : float; Headroom : float; Blocked : float
      Lights : ExplainLightRow[]
      LightBarMax : float
      Occluders : ExplainOccluderRow[] option
      OccluderBarMax : float
      Links : LinkVM[]
      Tints : (int * float)[] }

type SplitPart = { Name : string; Share : float; Text : string }

type ZoneRow =
    { ZoneId : string; Name : string; Color : string
      Area : string; Target : string; Mean : string; Min : string; Uniformity : string
      Fulfilled : string; FulfilledShare : float
      Power : string; Overshoot : string; Counterfactual : string }

type CostLightRow =
    { LightId : string; TypeKey : string; Dim : string; Power : string
      Need : string; Over : string; Off : string
      NeedShare : float; OverShare : float; OffShare : float
      Util : string; Removal : string }

type RegionCost =
    { Cost : string; Share : string; Density : string
      Lights : (string * string * float)[] }      // light id, power, share of the region cost

type CostVM =
    { Total : string
      Split : SplitPart[]
      Surfaces : SplitPart[]
      Zones : ZoneRow[]
      Lights : CostLightRow[]
      Region : RegionCost option }

type SuggestRow =
    { Index : int
      Kind : string
      Text : string
      Gain : string; Coverage : string; CoverageShare : float
      AddedPower : string; PerWatt : string; SideEffect : string }

type SuggestVM = { Note : string; List1 : SuggestRow[]; List2 : SuggestRow[] }

type ScenarioRow =
    { ScenarioId : string; Name : string
      Power : string; Fulfilment : string; WorstZone : string
      Lights : string; Investment : string; Unneeded : string
      IsReference : bool }

type ScatterDot = { DotId : string; Label : string; X : float; Y : float; Hollow : bool }

type ScenarioVM = { Rows : ScenarioRow[]; Dots : ScatterDot[]; XLabel : string; XMax : string }

module Panels =

    let private money (x : float) = sprintf "%.0f EUR" x

    let status (s : SceneState) (f : Fields) : StatusVM =
        { Power = Fmt.power s.View.Unit f.PTotal
          Fulfilment = Fmt.pct f.Fulfilment
          Lights = string s.Lights.Length
          Investment = money (Fields.investment s)
          Scenario = s.Name }

    let causeName (cause : int) = if cause <= 0 then "No deficit" else Catalog.causeNames.[cause - 1]

    let causeColor (cause : int) = if cause <= 0 then Catalog.causeNoDeficitColor else Catalog.causeColors.[cause - 1]

    let hoverTexel (s : SceneState) (l : Layout) (f : Fields) (i : int) : HoverVM =
        let face = l.Faces.[l.FaceOf.[i]]
        let title =
            if face.Box < 0 then sprintf "%s · %s" face.ObjId face.Name
            else sprintf "%s · %s · %s" face.ObjId s.Boxes.[face.Box].Kind face.Name
        if not l.Valid.[i] then { Title = title; Lines = [| "", "covered" |] }
        else
            let z = f.Zone.[i]
            { Title = title
              Lines =
                [| yield "E", sprintf "%s (direct %.0f, indirect %.0f)" (Fmt.lx f.E.[i]) f.Edir.[i] f.Eind.[i]
                   if z >= 0 then
                       yield "Zone", sprintf "%s, target %s" s.Zones.[z].Name (Fmt.lx f.Tgt.[i])
                       yield "Fulfilment", Fmt.pct (f.E.[i] / f.Tgt.[i])
                       yield "Cause", causeName f.Cause.[i]
                   else yield "Zone", "none"
                   yield "Cost density", sprintf "%s/m²" (Fmt.power s.View.Unit f.C.[i]) |] }

    let hoverLight (s : SceneState) (id : string) : HoverVM option =
        s.Lights |> Array.tryFind (fun x -> x.Id = id) |> Option.map (fun x ->
            { Title = sprintf "%s · %s" x.Id x.Type
              Lines =
                [| "Dimming", sprintf "%.0f %%%s" (x.D * 100.0) (if x.Locked then " (locked)" else "")
                   "Power", Fmt.power s.View.Unit (Emission.power (Catalog.lightType x.Type) x.D) |] })

    // `f` must be aligned with s.Lights; without it the derived rows stay empty.
    let lightProps (s : SceneState) (f : Fields option) (id : string) : LightPropsVM option =
        s.Lights |> Array.tryFindIndex (fun x -> x.Id = id) |> Option.map (fun j ->
            let x = s.Lights.[j]
            let struct (mx, my) = Layout.mountPos s.Mount x.Mount
            let util, removal =
                match f with
                | Some f when f.Util.Length = s.Lights.Length ->
                    Fmt.pct f.Util.[j],
                    (if f.Removal.[j] = 0 then "safe"
                     else sprintf "%d target texels fall below their level" f.Removal.[j])
                | _ -> "", ""
            { Id = x.Id; Type = x.Type
              Mount = sprintf "%d (%.2f, %.2f)" x.Mount mx my
              Yaw = x.Yaw; D = x.D; Locked = x.Locked
              Power = Fmt.power s.View.Unit (Emission.power (Catalog.lightType x.Type) x.D)
              Utilisation = util; Removal = removal })

    let boxProps (s : SceneState) (id : string) : BoxPropsVM option =
        s.Boxes |> Array.tryFind (fun b -> b.Id = id) |> Option.map (fun b ->
            { Id = b.Id; Kind = b.Kind
              Position = sprintf "%.2f, %.2f" b.X0 b.Y0
              Size = sprintf "%.2f × %.2f × %.2f m" b.Size.X b.Size.Y b.Size.Z
              TopZone = b.FaceZones.[0]
              Movable = b.Movable })

    let private sentence (rs : RegionStats) =
        match rs.Cause with
        | 1 -> sprintf "Installed lights at 100 %% would add %.0f lx. The deficit is %.0f lx." rs.Gdim rs.Deficit
        | 2 -> sprintf "Occluders block %.0f lx of direct light. The deficit is %.0f lx." rs.Gocc rs.Deficit
        | 3 -> sprintf "Dimming (%.0f lx) and occlusion (%.0f lx) together cover the deficit of %.0f lx." rs.Gdim rs.Gocc rs.Deficit
        | 4 ->
            sprintf "Installed lights cannot deliver the target. %.0f lx are missing even with all lights at 100 %% and all occluders removed."
                (rs.Deficit - rs.Gboth)
        | _ -> sprintf "Target met. Margin %.0f lx." (rs.E - rs.Tgt)

    let private emptyExplain : ExplainVM =
        { HasRegion = false; FromProbe = false; Header = [||]
          Tgt = 0.0; E = 0.0; Deficit = 0.0; Fulfilment = 1.0
          Cause = 0; CauseName = causeName 0; CauseColor = causeColor 0
          Sentence = "No target texel has a deficit. Use the probe tool to inspect a region."
          Direct = 0.0; Indirect = 0.0; Headroom = 0.0; Blocked = 0.0
          Lights = [||]; LightBarMax = 1.0; Occluders = None; OccluderBarMax = 1.0
          Links = [||]; Tints = [||] }

    // `occluders` is None until the server has answered.
    let explain (s : SceneState) (l : Layout) (cols : Columns[]) (rs : RegionStats) (fromProbe : bool)
                (occluders : OccluderShare[] option) : ExplainVM =
        if rs.Texels.Length = 0 then { emptyExplain with FromProbe = fromProbe }
        else
            let adirR, aindR, blkR = Region.lightMeans l cols rs.Texels
            let n = s.Lights.Length
            let potential j = adirR.[j] + aindR.[j] + blkR.[j]
            let order = [| 0 .. n - 1 |] |> Array.sortBy (fun j -> -(potential j), j)
            let top = Array.truncate TOP_N order
            let rest = Array.skip top.Length order
            let lightRow (j : int) : ExplainLightRow =
                let x = s.Lights.[j]
                let struct (mx, my) = Layout.mountPos s.Mount x.Mount
                let dist = sqrt ((mx - rs.Centroid.X) * (mx - rs.Centroid.X) + (my - rs.Centroid.Y) * (my - rs.Centroid.Y))
                { LightId = x.Id; Label = x.Id; TypeKey = x.Type; Dim = sprintf "%.0f %%" (x.D * 100.0)
                  Direct = x.D * adirR.[j]; Indirect = x.D * aindR.[j]; Blocked = x.D * blkR.[j]
                  Headroom = (1.0 - x.D) * (adirR.[j] + aindR.[j])
                  Distance = sprintf "%.1f m" dist }
            let rows = top |> Array.map lightRow
            let rows =
                if rest.Length = 0 then rows
                else
                    let r = rest |> Array.map lightRow
                    Array.append rows
                        [| { LightId = ""; Label = sprintf "other (%d)" rest.Length; TypeKey = ""; Dim = ""
                             Direct = r |> Array.sumBy (fun x -> x.Direct); Indirect = r |> Array.sumBy (fun x -> x.Indirect)
                             Blocked = r |> Array.sumBy (fun x -> x.Blocked); Headroom = r |> Array.sumBy (fun x -> x.Headroom)
                             Distance = "" } |]
            let barMax = rows |> Array.fold (fun m r -> max m (r.Direct + r.Indirect + r.Blocked + r.Headroom)) 1e-9
            let occRows, tints =
                match occluders with
                | None -> None, [||]
                | Some shares ->
                    let sorted = shares |> Array.filter (fun o -> o.Joint > 0.0) |> Array.sortBy (fun o -> -o.Shap, o.Id)
                    let row (o : OccluderShare) : ExplainOccluderRow =
                        let b = s.Boxes |> Array.tryFind (fun b -> b.Id = o.Id)
                        { BoxId = o.Id; Label = o.Id
                          Kind = (match b with Some b -> b.Kind | None -> "")
                          Movable = (match b with Some b -> b.Movable | None -> false)
                          Shap = o.Shap; Sole = o.Sole; Joint = o.Joint }
                    let topRows = sorted |> Array.truncate TOP_N |> Array.map row
                    let others = Array.skip topRows.Length sorted
                    let all =
                        if others.Length = 0 then topRows
                        else
                            Array.append topRows
                                [| { BoxId = ""; Label = sprintf "other (%d)" others.Length; Kind = ""; Movable = false
                                     Shap = others |> Array.sumBy (fun o -> o.Shap)
                                     Sole = others |> Array.sumBy (fun o -> o.Sole)
                                     Joint = others |> Array.sumBy (fun o -> o.Joint) } |]
                    let maxShap = sorted |> Array.fold (fun m o -> max m o.Shap) 0.0
                    let tints =
                        [| for o in sorted do
                            if o.Shap > 0.0 && maxShap > 0.0 then
                                match s.Boxes |> Array.tryFindIndex (fun b -> b.Id = o.Id) with
                                | Some k -> yield k, 0.2 + 0.6 * o.Shap / maxShap
                                | None -> () |]
                    Some all, tints
            let occMax =
                match occRows with
                | Some r -> r |> Array.fold (fun m o -> max m o.Joint) 1e-9
                | None -> 1.0
            let links =
                if not fromProbe then [||]
                else
                    let maxPot = top |> Array.fold (fun m j -> max m (potential j)) 0.0
                    [| for j in top do
                        if potential j > 0.0 then
                            let x = s.Lights.[j]
                            let seen = adirR.[j] + blkR.[j]
                            let b = if seen > 0.0 then blkR.[j] / seen else 0.0
                            yield { LightId = x.Id
                                    Color = (if b < 0.05 then Catalog.linkGreen elif b > 0.95 then Catalog.linkRed else Catalog.linkOrange)
                                    Width = 1.0 + 3.0 * potential j / maxPot
                                    From = rs.Centroid
                                    To = Layout.samplePositions s x.Type x.Mount x.Yaw } |]
            let faces =
                if not fromProbe then "all target texels with a deficit"
                elif rs.FaceKeys.Length <= 3 then System.String.Join(", ", rs.FaceKeys)
                else sprintf "%s, +%d more" (System.String.Join(", ", Array.truncate 3 rs.FaceKeys)) (rs.FaceKeys.Length - 3)
            { HasRegion = true; FromProbe = fromProbe
              Header =
                [| yield "Faces", faces
                   yield "Area", sprintf "%.2f m² (%d texels)" rs.Area rs.Texels.Length
                   yield "Target", Fmt.lx rs.Tgt
                   if rs.RefCount > 0 then
                       yield "", sprintf "%d texels without a zone use the reference level of %.0f lx." rs.RefCount s.View.ReferenceLevel
                   yield "Illuminance", Fmt.lx rs.E
                   yield "Deficit", Fmt.lx rs.Deficit
                   yield "Fulfilment", Fmt.pct rs.Fulfilment |]
              Tgt = rs.Tgt; E = rs.E; Deficit = rs.Deficit; Fulfilment = rs.Fulfilment
              Cause = rs.Cause; CauseName = causeName rs.Cause; CauseColor = causeColor rs.Cause
              Sentence = sentence rs
              Direct = rs.Edir; Indirect = rs.Eind; Headroom = rs.Gdim; Blocked = rs.Gocc
              Lights = rows; LightBarMax = barMax
              Occluders = occRows; OccluderBarMax = occMax
              Links = links; Tints = tints }

    let private part (unit : PowerUnit) (total : float) (name : string) (watt : float) : SplitPart =
        let share = if total > 0.0 then watt / total else 0.0
        { Name = name; Share = share; Text = sprintf "%s (%s)" (Fmt.power unit watt) (Fmt.pct share) }

    // `zoneCosts`: counterfactual cost in W by zone id, None until requested.
    let cost (s : SceneState) (l : Layout) (cols : Columns[]) (stats : ColStats) (f : Fields)
             (regionTexels : int[]) (zoneCosts : Map<string, float> option) : CostVM =
        let unit = s.View.Unit
        let pw = Fmt.power unit
        let zones =
            f.Zones |> Array.map (fun z ->
                let zone = s.Zones.[z.Zone]
                { ZoneId = zone.Id; Name = zone.Name; Color = zone.Color
                  Area = sprintf "%.1f m²" z.Area
                  Target = Fmt.lx z.Target; Mean = Fmt.lx z.Mean; Min = Fmt.lx z.Min
                  Uniformity = sprintf "%.2f" z.Uniformity
                  Fulfilled = Fmt.pct z.Fulfilled; FulfilledShare = z.Fulfilled
                  Power = pw z.Power; Overshoot = pw z.Overshoot
                  Counterfactual =
                    (match zoneCosts |> Option.bind (Map.tryFind zone.Id) with
                     | Some w -> pw w
                     | None -> "") })
        let lights =
            [| 0 .. s.Lights.Length - 1 |]
            |> Array.sortBy (fun j -> f.Util.[j], j)
            |> Array.map (fun j ->
                let x = s.Lights.[j]
                let p = f.P.[j]
                let share (w : float) = if p > 0.0 then w / p else 0.0
                { LightId = x.Id; TypeKey = x.Type; Dim = sprintf "%.0f %%" (x.D * 100.0); Power = pw p
                  Need = pw f.LightNeed.[j]; Over = pw f.LightOver.[j]; Off = pw f.LightOff.[j]
                  NeedShare = share f.LightNeed.[j]; OverShare = share f.LightOver.[j]; OffShare = share f.LightOff.[j]
                  Util = Fmt.pct f.Util.[j]
                  Removal = (if f.Removal.[j] = 0 then "safe" else string f.Removal.[j]) })
        let region =
            if regionTexels.Length = 0 then None
            else
                let mutable area = 0.0
                let mutable c = 0.0
                for i in regionTexels do
                    area <- area + l.Area.[i]
                    c <- c + l.Area.[i] * f.C.[i]
                let perLight =
                    [| for j in 0 .. s.Lights.Length - 1 do
                        if stats.S.[j] > 0.0 then
                            let adir = cols.[j].Adir
                            let mutable acc = 0.0
                            for i in regionTexels do acc <- acc + l.Area.[i] * float adir.[i]
                            let w = f.P.[j] * acc / stats.S.[j]
                            if w > 0.0 then yield j, w |]
                    |> Array.sortBy (fun (j, w) -> -w, j)
                    |> Array.truncate TOP_N
                Some { Cost = pw c
                       Share = Fmt.pct (if f.PTotal > 0.0 then c / f.PTotal else 0.0)
                       Density = sprintf "%s/m²" (pw (if area > 0.0 then c / area else 0.0))
                       Lights = perLight |> Array.map (fun (j, w) -> s.Lights.[j].Id, pw w, (if c > 0.0 then w / c else 0.0)) }
        { Total = pw f.PTotal
          Split = [| part unit f.PTotal "Needed" f.PNeed; part unit f.PTotal "Overshoot" f.POver; part unit f.PTotal "Off target" f.POff |]
          Surfaces = Layout.surfaceNames |> Array.mapi (fun k name -> part unit f.PTotal name f.BySurface.[k])
          Zones = zones; Lights = lights; Region = region }

    let optimizeLine (unit : PowerUnit) (r : OptResult) : string =
        sprintf "Power %s → %s. Fulfilment %s → %s. Unreachable texels: %d."
            (Fmt.power unit r.PowerBefore) (Fmt.power unit r.PowerAfter)
            (Fmt.pct r.FulfilmentBefore) (Fmt.pct r.FulfilmentAfter) r.Unreachable

    let private suggestRow (unit : PowerUnit) (index : int) (g : Suggestion) : SuggestRow =
        let list1 = match g.Kind with Raise | Add | Move | RemoveBox -> true | _ -> false
        { Index = index
          Kind = Suggest.kindName g.Kind
          Text = g.Text
          Gain =
            (match g.GainMax with
             | Some mx when sprintf "%.0f" mx <> sprintf "%.0f" g.Gain -> sprintf "+%.0f to +%.0f lx" g.Gain mx
             | _ -> if list1 then sprintf "+%.0f lx" g.Gain else "")
          Coverage = (if list1 then Fmt.pct g.Coverage else "")
          CoverageShare = g.Coverage
          AddedPower = (if list1 then (if g.AddedPower > 0.0 then "+" + Fmt.power unit g.AddedPower else "none") else "")
          PerWatt = (if list1 && g.AddedPower > 0.0 then sprintf "%.1f lx/W" (g.Gain / g.AddedPower) else "")
          SideEffect =
            (match g.SideEffect with
             | Some 0 -> "no target falls below its level"
             | Some n -> sprintf "%d target texels fall below their level" n
             | None -> "") }

    // `list1` is None while no answer of the server is present.
    let suggestions (s : SceneState) (rs : RegionStats option) (list1 : Suggestion[] option) (list2 : Suggestion[]) : SuggestVM =
        let note =
            match rs, list1 with
            | None, _ -> "Probe a region to get suggestions for it."
            | Some r, _ when r.Deficit <= 0.0 -> "The region meets its target."
            | Some _, None -> "Computing suggestions…"
            | Some _, Some [||] -> "No edit with a predicted gain of at least 5 % of the deficit was found."
            | _ -> ""
        { Note = note
          List1 = list1 |> Option.defaultValue [||] |> Array.mapi (suggestRow s.View.Unit)
          List2 = list2 |> Array.mapi (suggestRow s.View.Unit) }

    let summary (s : SceneState) (f : Fields) : ScenarioSummary =
        { Power = f.PTotal
          Fulfilment = f.Fulfilment
          WorstZone = (if f.WorstZone >= 0 then f.Zones.[f.WorstZone].Fulfilled else 1.0)
          Lights = s.Lights.Length
          Investment = Fields.investment s
          Unneeded = (if f.PTotal > 0.0 then (f.POver + f.POff) / f.PTotal else 0.0) }

    let scenarios (unit : PowerUnit) (list : Scenario[]) (reference : string option) (current : ScenarioSummary) : ScenarioVM =
        let rows =
            list |> Array.map (fun sc ->
                let m = sc.Summary
                { ScenarioId = sc.Id; Name = sc.Name
                  Power = Fmt.power unit m.Power; Fulfilment = Fmt.pct m.Fulfilment; WorstZone = Fmt.pct m.WorstZone
                  Lights = string m.Lights; Investment = money m.Investment; Unneeded = Fmt.pct m.Unneeded
                  IsReference = (reference = Some sc.Id) })
        let maxPower = list |> Array.fold (fun m sc -> max m sc.Summary.Power) current.Power
        let xMax = if maxPower > 0.0 then maxPower * 1.1 else 1.0
        let dot id label (m : ScenarioSummary) hollow =
            { DotId = id; Label = label; X = m.Power / xMax; Y = min 1.0 (max 0.0 m.Fulfilment); Hollow = hollow }
        { Rows = rows
          Dots = Array.append (list |> Array.map (fun sc -> dot sc.Id sc.Name sc.Summary false)) [| dot "" "current" current true |]
          XLabel = sprintf "Power (%s)" (Emission.unitLabel unit)
          XMax = Fmt.power unit xMax }
