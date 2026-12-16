namespace Superprojekt

open Aardvark.Base

module Query =

    open System.Net.Http
    open System.Text
    open System.Text.Json

    let private v3 (v : V3d) = sprintf "[%.17g,%.17g,%.17g]" v.X v.Y v.Z

    let private readV3 (e : JsonElement) =
        let a = e.EnumerateArray() |> Seq.map (fun v -> v.GetDouble()) |> Seq.toArray
        V3d(a.[0], a.[1], a.[2])

    // The parser runs inside the document's scope so the JsonDocument (whose
    // backing buffer is an ArrayPool rental) can be disposed — parsers must
    // fully materialise their result, nothing lazy may escape the callback.
    let private post (serverUrl : string) (path : string) (json : string)
                     (parse : JsonElement -> 'T) : Async<'T> =
        async {
            use content = new StringContent(json, Encoding.UTF8, "application/json")
            let! resp = Http.client.PostAsync(serverUrl.TrimEnd('/') + path, content) |> Async.AwaitTask
            resp.EnsureSuccessStatusCode() |> ignore
            let! text = resp.Content.ReadAsStringAsync() |> Async.AwaitTask
            use doc = JsonDocument.Parse text
            return parse doc.RootElement
        }

    let rayHit (serverUrl : string) (name : string) (index : int) (origin : V3d) (direction : V3d) =
        async {
            let json = sprintf """{"name":"%s","index":%d,"origin":%s,"direction":%s}""" name index (v3 origin) (v3 direction)
            return! post serverUrl "/query/ray" json (fun r ->
                if r.GetProperty("hit").GetBoolean() then
                    Some {| t = float32 (r.GetProperty("t").GetDouble())
                            point = readV3 (r.GetProperty "point")
                            triangleId = r.GetProperty("triangleId").GetInt32() |}
                else None)
        }
