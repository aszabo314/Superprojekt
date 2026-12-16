namespace Lightsim

[<Struct>]
type Ray = { O : V3; D : V3 }

type PickKind =
    | PickNone
    | PickLight
    | PickMount
    | PickBoxFace
    | PickRoomFace

type PickResult =
    { Kind : PickKind
      ObjId : string       // light id, box id or "room"
      FaceKey : string
      Face : int           // face index, -1 without a face
      Texel : int          // global texel index, -1 without a face
      Mount : int          // mounting point index, -1 unless Kind = PickMount
      Point : V3 }

module Pick =

    let private rad (deg : float) = deg * System.Math.PI / 180.0

    let private normalize (v : V3) =
        let len = V3.length v
        if len > 0.0 then v * (1.0 / len) else v

    let private cross (a : V3) (b : V3) =
        V3.mk (a.Y * b.Z - a.Z * b.Y) (a.Z * b.X - a.X * b.Z) (a.X * b.Y - a.Y * b.X)

    let cameraPosition (c : Camera) : V3 =
        let az, el = rad c.Az, rad c.El
        c.F + V3.mk (cos el * cos az) (cos el * sin az) (sin el) * c.Dist

    // ndc: x right, y up, both in [-1, 1]; fov is vertical, in degrees.
    let ray (c : Camera) (fovYDeg : float) (aspect : float) (ndcX : float) (ndcY : float) : Ray =
        let pos = cameraPosition c
        let forward = normalize (c.F - pos)
        let right = normalize (cross forward (V3.mk 0.0 0.0 1.0))
        let up = cross right forward
        let h = tan (rad fovYDeg * 0.5)
        { O = pos; D = normalize (forward + right * (ndcX * h * aspect) + up * (ndcY * h)) }

    let planeZ (r : Ray) (z : float) : V3 option =
        if abs r.D.Z < 1e-12 then None
        else
            let t = (z - r.O.Z) / r.D.Z
            if t > 0.0 then Some (r.O + r.D * t) else None

    let none : PickResult =
        { Kind = PickNone; ObjId = ""; FaceKey = ""; Face = -1; Texel = -1; Mount = -1; Point = V3.zero }

    // Markers smaller than this are still easy to hit.
    let private minPickHalf = 0.15

    let private pickLight (s : SceneState) (r : Ray) : PickResult option =
        let mutable best = None
        let mutable bestT = infinity
        for x in s.Lights do
            let p = Layout.lightPos s x
            if abs r.D.Z > 1e-12 then
                let t = (p.Z - r.O.Z) / r.D.Z
                if t > 0.0 && t < bestT then
                    let hit = r.O + r.D * t
                    let struct (hx, hy) = Layout.markerHalf x
                    if abs (hit.X - p.X) <= max hx minPickHalf && abs (hit.Y - p.Y) <= max hy minPickHalf then
                        bestT <- t
                        best <- Some { none with Kind = PickLight; ObjId = x.Id; Point = hit }
        best

    // Nearest free, unblocked mounting point around the ceiling hit of the ray.
    let snapMount (s : SceneState) (moving : string option) (r : Ray) : int option =
        match planeZ r s.Room.Size.Z with
        | Some hit -> Edit.snapLight s moving hit.X hit.Y
        | None -> None

    // Snapped and clamped minimum corner of a box dragged over the floor.
    let boxCandidate (s : SceneState) (size : V3) (offsetX : float) (offsetY : float) (r : Ray) : (struct (float * float)) option =
        match planeZ r 0.0 with
        | Some hit -> Some (Edit.snapBox s size (hit.X - offsetX) (hit.Y - offsetY))
        | None -> None

    let private pickFace (l : Layout) (r : Ray) : PickResult option =
        let mutable bestT = infinity
        let mutable best = -1
        for fi in 0 .. l.Faces.Length - 1 do
            let f = l.Faces.[fi]
            let dn = V3.dot r.D f.N
            // Single-sided: only faces whose normal points towards the ray origin.
            if dn < -1e-12 then
                let t = V3.dot (f.O - r.O) f.N / dn
                if t > 0.0 && t < bestT then
                    let d = r.O + r.D * t - f.O
                    let u = V3.dot d f.U
                    let v = V3.dot d f.V
                    if u >= 0.0 && u <= f.Wu && v >= 0.0 && v <= f.Wv then
                        bestT <- t
                        best <- fi
        if best < 0 then None
        else
            let f = l.Faces.[best]
            let p = r.O + r.D * bestT
            let struct (iu, iv) = Layout.texelAt f p
            Some { Kind = (if f.Box < 0 then PickRoomFace else PickBoxFace)
                   ObjId = f.ObjId; FaceKey = f.Key; Face = best
                   Texel = f.Offset + iv * f.Nu + iu; Mount = -1; Point = p }

    // Order: light markers, mounting points (if asked for), nearest face.
    let pick (s : SceneState) (l : Layout) (wantMounts : bool) (moving : string option) (r : Ray) : PickResult =
        match pickLight s r with
        | Some hit -> hit
        | None ->
            let mount = if wantMounts then snapMount s moving r else None
            match mount with
            | Some m ->
                let struct (x, y) = Layout.mountPos s.Mount m
                { none with Kind = PickMount; Mount = m; Point = V3.mk x y s.Room.Size.Z }
            | None -> pickFace l r |> Option.defaultValue none
