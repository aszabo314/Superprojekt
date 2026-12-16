namespace Lightsim

// What the probe tool selects. `Faces` exists for the planted cases that
// span several box faces.
type Region =
    | Disc of face : string * center : V3 * radius : float
    | ZoneRegion of zoneId : string
    | Deficit
    | Faces of keys : string[]

// Area-weighted means over the texels of a region.
type RegionStats =
    { Texels : int[]
      FaceKeys : string[]
      Area : float
      Centroid : V3
      Tgt : float
      RefCount : int        // texels without a zone, which use the reference level
      E : float; Edir : float; Eind : float
      Gdim : float; Gocc : float; Gboth : float
      Deficit : float
      Fulfilment : float
      Cause : int }         // 0 no deficit, 1 DIM, 2 OCC, 3 DIM_OCC, 4 COVERAGE

// Occluder attribution of one box on a region, in lx.
type OccluderShare = { Id : string; Shap : float; Sole : float; Joint : float }

module Region =

    let resolve (s : SceneState) (l : Layout) (f : Fields) (r : Region) : int[] =
        let ofFace (fi : int) (keep : int -> int -> bool) =
            let face = l.Faces.[fi]
            [| for iv in 0 .. face.Nv - 1 do
                for iu in 0 .. face.Nu - 1 do
                    let i = face.Offset + iv * face.Nu + iu
                    if l.Valid.[i] && keep iu iv then yield i |]
        match r with
        | Disc (key, c, radius) ->
            match Layout.faceIndex l key with
            | Some fi ->
                let face = l.Faces.[fi]
                ofFace fi (fun iu iv -> V3.dist (Layout.texelCenter face iu iv) c <= radius)
            | None -> [||]
        | ZoneRegion id ->
            match s.Zones |> Array.tryFindIndex (fun z -> z.Id = id) with
            | Some zi -> f.Targets |> Array.filter (fun i -> f.Zone.[i] = zi)
            | None -> [||]
        | Deficit -> f.Targets |> Array.filter (fun i -> f.Cause.[i] > 0)
        | Faces keys ->
            keys |> Array.collect (fun key ->
                match Layout.faceIndex l key with
                | Some fi -> ofFace fi (fun _ _ -> true)
                | None -> [||])

    // The same texels in another layout: faces are matched by key and grid
    // size, texels of faces without a match are dropped.
    let remap (lOld : Layout) (texels : int[]) (lNew : Layout) : int[] =
        let cache = System.Collections.Generic.Dictionary<int, int>()
        texels |> Array.choose (fun i ->
            let fi = lOld.FaceOf.[i]
            let target =
                match cache.TryGetValue fi with
                | true, t -> t
                | _ ->
                    let f = lOld.Faces.[fi]
                    let t =
                        match Layout.faceIndex lNew f.Key with
                        | Some k when lNew.Faces.[k].Nu = f.Nu && lNew.Faces.[k].Nv = f.Nv -> lNew.Faces.[k].Offset
                        | _ -> -1
                    cache.[fi] <- t
                    t
            if target < 0 then None
            else
                let j = target + (i - lOld.Faces.[fi].Offset)
                if lNew.Valid.[j] then Some j else None)

    let meanOf (l : Layout) (texels : int[]) (x : float[]) : float =
        let mutable a = 0.0
        let mutable acc = 0.0
        for i in texels do
            a <- a + l.Area.[i]
            acc <- acc + l.Area.[i] * x.[i]
        if a > 0.0 then acc / a else 0.0

    let stats (s : SceneState) (l : Layout) (f : Fields) (texels : int[]) : RegionStats =
        let mutable area = 0.0
        let mutable cx, cy, cz = 0.0, 0.0, 0.0
        let mutable tgt, e, edir, eind, gdim, gocc, gboth = 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0
        let mutable refCount = 0
        let faces = System.Collections.Generic.List<int>()
        for i in texels do
            let a = l.Area.[i]
            area <- area + a
            cx <- cx + a * l.Px.[i]; cy <- cy + a * l.Py.[i]; cz <- cz + a * l.Pz.[i]
            let t =
                if f.Zone.[i] >= 0 then f.Tgt.[i]
                else
                    refCount <- refCount + 1
                    s.View.ReferenceLevel
            tgt <- tgt + a * t
            e <- e + a * f.E.[i]; edir <- edir + a * f.Edir.[i]; eind <- eind + a * f.Eind.[i]
            gdim <- gdim + a * f.Gdim.[i]; gocc <- gocc + a * f.Gocc.[i]; gboth <- gboth + a * f.Gboth.[i]
            if not (faces.Contains l.FaceOf.[i]) then faces.Add l.FaceOf.[i]
        let inv = if area > 0.0 then 1.0 / area else 0.0
        let tgt, e = tgt * inv, e * inv
        let gdim, gocc, gboth = gdim * inv, gocc * inv, gboth * inv
        { Texels = texels
          FaceKeys = faces |> Seq.map (fun fi -> l.Faces.[fi].Key) |> Seq.toArray
          Area = area
          Centroid = V3.mk (cx * inv) (cy * inv) (cz * inv)
          Tgt = tgt; RefCount = refCount
          E = e; Edir = edir * inv; Eind = eind * inv
          Gdim = gdim; Gocc = gocc; Gboth = gboth
          Deficit = max 0.0 (tgt - e)
          Fulfilment = (if tgt > 0.0 then e / tgt else 1.0)
          Cause = (if texels.Length = 0 then 0 else Fields.causeOf e tgt gdim gocc gboth) }

    // Per light at d = 1: area-weighted means of Adir, Aind and Blk over the texels.
    let lightMeans (l : Layout) (cols : Columns[]) (texels : int[]) : float[] * float[] * float[] =
        let area = texels |> Array.sumBy (fun i -> l.Area.[i])
        let inv = if area > 0.0 then 1.0 / area else 0.0
        let mean (col : float32[]) =
            let mutable acc = 0.0
            for i in texels do acc <- acc + l.Area.[i] * float col.[i]
            acc * inv
        cols |> Array.map (fun c -> mean c.Adir), cols |> Array.map (fun c -> mean c.Aind), cols |> Array.map (fun c -> mean c.Blk)

    let private desks (cluster : int) = [| for ab in [ "00"; "01"; "10"; "11" ] -> sprintf "D-K%d-%s:top" cluster ab |]

    let namedRegions = [| "P1"; "P2"; "P3"; "P4"; "P5"; "H1"; "BASE" |]

    // Probe regions of the planted cases.
    let named (name : string) : Region option =
        match name.ToUpperInvariant() with
        | "P1" -> Some (Faces [| "D-K5-00:top" |])
        | "P2" -> Some (Faces [| "D-K6-11:top" |])
        | "P3" -> Some (Faces [| "D-K1-00:top" |])
        | "P4" -> Some (Faces [| "D-K2-10:top" |])
        | "P5" -> Some (Faces (desks 4))
        | "BASE" -> Some (Faces (desks 3))
        | "H1" -> Some (Disc ("room:floor", V3.mk 7.0 8.0 0.0, 1.0))
        | _ -> None

    let presetOf (name : string) =
        if name.ToUpperInvariant() = "H1" then "hall" else "office"
