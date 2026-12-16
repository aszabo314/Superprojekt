namespace Lightsim

module Presets =

    let private defaultView (room : V3) : ViewSettings =
        { Mode = 0; Unit = Watt; Exposure = 0.0; ReferenceLevel = 500.0
          ShowZones = true; ShowMounts = false; BrushRadius = 0.5; ProbeRadius = 0.75
          Legends = Map.empty; Camera = Layout.defaultCamera room }

    let private defaultReflectance = { Ceiling = 0.7; Walls = 0.5; Floor = 0.2 }

    let private box (roomHeight : float) (id : string) (kindKey : string) (x0 : float) (y0 : float) : Box =
        let k = Catalog.boxKind kindKey
        { Id = id; Kind = kindKey; X0 = x0; Y0 = y0; Size = Catalog.kindSize roomHeight k
          Movable = k.Movable; FaceZones = Array.create 5 -1 }

    let private withTop (zone : int) (b : Box) = { b with FaceZones = [| zone; -1; -1; -1; -1 |] }

    let private light (g : MountGrid) (typeKey : string) (ix : int) (iy : int) (d : float) : Light =
        { Id = sprintf "L-%d-%d" ix iy; Type = typeKey; Mount = iy * g.Nx + ix; Yaw = 0; D = d; Locked = false }

    // Zone index for the floor texels whose centre satisfies `inside`.
    let private paintFloor (s : SceneState) (zone : int) (inside : float -> float -> bool) : SceneState =
        let f = Layout.roomFace s 0
        let paint = Array.copy s.RoomPaint.[0]
        for iv in 0 .. f.Nv - 1 do
            for iu in 0 .. f.Nu - 1 do
                let c = Layout.texelCenter f iu iv
                if inside c.X c.Y then paint.[iv * f.Nu + iu] <- zone
        { s with RoomPaint = s.RoomPaint |> Array.mapi (fun k a -> if k = 0 then paint else a) }

    let private within (lo : float) (hi : float) (v : float) = v >= lo - 1e-9 && v <= hi + 1e-9

    let private scene name (size : V3) texelRoom texelFurn (mount : MountGrid) lights boxes zones : SceneState =
        let s =
            { Version = 1; Name = name
              Room = { Size = size; Reflectance = defaultReflectance }
              Texel = { Room = texelRoom; Furniture = texelFurn }
              Mount = mount
              Lights = lights; Boxes = boxes; Zones = zones
              RoomPaint = [||]
              Counters = { Light = Array.length lights + 1; Box = 1; Zone = Array.length zones + 1 }
              View = defaultView size }
        { s with RoomPaint = Layout.emptyRoomPaint s }

    let office () : SceneState =
        let size = V3.mk 18.0 12.0 3.2
        let mount = { X0 = 1.5; Y0 = 1.5; Dx = 1.5; Dy = 1.5; Nx = 11; Ny = 7 }
        let b = box size.Z
        let clusters = [| 1.4, 1.7; 7.4, 1.7; 13.4, 1.7; 1.4, 8.7; 7.4, 8.7; 13.4, 8.7 |]
        let desks =
            [| for n in 0 .. 5 do
                let (kx, ky) = clusters.[n]
                for a in 0 .. 1 do
                    for bb in 0 .. 1 do
                        yield b (sprintf "D-K%d-%d%d" (n + 1) a bb) "desk" (kx + 1.6 * float a) (ky + 0.8 * float bb) |> withTop 0 |]
        let boxes =
            Array.concat [
                [| b "C1" "column" 5.75 5.75; b "C2" "column" 11.75 5.75 |]
                desks
                [| b "M1" "table" 7.8 5.2 |> withTop 1 |]
                [| b "SA1" "shelf" 7.4 7.8; b "SA2" "shelf" 8.6 7.8; b "SA3" "shelf" 9.8 7.8 |]
                [| b "SB1" "shelf" 7.4 8.2; b "SB2" "shelf" 8.6 8.2; b "SB3" "shelf" 9.8 8.2 |] ]
        let lights =
            Array.append
                [| for iy in [ 0; 2; 4; 6 ] do
                    for ix in [ 0; 2; 4; 6; 8; 10 ] do
                        if not (ix = 10 && iy = 6) then
                            let typeKey = if ix <= 2 && iy >= 4 then "PENDANT" else "PANEL"
                            let d = if ix <= 2 && iy <= 2 then 0.4 else 1.0
                            yield light mount typeKey ix iy d |]
                [| light mount "PANEL" 5 0 1.0; light mount "PANEL" 5 1 1.0 |]
        let zones =
            [| { Id = "Z1"; Name = "Desks"; Target = 500.0; Color = "#2980b9" }
               { Id = "Z2"; Name = "Meeting"; Target = 300.0; Color = "#27ae60" }
               { Id = "Z3"; Name = "Circulation"; Target = 100.0; Color = "#d35400" } |]
        let s = scene "Office" size 0.25 0.125 mount lights boxes zones
        paintFloor s 2 (fun _ y -> within 3.8 7.6 y)

    let hall () : SceneState =
        let size = V3.mk 24.0 16.0 6.0
        let mount = { X0 = 1.0; Y0 = 2.0; Dx = 2.0; Dy = 2.0; Nx = 12; Ny = 7 }
        let b = box size.Z
        let boxes =
            [| b "R1" "rack" 4.4 3.0
               { b "R2" "rack" 8.4 3.0 with FaceZones = [| -1; 1; -1; -1; -1 |] }
               b "R3" "rack" 12.4 3.0
               b "R4" "rack" 16.4 3.0
               b "W1" "workbench" 19.6 1.0 |> withTop 2
               b "M1" "machine" 19.6 2.6 |]
        let lights =
            [| for iy in [ 0; 2; 4; 6 ] do
                for ix in [ 0; 2; 4; 6; 8; 10 ] do
                    yield light mount "HIGHBAY" ix iy 1.0 |]
        let zones =
            [| { Id = "Z1"; Name = "Aisles"; Target = 150.0; Color = "#2980b9" }
               { Id = "Z2"; Name = "Rack front"; Target = 75.0; Color = "#27ae60" }
               { Id = "Z3"; Name = "Workbench"; Target = 300.0; Color = "#d35400" } |]
        let s = scene "Hall" size 0.25 0.25 mount lights boxes zones
        paintFloor s 0 (fun x y ->
            within 3.0 13.0 y && (within 5.6 8.4 x || within 9.6 12.4 x || within 13.6 16.4 x))

    let byName (name : string) : SceneState option =
        match name.ToLowerInvariant() with
        | "office" -> Some (office ())
        | "hall" -> Some (hall ())
        | _ -> None

    // ── Unit scene U of the self-test ───────────────────────────────────

    let private unitMount = { X0 = 1.0; Y0 = 1.0; Dx = 1.0; Dy = 1.0; Nx = 5; Ny = 5 }

    let private testLight (ix : int) (iy : int) = light unitMount "TESTLAMB" ix iy 1.0

    let private testBox (id : string) (x0 : float) (y0 : float) (size : V3) : Box =
        { Id = id; Kind = "cabinet"; X0 = x0; Y0 = y0; Size = size; Movable = true; FaceZones = Array.create 5 -1 }

    let unitWith (lights : Light[]) (boxes : Box[]) : SceneState =
        scene "U" (V3.mk 6.0 6.0 3.0) 0.25 0.25 unitMount lights boxes [||]

    let unitScene () = unitWith [| testLight 2 2 |] [||]

    let unitT4 () = unitWith [| testLight 2 2 |] [| testBox "B0" 2.5 2.5 (V3.mk 1.0 1.0 1.0) |]

    let unitT5 () =
        unitWith [| testLight 0 2 |]
                 [| testBox "B1" 2.0 2.0 (V3.mk 0.4 2.0 2.5); testBox "B2" 2.4 2.0 (V3.mk 0.4 2.0 2.5) |]

    let unitT10 () : SceneState =
        let s = unitWith [| testLight 1 2; testLight 2 2; testLight 3 2 |] [||]
        let s = { s with Zones = [| { Id = "Z1"; Name = "Test"; Target = 60.0; Color = "#2980b9" } |]
                         Counters = { s.Counters with Zone = 2 } }
        paintFloor s 0 (fun x y -> (x - 3.0) * (x - 3.0) + (y - 3.0) * (y - 3.0) <= 1.0)
