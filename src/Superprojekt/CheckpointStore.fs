namespace Superprojekt

open System
open Aardvark.Base

// Browser-localStorage checkpoints of the DATA state of one registration
// scenario — dataset name, registration graph, pins, camera path.
// Deliberately excludes every transient (camera, hover, selection, caches); derived pin figures
// (contact rings, reveals) are server-recomputed on demand and restore as
// not-fetched. Writing is plain sprintf, reading System.Text.Json — both ends
// invariant-culture round-trip.
module CheckpointStore =

    let private inv = System.Globalization.CultureInfo.InvariantCulture
    let private gf (v : float) = v.ToString("R", inv)
    let private esc (s : string) = s.Replace("\\", "\\\\").Replace("\"", "\\\"")

    let private v3 (v : V3d) = sprintf "[%s,%s,%s]" (gf v.X) (gf v.Y) (gf v.Z)

    let serialize (dataset : string) (g : RegGraph) (pins : ScanPin list) (path : CamKey list) =
        let root =
            match g.Root with
            | Some r -> sprintf "\"%s\"" (esc r)
            | None -> "null"
        let edges =
            g.Edges |> Map.toList |> List.map (fun (_, e) ->
                let m = e.Transform.Forward
                let cells =
                    [ m.M00; m.M01; m.M02; m.M03
                      m.M10; m.M11; m.M12; m.M13
                      m.M20; m.M21; m.M22; m.M23
                      m.M30; m.M31; m.M32; m.M33 ]
                    |> List.map gf |> String.concat ","
                sprintf "{\"c\":\"%s\",\"p\":\"%s\",\"q\":%s,\"m\":[%s]}"
                    (esc e.Child) (esc e.Parent) (gf e.Quality) cells)
            |> String.concat ","
        let pinsJ =
            pins |> List.map (fun p ->
                sprintf "{\"id\":\"%s\",\"sn\":\"%s\",\"pa\":\"%s\",\"pb\":\"%s\",\"anchor\":\"%s\",\"centre\":%s,\"r\":%s,\"ptA\":%s,\"ptB\":%s,\"t\":\"%s\"}"
                    (let (ScanPinId.ScanPinId gd) = p.Id in gd.ToString())
                    (esc p.ShortName) (esc (fst p.Pair)) (esc (snd p.Pair)) (esc p.AnchorMesh)
                    (v3 p.CentreLocal) (gf p.InnerRadius) (v3 p.PointA) (v3 p.PointB)
                    (p.CreatedAt.ToString("o", inv)))
            |> String.concat ","
        let pathJ =
            path |> List.map (fun k ->
                sprintf "{\"c\":%s,\"phi\":%s,\"theta\":%s,\"r\":%s,\"s\":%s,\"turns\":%d,\"hold\":%s,\"fade\":%s,\"hidden\":[%s]}"
                    (v3 k.Center) (gf k.Phi) (gf k.Theta) (gf k.Radius) (gf k.Seconds) k.Turns
                    (if k.Hold then "true" else "false") (gf k.Fade)
                    (k.Hidden |> Seq.map (fun m -> sprintf "\"%s\"" (esc m)) |> String.concat ","))
            |> String.concat ","
        sprintf "{\"dataset\":\"%s\",\"root\":%s,\"edges\":[%s],\"pins\":[%s],\"path\":[%s]}"
            (esc dataset) root edges pinsJ pathJ

    let tryDeserialize (json : string) : (string * RegGraph * ScanPin list * CamKey list option) option =
        try
            use doc = System.Text.Json.JsonDocument.Parse json
            let r = doc.RootElement
            let str (e : System.Text.Json.JsonElement) (n : string) = e.GetProperty(n).GetString()
            let v3of (e : System.Text.Json.JsonElement) =
                V3d(e.[0].GetDouble(), e.[1].GetDouble(), e.[2].GetDouble())
            let dataset = str r "dataset"
            let root =
                let e = r.GetProperty "root"
                if e.ValueKind = System.Text.Json.JsonValueKind.Null then None else Some (e.GetString())
            let edges =
                r.GetProperty("edges").EnumerateArray()
                |> Seq.map (fun e ->
                    let m = e.GetProperty "m"
                    let c = Array.init 16 (fun i -> m.[i].GetDouble())
                    let fwd =
                        M44d(c.[0], c.[1], c.[2], c.[3], c.[4], c.[5], c.[6], c.[7],
                             c.[8], c.[9], c.[10], c.[11], c.[12], c.[13], c.[14], c.[15])
                    let child = str e "c"
                    child,
                    { Child = child; Parent = str e "p"
                      Transform = Trafo3d(fwd, fwd.Inverse)
                      Quality = e.GetProperty("q").GetDouble() })
                |> Map.ofSeq
            let pins =
                r.GetProperty("pins").EnumerateArray()
                |> Seq.map (fun e ->
                    { Id = ScanPinId.ScanPinId (Guid.Parse (str e "id"))
                      ShortName = str e "sn"
                      Pair = (str e "pa", str e "pb")
                      AnchorMesh = str e "anchor"
                      CentreLocal = v3of (e.GetProperty "centre")
                      InnerRadius = e.GetProperty("r").GetDouble()
                      PointA = v3of (e.GetProperty "ptA")
                      PointB = v3of (e.GetProperty "ptB")
                      CreatedAt = DateTime.Parse(str e "t", inv, Globalization.DateTimeStyles.RoundtripKind)
                      ContactRings = RingsNone
                      RevealA = RevealNone
                      RevealB = RevealNone })
                |> Seq.toList
            let path =
                match r.TryGetProperty("path") with
                | true, p ->
                    p.EnumerateArray()
                    |> Seq.map (fun e ->
                        { CamKey.Center = v3of (e.GetProperty "c")
                          Phi = e.GetProperty("phi").GetDouble()
                          Theta = e.GetProperty("theta").GetDouble()
                          Radius = e.GetProperty("r").GetDouble()
                          Seconds = e.GetProperty("s").GetDouble()
                          Turns = e.GetProperty("turns").GetInt32()
                          Hold = e.GetProperty("hold").GetBoolean()
                          Fade = (match e.TryGetProperty("fade") with
                                  | true, f -> f.GetDouble()
                                  | _ -> 1.0)
                          Hidden = e.GetProperty("hidden").EnumerateArray() |> Seq.map (fun m -> m.GetString()) |> Set.ofSeq })
                    |> Seq.toList |> Some
                | _ -> None
            Some (dataset, { Root = root; Edges = edges }, pins, path)
        with _ -> None
