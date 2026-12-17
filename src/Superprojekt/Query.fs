namespace Superprojekt

module Query =

    open System.Net.Http
    open System.Text
    open System.Text.Json

    // The parser runs inside the document's scope so the JsonDocument (whose
    // backing buffer is an ArrayPool rental) can be disposed — parsers must
    // fully materialise their result, nothing lazy may escape the callback.
    let post (serverUrl : string) (path : string) (json : string)
             (parse : JsonElement -> 'T) : Async<'T> =
        async {
            use content = new StringContent(json, Encoding.UTF8, "application/json")
            let! resp = Http.client.PostAsync(serverUrl.TrimEnd('/') + path, content) |> Async.AwaitTask
            resp.EnsureSuccessStatusCode() |> ignore
            let! text = resp.Content.ReadAsStringAsync() |> Async.AwaitTask
            use doc = JsonDocument.Parse text
            return parse doc.RootElement
        }

    // Occluder shares of a region (shap, sole, joint per box, in lx) and,
    // with `suggestions`, the edits that fix its deficit.
    let explain (serverUrl : string) (scene : Lightsim.SceneState) (region : Lightsim.Region) (suggestions : bool)
            : Async<Result<Lightsim.OccluderShare[] * Lightsim.Suggestion[] option, string>> =
        async {
            let json =
                Lightsim.Json.toText (fun w ->
                    w.WriteStartObject()
                    Lightsim.Json.writeState w "scene" scene
                    Lightsim.Json.writeRegion w "region" region
                    w.WriteBoolean("suggestions", suggestions)
                    w.WriteEndObject())
            let! answer =
                post serverUrl "/sim/explain" json (fun root ->
                    Lightsim.Json.readOccluders (root.GetProperty "occluders"),
                    Lightsim.Json.readSuggestions (root.GetProperty "suggestions"))
            return Result.Ok answer
        }

    // Dimming levels of the optimizer and, with `zoneCosts`, the counterfactual cost per zone in W.
    let optimize (serverUrl : string) (scene : Lightsim.SceneState) (zoneCosts : bool) : Async<Lightsim.OptAnswer> =
        let json =
            Lightsim.Json.toText (fun w ->
                w.WriteStartObject()
                Lightsim.Json.writeState w "scene" scene
                w.WriteBoolean("zoneCosts", zoneCosts)
                w.WriteEndObject())
        post serverUrl "/sim/optimize" json Lightsim.Json.readOptimize

    // Joint value of one box per texel, in lx.
    let jointmap (serverUrl : string) (scene : Lightsim.SceneState) (boxId : string) : Async<Result<float32[], string>> =
        async {
            let json =
                Lightsim.Json.toText (fun w ->
                    w.WriteStartObject()
                    Lightsim.Json.writeState w "scene" scene
                    w.WriteString("box", boxId)
                    w.WriteEndObject())
            use content = new StringContent(json, Encoding.UTF8, "application/json")
            let! resp = Http.client.PostAsync(serverUrl.TrimEnd('/') + "/sim/jointmap", content) |> Async.AwaitTask
            resp.EnsureSuccessStatusCode() |> ignore
            let! bytes = resp.Content.ReadAsByteArrayAsync() |> Async.AwaitTask
            return Lightsim.Sim.decodeMap bytes
        }

    // Columns of the listed lights (None = all lights), decoded from the binary response.
    let columns (serverUrl : string) (scene : Lightsim.SceneState) (lights : string[] option)
            : Async<Result<int * (string * Lightsim.Columns)[], string>> =
        async {
            let json =
                Lightsim.Json.toText (fun w ->
                    w.WriteStartObject()
                    Lightsim.Json.writeState w "scene" scene
                    match lights with
                    | Some ids ->
                        w.WriteStartArray "lights"
                        for id in ids do w.WriteStringValue id
                        w.WriteEndArray()
                    | None -> w.WriteNull "lights"
                    w.WriteEndObject())
            use content = new StringContent(json, Encoding.UTF8, "application/json")
            let! resp = Http.client.PostAsync(serverUrl.TrimEnd('/') + "/sim/columns", content) |> Async.AwaitTask
            resp.EnsureSuccessStatusCode() |> ignore
            let! bytes = resp.Content.ReadAsByteArrayAsync() |> Async.AwaitTask
            return Lightsim.Sim.decode bytes
        }
