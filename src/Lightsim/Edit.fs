namespace Lightsim

type History = { Undo : SceneState list; Redo : SceneState list }

module History =

    let empty : History = { Undo = []; Redo = [] }

    let push (previous : SceneState) (h : History) : History =
        { Undo = List.truncate UNDO_DEPTH (previous :: h.Undo); Redo = [] }

    // Undo and redo keep the current view settings.
    let undo (current : SceneState) (h : History) : (SceneState * History) option =
        match h.Undo with
        | p :: rest -> Some ({ p with View = current.View }, { Undo = rest; Redo = current :: h.Redo })
        | [] -> None

    let redo (current : SceneState) (h : History) : (SceneState * History) option =
        match h.Redo with
        | n :: rest -> Some ({ n with View = current.View }, { Undo = current :: h.Undo; Redo = rest })
        | [] -> None

// Every state change of the tools. A function returns the new state or the
// text shown to the user.
module Edit =

    let private clamp (lo : float) (hi : float) (x : float) = if x < lo then lo elif x > hi then hi else x

    let private tol = 1e-9

    // ── Lights ──────────────────────────────────────────────────────────

    let tryLight (s : SceneState) (id : string) = s.Lights |> Array.tryFind (fun l -> l.Id = id)

    let private updateLight (s : SceneState) (id : string) (f : Light -> Light) : Result<SceneState, string> =
        match s.Lights |> Array.tryFindIndex (fun l -> l.Id = id) with
        | None -> Error "No such light."
        | Some i ->
            let l' = f s.Lights.[i]
            if l' = s.Lights.[i] then Ok s
            else Ok { s with Lights = s.Lights |> Array.mapi (fun k l -> if k = i then l' else l) }

    // Free = unblocked and not used; the point used by `moving` counts as free.
    let mountFree (s : SceneState) (moving : string option) (m : int) =
        m >= 0 && m < Layout.mountCount s.Mount
        && not (Layout.mountBlocked s m)
        && not (s.Lights |> Array.exists (fun l -> l.Mount = m && Some l.Id <> moving))

    // Nearest free mounting point within LIGHT_SNAP_RADIUS of a ceiling hit.
    let snapLight (s : SceneState) (moving : string option) (x : float) (y : float) : int option =
        let mutable best = -1
        let mutable bestD = LIGHT_SNAP_RADIUS * LIGHT_SNAP_RADIUS
        for m in 0 .. Layout.mountCount s.Mount - 1 do
            let struct (mx, my) = Layout.mountPos s.Mount m
            let d = (mx - x) * (mx - x) + (my - y) * (my - y)
            if d <= bestD && mountFree s moving m then
                if d < bestD || best < 0 then
                    best <- m
                    bestD <- d
        if best >= 0 then Some best else None

    let addLight (typeKey : string) (mount : int) (s : SceneState) : Result<SceneState, string> =
        if (Catalog.tryLightType typeKey).IsNone then Error "Unknown light type."
        elif not (mountFree s None mount) then Error "This mounting point is not available."
        else
            let l = { Id = sprintf "L%d" s.Counters.Light; Type = typeKey; Mount = mount; Yaw = 0; D = 1.0; Locked = false }
            Ok { s with Lights = Array.append s.Lights [| l |]
                        Counters = { s.Counters with Light = s.Counters.Light + 1 } }

    let moveLight (id : string) (mount : int) (s : SceneState) : Result<SceneState, string> =
        if not (mountFree s (Some id) mount) then Error "This mounting point is not available."
        else updateLight s id (fun l -> { l with Mount = mount })

    let deleteLight (id : string) (s : SceneState) : Result<SceneState, string> =
        if (tryLight s id).IsNone then Error "No such light."
        else Ok { s with Lights = s.Lights |> Array.filter (fun l -> l.Id <> id) }

    let setLightType (id : string) (typeKey : string) (s : SceneState) : Result<SceneState, string> =
        if (Catalog.tryLightType typeKey).IsNone then Error "Unknown light type."
        else updateLight s id (fun l -> { l with Type = typeKey })

    let toggleYaw (id : string) (s : SceneState) =
        updateLight s id (fun l -> { l with Yaw = (if l.Yaw = 0 then 90 else 0) })

    let setDimming (id : string) (d : float) (s : SceneState) =
        updateLight s id (fun l -> { l with D = clamp 0.0 1.0 d })

    let toggleLock (id : string) (s : SceneState) =
        updateLight s id (fun l -> { l with Locked = not l.Locked })

    let allTo100 (s : SceneState) : Result<SceneState, string> =
        if s.Lights |> Array.forall (fun l -> l.Locked || l.D = 1.0) then Ok s
        else Ok { s with Lights = s.Lights |> Array.map (fun l -> if l.Locked then l else { l with D = 1.0 }) }

    // New dimming levels by light id (optimizer result); locked lights keep theirs.
    let setDimmings (levels : Map<string, float>) (s : SceneState) : Result<SceneState, string> =
        Ok { s with
                Lights =
                    s.Lights |> Array.map (fun l ->
                        match Map.tryFind l.Id levels with
                        | Some d when not l.Locked -> { l with D = clamp 0.0 1.0 d }
                        | _ -> l) }

    // ── Boxes ───────────────────────────────────────────────────────────

    let tryBox (s : SceneState) (id : string) = s.Boxes |> Array.tryFind (fun b -> b.Id = id)

    let private insideRoom (s : SceneState) (x0 : float) (y0 : float) (size : V3) =
        x0 >= -tol && y0 >= -tol
        && x0 + size.X <= s.Room.Size.X + tol && y0 + size.Y <= s.Room.Size.Y + tol
        && size.Z <= s.Room.Size.Z + tol

    // Touching is allowed.
    let private overlaps (b : Box) (x0 : float) (y0 : float) (size : V3) =
        x0 < b.X0 + b.Size.X - tol && b.X0 < x0 + size.X - tol
        && y0 < b.Y0 + b.Size.Y - tol && b.Y0 < y0 + size.Y - tol

    // Inside the room and clear of every box except `ignoreId`.
    let boxFits (s : SceneState) (ignoreId : string option) (x0 : float) (y0 : float) (size : V3) =
        insideRoom s x0 y0 size
        && not (s.Boxes |> Array.exists (fun b -> Some b.Id <> ignoreId && overlaps b x0 y0 size))

    // Candidate minimum corner: rounded to SNAP_FURN, then clamped into the room.
    let snapBox (s : SceneState) (size : V3) (x : float) (y : float) : struct (float * float) =
        let snap (v : float) = System.Math.Round(v / SNAP_FURN, System.MidpointRounding.AwayFromZero) * SNAP_FURN
        struct (clamp 0.0 (max 0.0 (s.Room.Size.X - size.X)) (snap x),
                clamp 0.0 (max 0.0 (s.Room.Size.Y - size.Y)) (snap y))

    let private coversUsedMount (s : SceneState) (x0 : float) (y0 : float) (size : V3) =
        s.Lights |> Array.exists (fun l ->
            let struct (mx, my) = Layout.mountPos s.Mount l.Mount
            mx >= x0 && mx <= x0 + size.X && my >= y0 && my <= y0 + size.Y)

    let addBox (kindKey : string) (x0 : float) (y0 : float) (s : SceneState) : Result<SceneState, string> =
        match Catalog.tryBoxKind kindKey with
        | None -> Error "Unknown box kind."
        | Some kind ->
            let size = Catalog.kindSize s.Room.Size.Z kind
            if s.Boxes.Length >= MAX_OCCLUDERS then Error (sprintf "The scene already holds %d boxes." MAX_OCCLUDERS)
            elif not (insideRoom s x0 y0 size) then Error "The box does not fit into the room."
            elif not (boxFits s None x0 y0 size) then Error "The box overlaps another box."
            elif not kind.Movable && coversUsedMount s x0 y0 size then Error "A light is mounted above this position."
            else
                let b = { Id = sprintf "%s-%d" kind.Key s.Counters.Box; Kind = kind.Key; X0 = x0; Y0 = y0
                          Size = size; Movable = kind.Movable; FaceZones = Array.create 5 -1 }
                Ok { s with Boxes = Array.append s.Boxes [| b |]
                            Counters = { s.Counters with Box = s.Counters.Box + 1 } }

    let private updateBox (s : SceneState) (id : string) (f : Box -> Result<Box, string>) : Result<SceneState, string> =
        match s.Boxes |> Array.tryFindIndex (fun b -> b.Id = id) with
        | None -> Error "No such box."
        | Some i ->
            match f s.Boxes.[i] with
            | Error e -> Error e
            | Ok b' ->
                if b' = s.Boxes.[i] then Ok s
                else Ok { s with Boxes = s.Boxes |> Array.mapi (fun k b -> if k = i then b' else b) }

    let moveBox (id : string) (x0 : float) (y0 : float) (s : SceneState) : Result<SceneState, string> =
        updateBox s id (fun b ->
            if not b.Movable then Error "This box is fixed."
            elif not (boxFits s (Some id) x0 y0 b.Size) then Error "The box does not fit there."
            else Ok { b with X0 = x0; Y0 = y0 })

    // 90° about the box centre, then the minimum corner snaps to SNAP_FURN.
    let rotatedBox (b : Box) : struct (float * float * V3) =
        let cx = b.X0 + b.Size.X * 0.5
        let cy = b.Y0 + b.Size.Y * 0.5
        let size = V3.mk b.Size.Y b.Size.X b.Size.Z
        let snap (v : float) = System.Math.Round(v / SNAP_FURN, System.MidpointRounding.AwayFromZero) * SNAP_FURN
        struct (snap (cx - size.X * 0.5), snap (cy - size.Y * 0.5), size)

    let rotateBox (id : string) (s : SceneState) : Result<SceneState, string> =
        updateBox s id (fun b ->
            if not b.Movable then Error "This box is fixed."
            else
                let struct (x0, y0, size) = rotatedBox b
                if not (boxFits s (Some id) x0 y0 size) then Error "The rotated box does not fit here."
                else Ok { b with X0 = x0; Y0 = y0; Size = size })

    let deleteBox (id : string) (s : SceneState) : Result<SceneState, string> =
        match tryBox s id with
        | None -> Error "No such box."
        | Some b when not b.Movable -> Error "This box is fixed."
        | Some _ -> Ok { s with Boxes = s.Boxes |> Array.filter (fun b -> b.Id <> id) }

    // ── Zones and paint ─────────────────────────────────────────────────

    let zoneIndex (s : SceneState) (id : string) =
        match s.Zones |> Array.tryFindIndex (fun z -> z.Id = id) with
        | Some i -> i
        | None -> -1

    let addZone (name : string) (target : float) (s : SceneState) : Result<SceneState, string> =
        if not (target > 0.0) then Error "The target must be greater than 0 lx."
        elif System.String.IsNullOrWhiteSpace name then Error "The zone needs a name."
        else
            let color = Catalog.zoneColors.[((s.Counters.Zone - 1) % Catalog.zoneColors.Length + Catalog.zoneColors.Length) % Catalog.zoneColors.Length]
            let z = { Id = sprintf "Z%d" s.Counters.Zone; Name = name.Trim(); Target = target; Color = color }
            Ok { s with Zones = Array.append s.Zones [| z |]
                        Counters = { s.Counters with Zone = s.Counters.Zone + 1 } }

    let editZone (id : string) (name : string) (target : float) (s : SceneState) : Result<SceneState, string> =
        let i = zoneIndex s id
        if i < 0 then Error "No such zone."
        elif not (target > 0.0) then Error "The target must be greater than 0 lx."
        elif System.String.IsNullOrWhiteSpace name then Error "The zone needs a name."
        else
            let z' = { s.Zones.[i] with Name = name.Trim(); Target = target }
            if z' = s.Zones.[i] then Ok s
            else Ok { s with Zones = s.Zones |> Array.mapi (fun k z -> if k = i then z' else z) }

    // Clears the assignments of the zone; later zones move up by one index.
    let deleteZone (id : string) (s : SceneState) : Result<SceneState, string> =
        let i = zoneIndex s id
        if i < 0 then Error "No such zone."
        else
            let remap (z : int) = if z = i then -1 elif z > i then z - 1 else z
            Ok { s with
                    Zones = s.Zones |> Array.filter (fun z -> z.Id <> id)
                    RoomPaint = s.RoomPaint |> Array.map (fun a -> if Array.exists (fun z -> z >= i) a then Array.map remap a else a)
                    Boxes = s.Boxes |> Array.map (fun b ->
                        if Array.exists (fun z -> z >= i) b.FaceZones then { b with FaceZones = Array.map remap b.FaceZones } else b) }

    let private validZone (s : SceneState) (zone : int) = zone >= -1 && zone < s.Zones.Length

    let private withPaint (s : SceneState) (slot : int) (paint : int[]) =
        { s with RoomPaint = s.RoomPaint |> Array.mapi (fun k a -> if k = slot then paint else a) }

    // Every texel of room face `slot` whose centre lies within `radius` of
    // `hit` gets `zone` (-1 erases). Returns the same state when nothing changes.
    let paintDisc (slot : int) (hit : V3) (radius : float) (zone : int) (s : SceneState) : Result<SceneState, string> =
        if slot < 0 || slot > 5 then Error "Not a room face."
        elif not (validZone s zone) then Error "No such zone."
        else
            let f = Layout.roomFace s slot
            let old = s.RoomPaint.[slot]
            let mutable paint : int[] = null
            let r2 = radius * radius
            for iv in 0 .. f.Nv - 1 do
                for iu in 0 .. f.Nu - 1 do
                    let c = Layout.texelCenter f iu iv
                    let dx, dy, dz = c.X - hit.X, c.Y - hit.Y, c.Z - hit.Z
                    if dx * dx + dy * dy + dz * dz <= r2 then
                        let j = iv * f.Nu + iu
                        if old.[j] <> zone then
                            if isNull paint then paint <- Array.copy old
                            paint.[j] <- zone
            if isNull paint then Ok s else Ok (withPaint s slot paint)

    let fillFace (slot : int) (zone : int) (s : SceneState) : Result<SceneState, string> =
        if slot < 0 || slot > 5 then Error "Not a room face."
        elif not (validZone s zone) then Error "No such zone."
        elif s.RoomPaint.[slot] |> Array.forall (fun z -> z = zone) then Ok s
        else Ok (withPaint s slot (Array.create s.RoomPaint.[slot].Length zone))

    let setBoxFaceZone (boxId : string) (slot : int) (zone : int) (s : SceneState) : Result<SceneState, string> =
        if slot < 0 || slot > 4 then Error "Not a box face."
        elif not (validZone s zone) then Error "No such zone."
        else
            updateBox s boxId (fun b ->
                if b.FaceZones.[slot] = zone then Ok b
                else Ok { b with FaceZones = b.FaceZones |> Array.mapi (fun k z -> if k = slot then zone else z) })

    // ── Room and view ───────────────────────────────────────────────────

    let setReflectance (r : Reflectance) (s : SceneState) : Result<SceneState, string> =
        let r' = { Ceiling = clamp 0.05 0.90 r.Ceiling; Walls = clamp 0.05 0.90 r.Walls; Floor = clamp 0.05 0.90 r.Floor }
        if r' = s.Room.Reflectance then Ok s else Ok { s with Room = { s.Room with Reflectance = r' } }

    let private view (f : ViewSettings -> ViewSettings) (s : SceneState) : Result<SceneState, string> =
        let v = f s.View
        if v = s.View then Ok s else Ok { s with View = v }

    let setMode (mode : int) = view (fun v -> { v with Mode = max 0 (min 10 mode) })
    let setUnit (unit : PowerUnit) = view (fun v -> { v with Unit = unit })
    let setExposure (e : float) = view (fun v -> { v with Exposure = clamp -3.0 3.0 e })
    let setReferenceLevel (lx : float) = view (fun v -> { v with ReferenceLevel = clamp 1.0 100000.0 lx })
    let setShowZones (on : bool) = view (fun v -> { v with ShowZones = on })
    let setShowMounts (on : bool) = view (fun v -> { v with ShowMounts = on })
    let setBrushRadius (r : float) = view (fun v -> { v with BrushRadius = clamp 0.1 2.0 r })
    let setProbeRadius (r : float) = view (fun v -> { v with ProbeRadius = clamp 0.25 3.0 r })
    let setCamera (c : Camera) = view (fun v -> { v with Camera = c })

    // None restores the default legend of the mode.
    let setLegend (mode : int) (legend : Legend option) =
        view (fun v ->
            match legend with
            | Some l -> { v with Legends = Map.add mode l v.Legends }
            | None -> { v with Legends = Map.remove mode v.Legends })
