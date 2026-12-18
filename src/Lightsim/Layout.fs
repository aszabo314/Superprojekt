namespace Lightsim

type Face =
    { Key : string
      ObjId : string
      Name : string
      Box : int            // -1 = room, else index into the box array
      Slot : int           // room: 0..5, box: 0..4, in the order of roomFaceNames / boxFaceNames
      Surface : int        // 0 floor, 1 walls, 2 ceiling, 3 box top, 4 box side
      O : V3; U : V3; V : V3
      Wu : float; Wv : float
      N : V3
      Nu : int; Nv : int
      Du : float; Dv : float
      Offset : int         // global index of texel (0, 0); texels are row-major, i_v outer
      Pu : int; Pv : int
      PatchOffset : int }

type Layout =
    { Faces : Face[]
      N : int
      Px : float[]; Py : float[]; Pz : float[]   // sample positions p_i
      FaceOf : int[]
      Area : float[]
      Valid : bool[]
      NP : int
      PatchOf : int[]                            // texel → global patch index
      PatchFace : int[]
      PatchArea : float[]                        // 0 = inactive
      PatchX : float[]; PatchY : float[]; PatchZ : float[]
      // Box extents, 3 values per box (occluder index k = position in the box array).
      BoxMin : float[]; BoxMax : float[] }

module Layout =

    let roomFaceNames = [| "floor"; "ceiling"; "wall_x0"; "wall_x1"; "wall_y0"; "wall_y1" |]
    let boxFaceNames  = [| "top"; "side_x0"; "side_x1"; "side_y0"; "side_y1" |]
    let surfaceNames  = [| "Floor"; "Walls"; "Ceiling"; "Box tops"; "Box sides" |]

    let private ex = V3.mk 1.0 0.0 0.0
    let private ey = V3.mk 0.0 1.0 0.0
    let private ez = V3.mk 0.0 0.0 1.0
    let private neg (v : V3) = v * -1.0

    let gridCount (texel : float) (w : float) =
        max 1 (int (System.Math.Round(w / texel, System.MidpointRounding.AwayFromZero)))

    let private patchCount (w : float) = max 1 (int (ceil (w / PATCH - 1e-9)))

    let private mkFace key objId name box slot surface (o : V3) (u : V3) (v : V3) wu wv (n : V3) texel =
        let nu = gridCount texel wu
        let nv = gridCount texel wv
        { Key = key; ObjId = objId; Name = name; Box = box; Slot = slot; Surface = surface
          O = o; U = u; V = v; Wu = wu; Wv = wv; N = n
          Nu = nu; Nv = nv; Du = wu / float nu; Dv = wv / float nv
          Offset = 0; Pu = patchCount wu; Pv = patchCount wv; PatchOffset = 0 }

    // Room face `slot` with its grid; offsets are not set.
    let roomFace (s : SceneState) (slot : int) : Face =
        let sx, sy, sz = s.Room.Size.X, s.Room.Size.Y, s.Room.Size.Z
        let t = s.Texel.Room
        let name = roomFaceNames.[slot]
        let f surface o u v wu wv n = mkFace ("room:" + name) "room" name -1 slot surface o u v wu wv n t
        match slot with
        | 0 -> f 0 V3.zero            ex ey sx sy ez
        | 1 -> f 2 (V3.mk 0.0 0.0 sz) ex ey sx sy (neg ez)
        | 2 -> f 1 V3.zero            ey ez sy sz ex
        | 3 -> f 1 (V3.mk sx 0.0 0.0) ey ez sy sz (neg ex)
        | 4 -> f 1 V3.zero            ex ez sx sz ey
        | _ -> f 1 (V3.mk 0.0 sy 0.0) ex ez sx sz (neg ey)

    let boxFace (s : SceneState) (k : int) (slot : int) : Face =
        let b = s.Boxes.[k]
        let x0, y0 = b.X0, b.Y0
        let bx, by, bz = b.Size.X, b.Size.Y, b.Size.Z
        let x1, y1 = x0 + bx, y0 + by
        let t = s.Texel.Furniture
        let name = boxFaceNames.[slot]
        let f surface o u v wu wv n = mkFace (b.Id + ":" + name) b.Id name k slot surface o u v wu wv n t
        match slot with
        | 0 -> f 3 (V3.mk x0 y0 bz)  ex ey bx by ez
        | 1 -> f 4 (V3.mk x0 y0 0.0) ey ez by bz (neg ex)
        | 2 -> f 4 (V3.mk x1 y0 0.0) ey ez by bz ex
        | 3 -> f 4 (V3.mk x0 y0 0.0) ex ez bx bz (neg ey)
        | _ -> f 4 (V3.mk x0 y1 0.0) ex ez bx bz ey

    let roomPaintSize (s : SceneState) (slot : int) =
        let f = roomFace s slot
        f.Nu, f.Nv

    let emptyRoomPaint (s : SceneState) : int[][] =
        Array.init 6 (fun slot -> let nu, nv = roomPaintSize s slot in Array.create (nu * nv) -1)

    let texelCenter (f : Face) (iu : int) (iv : int) : V3 =
        f.O + f.U * ((float iu + 0.5) * f.Du) + f.V * ((float iv + 0.5) * f.Dv)

    let defaultCamera (room : V3) : Camera =
        { F = V3.mk (room.X * 0.5) (room.Y * 0.5) 1.0; Az = -60.0; El = 40.0
          Dist = 1.1 * sqrt (room.X * room.X + room.Y * room.Y) }

    let mountCount (g : MountGrid) = g.Nx * g.Ny

    let mountPos (g : MountGrid) (m : int) : struct (float * float) =
        struct (g.X0 + float (m % g.Nx) * g.Dx, g.Y0 + float (m / g.Nx) * g.Dy)

    let mountDist (g : MountGrid) (m : int) (x : float) (y : float) =
        let struct (mx, my) = mountPos g m
        sqrt ((mx - x) * (mx - x) + (my - y) * (my - y))

    // Inside the footprint of a fixed box.
    let mountBlocked (s : SceneState) (m : int) =
        let struct (x, y) = mountPos s.Mount m
        s.Boxes |> Array.exists (fun b ->
            not b.Movable && x >= b.X0 && x <= b.X0 + b.Size.X && y >= b.Y0 && y <= b.Y0 + b.Size.Y)

    let lightPos (s : SceneState) (l : Light) : V3 =
        let struct (x, y) = mountPos s.Mount l.Mount
        V3.mk x y (s.Room.Size.Z - (Catalog.lightType l.Type).Drop)

    let samplePositions (s : SceneState) (typeKey : string) (mount : int) (yaw : int) : V3[] =
        let t = Catalog.lightType typeKey
        let struct (x, y) = mountPos s.Mount mount
        let z = s.Room.Size.Z - t.Drop
        t.Offsets |> Array.map (fun (ox, oy) ->
            if yaw = 90 then V3.mk (x - oy) (y + ox) z else V3.mk (x + ox) (y + oy) z)

    // Half extents (x, y) of the flat marker of a light.
    let markerHalf (l : Light) : struct (float * float) =
        match l.Type with
        | "PANEL" -> struct (0.3, 0.3)
        | "LINEAR" -> if l.Yaw = 90 then struct (0.05, 0.75) else struct (0.75, 0.05)
        | "PENDANT" -> struct (0.15, 0.15)
        | "HIGHBAY" -> struct (0.2, 0.2)
        | _ -> struct (0.1, 0.1)

    let faceReflectance (s : SceneState) (f : Face) =
        if f.Box < 0 then
            match f.Surface with
            | 0 -> s.Room.Reflectance.Floor
            | 2 -> s.Room.Reflectance.Ceiling
            | _ -> s.Room.Reflectance.Walls
        else (Catalog.boxKind s.Boxes.[f.Box].Kind).Reflectance

    let faceColor (s : SceneState) (f : Face) =
        if f.Box < 0 then
            match f.Surface with
            | 0 -> Catalog.roomColorFloor
            | 2 -> Catalog.roomColorCeiling
            | _ -> Catalog.roomColorWalls
        else (Catalog.boxKind s.Boxes.[f.Box].Kind).Color

    let build (s : SceneState) : Layout =
        let faces = ResizeArray<Face>()
        let mutable offset = 0
        let mutable patchOffset = 0
        let add (f : Face) =
            faces.Add { f with Offset = offset; PatchOffset = patchOffset }
            offset <- offset + f.Nu * f.Nv
            patchOffset <- patchOffset + f.Pu * f.Pv
        for slot in 0 .. 5 do add (roomFace s slot)
        for k in 0 .. s.Boxes.Length - 1 do
            for slot in 0 .. 4 do add (boxFace s k slot)
        let faces = faces.ToArray()
        let n = offset
        let np = patchOffset
        let nb = s.Boxes.Length
        let boxMin = Array.zeroCreate<float> (3 * nb)
        let boxMax = Array.zeroCreate<float> (3 * nb)
        for k in 0 .. nb - 1 do
            let b = s.Boxes.[k]
            boxMin.[3 * k] <- b.X0; boxMin.[3 * k + 1] <- b.Y0; boxMin.[3 * k + 2] <- 0.0
            boxMax.[3 * k] <- b.X0 + b.Size.X; boxMax.[3 * k + 1] <- b.Y0 + b.Size.Y; boxMax.[3 * k + 2] <- b.Size.Z
        let px = Array.zeroCreate<float> n
        let py = Array.zeroCreate<float> n
        let pz = Array.zeroCreate<float> n
        let faceOf = Array.zeroCreate<int> n
        let area = Array.zeroCreate<float> n
        let valid = Array.zeroCreate<bool> n
        let patchOf = Array.zeroCreate<int> n
        let patchFace = Array.zeroCreate<int> np
        let patchArea = Array.zeroCreate<float> np
        let patchX = Array.zeroCreate<float> np
        let patchY = Array.zeroCreate<float> np
        let patchZ = Array.zeroCreate<float> np
        let sx, sy, sz = s.Room.Size.X, s.Room.Size.Y, s.Room.Size.Z
        for fi in 0 .. faces.Length - 1 do
            let f = faces.[fi]
            for p in 0 .. f.Pu * f.Pv - 1 do patchFace.[f.PatchOffset + p] <- fi
            let a = f.Du * f.Dv
            for iv in 0 .. f.Nv - 1 do
                for iu in 0 .. f.Nu - 1 do
                    let i = f.Offset + iv * f.Nu + iu
                    let c = texelCenter f iu iv
                    let x = c.X + EPS * f.N.X
                    let y = c.Y + EPS * f.N.Y
                    let z = c.Z + EPS * f.N.Z
                    px.[i] <- x; py.[i] <- y; pz.[i] <- z
                    faceOf.[i] <- fi
                    area.[i] <- a
                    let mutable ok = x > 0.0 && x < sx && y > 0.0 && y < sy && z > 0.0 && z < sz
                    let mutable k = 0
                    while ok && k < nb do
                        if x > boxMin.[3 * k] && x < boxMax.[3 * k]
                           && y > boxMin.[3 * k + 1] && y < boxMax.[3 * k + 1]
                           && z > boxMin.[3 * k + 2] && z < boxMax.[3 * k + 2] then ok <- false
                        k <- k + 1
                    valid.[i] <- ok
                    let p = f.PatchOffset + (iv * f.Pv / f.Nv) * f.Pu + (iu * f.Pu / f.Nu)
                    patchOf.[i] <- p
                    if ok then
                        patchArea.[p] <- patchArea.[p] + a
                        patchX.[p] <- patchX.[p] + a * x
                        patchY.[p] <- patchY.[p] + a * y
                        patchZ.[p] <- patchZ.[p] + a * z
        for p in 0 .. np - 1 do
            if patchArea.[p] > 0.0 then
                patchX.[p] <- patchX.[p] / patchArea.[p]
                patchY.[p] <- patchY.[p] / patchArea.[p]
                patchZ.[p] <- patchZ.[p] / patchArea.[p]
        { Faces = faces; N = n
          Px = px; Py = py; Pz = pz; FaceOf = faceOf; Area = area; Valid = valid
          NP = np; PatchOf = patchOf; PatchFace = patchFace; PatchArea = patchArea
          PatchX = patchX; PatchY = patchY; PatchZ = patchZ
          BoxMin = boxMin; BoxMax = boxMax }

    let faceIndex (l : Layout) (key : string) = l.Faces |> Array.tryFindIndex (fun f -> f.Key = key)

    // Texel of face `f` under the surface point `p`, clamped to the grid.
    let texelAt (f : Face) (p : V3) : struct (int * int) =
        let d = p - f.O
        let iu = int (floor (V3.dot d f.U / f.Du))
        let iv = int (floor (V3.dot d f.V / f.Dv))
        struct (max 0 (min (f.Nu - 1) iu), max 0 (min (f.Nv - 1) iv))

    // Zone index per texel: -1 for texels without a zone and for invalid texels.
    let zoneOfTexels (s : SceneState) (l : Layout) : int[] =
        let z = Array.create l.N -1
        for f in l.Faces do
            let count = f.Nu * f.Nv
            if f.Box < 0 then
                let paint = s.RoomPaint.[f.Slot]
                if paint.Length = count then
                    for j in 0 .. count - 1 do
                        if l.Valid.[f.Offset + j] then z.[f.Offset + j] <- paint.[j]
            else
                let zi = s.Boxes.[f.Box].FaceZones.[f.Slot]
                if zi >= 0 then
                    for j in 0 .. count - 1 do
                        if l.Valid.[f.Offset + j] then z.[f.Offset + j] <- zi
        z

    // One quad per face: positions (3 per vertex), texel coordinates (2 per vertex,
    // 0 .. Nu and 0 .. Nv), the grid of the face (3 per vertex: Offset, Nu, Nv) and
    // triangle indices. Corners in the order (u0 v0), (u1 v0), (u1 v1), (u0 v1),
    // wound counter-clockwise as seen from the side the normal points to.
    let faceQuads (l : Layout) : float32[] * float32[] * float32[] * int[] =
        let nf = l.Faces.Length
        let pos = Array.zeroCreate<float32> (nf * 12)
        let coord = Array.zeroCreate<float32> (nf * 8)
        let grid = Array.zeroCreate<float32> (nf * 12)
        let idx = Array.zeroCreate<int> (nf * 6)
        for fi in 0 .. nf - 1 do
            let f = l.Faces.[fi]
            let cx = f.U.Y * f.V.Z - f.U.Z * f.V.Y
            let cy = f.U.Z * f.V.X - f.U.X * f.V.Z
            let cz = f.U.X * f.V.Y - f.U.Y * f.V.X
            let ccw = cx * f.N.X + cy * f.N.Y + cz * f.N.Z > 0.0
            for c in 0 .. 3 do
                let du = if c = 1 || c = 2 then 1.0 else 0.0
                let dv = if c >= 2 then 1.0 else 0.0
                let p = f.O + f.U * (du * f.Wu) + f.V * (dv * f.Wv)
                let v = fi * 4 + c
                pos.[3 * v] <- float32 p.X; pos.[3 * v + 1] <- float32 p.Y; pos.[3 * v + 2] <- float32 p.Z
                coord.[2 * v] <- float32 (du * float f.Nu); coord.[2 * v + 1] <- float32 (dv * float f.Nv)
                grid.[3 * v] <- float32 f.Offset; grid.[3 * v + 1] <- float32 f.Nu; grid.[3 * v + 2] <- float32 f.Nv
            let v0 = fi * 4
            let t = fi * 6
            if ccw then
                idx.[t] <- v0; idx.[t + 1] <- v0 + 1; idx.[t + 2] <- v0 + 2
                idx.[t + 3] <- v0; idx.[t + 4] <- v0 + 2; idx.[t + 5] <- v0 + 3
            else
                idx.[t] <- v0; idx.[t + 1] <- v0 + 2; idx.[t + 2] <- v0 + 1
                idx.[t + 3] <- v0; idx.[t + 4] <- v0 + 3; idx.[t + 5] <- v0 + 2
        pos, coord, grid, idx
