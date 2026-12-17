namespace Superprojekt

module Query =

    open System.Net.Http
    open System.Text
    open System.Text.Json
    open Lightsim

    let private url (path : string) = ApiConfig.apiBase.Value.TrimEnd('/') + path

    let private send (request : string -> HttpContent -> System.Threading.Tasks.Task<HttpResponseMessage>)
                     (path : string) (json : string) (read : HttpContent -> System.Threading.Tasks.Task<'T>) : Async<'T> =
        async {
            use content = new StringContent(json, Encoding.UTF8, "application/json")
            use! resp = request (url path) content |> Async.AwaitTask
            // The text of the server names the rule a refused request broke.
            if not resp.IsSuccessStatusCode then
                let! text = resp.Content.ReadAsStringAsync() |> Async.AwaitTask
                failwith (if text = "" then string resp.StatusCode else text)
            return! read resp.Content |> Async.AwaitTask
        }

    let private postBytes (path : string) (json : string) : Async<byte[]> =
        send (fun u c -> Http.client.PostAsync(u, c)) path json (fun c -> c.ReadAsByteArrayAsync())

    // The parser runs inside the document's scope so the JsonDocument (whose
    // backing buffer is an ArrayPool rental) can be disposed — parsers must
    // fully materialise their result, nothing lazy may escape the callback.
    let private post (path : string) (json : string) (parse : JsonElement -> 'T) : Async<'T> =
        async {
            let! text = send (fun u c -> Http.client.PostAsync(u, c)) path json (fun c -> c.ReadAsStringAsync())
            use doc = JsonDocument.Parse text
            return parse doc.RootElement
        }

    let private get (path : string) : Async<string> =
        async {
            use! resp = Http.client.GetAsync(url path) |> Async.AwaitTask
            resp.EnsureSuccessStatusCode() |> ignore
            return! resp.Content.ReadAsStringAsync() |> Async.AwaitTask
        }

    let private sceneBody (scene : SceneState) (rest : Utf8JsonWriter -> unit) : string =
        Json.toText (fun w ->
            w.WriteStartObject()
            Json.writeState w "scene" scene
            rest w
            w.WriteEndObject())

    let private orFail (r : Result<'T, string>) : 'T =
        match r with
        | Result.Ok v -> v
        | Result.Error e -> failwith e

    // Occluder shares of a region (shap, sole, joint per box, in lx) and,
    // with `suggestions`, the edits that fix its deficit.
    let explain (scene : SceneState) (region : Region) (suggestions : bool) : Async<OccluderShare[] * Suggestion[] option> =
        let json = sceneBody scene (fun w -> Json.writeRegion w "region" region; w.WriteBoolean("suggestions", suggestions))
        post "/sim/explain" json (fun root ->
            Json.readOccluders (root.GetProperty "occluders"), Json.readSuggestions (root.GetProperty "suggestions"))

    // Dimming levels of the optimizer and, with `zoneCosts`, the counterfactual cost per zone in W.
    let optimize (scene : SceneState) (zoneCosts : bool) : Async<OptAnswer> =
        post "/sim/optimize" (sceneBody scene (fun w -> w.WriteBoolean("zoneCosts", zoneCosts))) Json.readOptimize

    // Joint value of one box per texel, in lx.
    let jointmap (scene : SceneState) (boxId : string) : Async<float32[]> =
        async {
            let! bytes = postBytes "/sim/jointmap" (sceneBody scene (fun w -> w.WriteString("box", boxId)))
            return orFail (Sim.decodeMap bytes)
        }

    // Texel count and columns of the listed lights (None = all lights).
    let columns (scene : SceneState) (lights : string[] option) : Async<int * (string * Columns)[]> =
        async {
            let json =
                sceneBody scene (fun w ->
                    match lights with
                    | Some ids ->
                        w.WriteStartArray "lights"
                        for id in ids do w.WriteStringValue id
                        w.WriteEndArray()
                    | None -> w.WriteNull "lights")
            let! bytes = postBytes "/sim/columns" json
            return orFail (Sim.decode bytes)
        }

    let listSaves () : Async<string[]> =
        async {
            let! text = get "/saves"
            use doc = JsonDocument.Parse text
            return [| for e in doc.RootElement.EnumerateArray() -> e.GetString() |]
        }

    let getSave (name : string) : Async<string> = get ("/saves/" + System.Uri.EscapeDataString name)

    let putSave (name : string) (json : string) : Async<unit> =
        send (fun u c -> Http.client.PutAsync(u, c)) ("/saves/" + System.Uri.EscapeDataString name) json
             (fun _ -> System.Threading.Tasks.Task.FromResult ())

    // The file name the server stored the log under.
    let postLog (json : string) : Async<string> = post "/logs" json (fun root -> root.GetProperty("file").GetString())

    let selfTest () : Async<string> = get "/selftest"
