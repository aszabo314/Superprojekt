module QueryHandlers

open System
open System.IO
open System.Text.Json
open System.Threading.Tasks
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.Logging
open Giraffe
open Lightsim

// One error shell for every query handler: malformed / degenerate bodies → 400,
// a missing item → 404, anything unexpected → 500.
let tryQuery (name : string) (body : HttpContext -> Task<HttpHandler>) : HttpHandler =
    fun next ctx -> task {
        let log = ctx.GetLogger "Superserver"
        try
            let! h = body ctx
            return! h next ctx
        with
        | :? Text.Json.JsonException
        | :? NullReferenceException
        | :? IndexOutOfRangeException
        | :? ArgumentException
        | :? InvalidOperationException
        | :? FormatException as ex ->
            log.LogWarning("{Handler}: bad request ({Message})", name, ex.Message)
            return! RequestErrors.badRequest (text ex.Message) next ctx
        | :? FileNotFoundException
        | :? DirectoryNotFoundException
        | :? Collections.Generic.KeyNotFoundException as ex ->
            log.LogWarning("{Handler}: not found ({Message})", name, ex.Message)
            return! RequestErrors.notFound (text ex.Message) next ctx
        | ex ->
            log.LogError(ex, "{Handler} failed", name)
            return! ServerErrors.internalError (text ex.Message) next ctx
    }

let private prop (e : JsonElement) (name : string) : JsonElement =
    let mutable v = Unchecked.defaultof<JsonElement>
    if e.ValueKind = JsonValueKind.Object && e.TryGetProperty(name, &v) then v
    else raise (FormatException (sprintf "The request has no field \"%s\"." name))

let private readScene (root : JsonElement) : SceneState =
    let s =
        // A state with a missing field is a malformed body, not a missing item.
        try Json.readState (prop root "scene")
        with :? Collections.Generic.KeyNotFoundException as e -> raise (FormatException ("Incomplete scene: " + e.Message))
    if s.Boxes.Length > MAX_OCCLUDERS then raise (FormatException (sprintf "More than %d boxes." MAX_OCCLUDERS))
    s

// Geometry and per-light data of a scene, from the cache or computed.
let private simulate (s : SceneState) (lights : Light[]) : GeoData * LightData[] =
    let geoKey = Sim.geometryKey s
    let geo = SimCache.geo geoKey (fun () -> Sim.buildGeo s)
    let data =
        lights |> Array.Parallel.map (fun l ->
            SimCache.light (Sim.lightKey geoKey l.Type l.Mount l.Yaw) (fun () -> Sim.buildLight geo s l.Type l.Mount l.Yaw))
    geo, data

let private binary (bytes : byte[]) : HttpHandler =
    setHttpHeader "Content-Type" "application/octet-stream" >=> setBody bytes

let private json (write : Utf8JsonWriter -> unit) : HttpHandler =
    setHttpHeader "Content-Type" "application/json" >=> setBodyFromString (Json.toText write)

// Occluder attribution of a region (shap, sole and joint per box, in lx)
// and, if asked for, the edits that fix its deficit.
let explained (s : SceneState) (region : Region) (suggestions : bool) : OccluderShare[] * Suggestion[] option =
    let geo, data = simulate s s.Lights
    let rho = Bounce.patchRho s geo.Layout
    let sim = { Scene = s; Geo = geo; Lights = data; Cols = data |> Array.Parallel.map (Sim.columns geo rho) }
    let fields = Fields.computeFull sim s
    let texels = Region.resolve s geo.Layout fields region
    let shares = Attribution.shares s (Attribution.region geo.Layout data (s.Lights |> Array.map (fun l -> l.D)) texels)
    shares, (if suggestions then Some (Suggest.list1 sim s fields (Region.stats s geo.Layout fields texels)) else None)

let occluders (s : SceneState) (region : Region) : OccluderShare[] = fst (explained s region false)

let explain : HttpHandler =
    tryQuery "explain" (fun ctx -> task {
        let! body = ctx.ReadBodyFromRequestAsync()
        use doc = JsonDocument.Parse body
        let s = readScene doc.RootElement
        let wanted = (prop doc.RootElement "suggestions").GetBoolean()
        let shares, list = explained s (Json.readRegion (prop doc.RootElement "region")) wanted
        return json (fun w ->
            w.WriteStartObject()
            Json.writeOccluders w "occluders" shares
            Json.writeSuggestions w "suggestions" list
            w.WriteEndObject())
    })

let optimize : HttpHandler =
    tryQuery "optimize" (fun ctx -> task {
        let! body = ctx.ReadBodyFromRequestAsync()
        use doc = JsonDocument.Parse body
        let s = readScene doc.RootElement
        let withZoneCosts = (prop doc.RootElement "zoneCosts").GetBoolean()
        let geo, data = simulate s s.Lights
        let rho = Bounce.patchRho s geo.Layout
        let cols = data |> Array.Parallel.map (Sim.columns geo rho)
        let r = Optimizer.run s geo.Layout cols
        let costs = if withZoneCosts then Some (Optimizer.zoneCosts s geo.Layout cols r) else None
        return json (fun w -> Json.writeOptimize w s r costs)
    })

let jointmap : HttpHandler =
    tryQuery "jointmap" (fun ctx -> task {
        let! body = ctx.ReadBodyFromRequestAsync()
        use doc = JsonDocument.Parse body
        let s = readScene doc.RootElement
        let id = (prop doc.RootElement "box").GetString()
        match s.Boxes |> Array.tryFindIndex (fun b -> b.Id = id) with
        | None -> return raise (Collections.Generic.KeyNotFoundException (sprintf "No box \"%s\"." id))
        | Some k ->
            let geo, data = simulate s s.Lights
            return binary (Sim.encodeMap (Attribution.jointMap geo.Layout data (s.Lights |> Array.map (fun l -> l.D)) k))
    })

let columns : HttpHandler =
    tryQuery "columns" (fun ctx -> task {
        let! body = ctx.ReadBodyFromRequestAsync()
        use doc = JsonDocument.Parse body
        let s = readScene doc.RootElement
        let lights =
            match prop doc.RootElement "lights" with
            | ids when ids.ValueKind = JsonValueKind.Array ->
                let wanted = [| for id in ids.EnumerateArray() -> id.GetString() |]
                s.Lights |> Array.filter (fun l -> Array.contains l.Id wanted)
            | _ -> s.Lights
        let geo, data = simulate s lights
        let rho = Bounce.patchRho s geo.Layout
        let cols = data |> Array.Parallel.map (Sim.columns geo rho)
        return binary (Sim.encode geo.Layout.N (Array.zip (lights |> Array.map (fun l -> l.Id)) cols))
    })

let private dataDir (ctx : HttpContext) (sub : string) =
    let root = ctx.GetService<Microsoft.AspNetCore.Hosting.IWebHostEnvironment>().ContentRootPath
    let dir = Path.Combine(root, "data", sub)
    Directory.CreateDirectory dir |> ignore
    dir

let private saveStem = Text.RegularExpressions.Regex @"^[A-Za-z0-9_-]{1,64}$"

// The name may come with or without ".json"; the stem is all that reaches the file system.
let private savePath (ctx : HttpContext) (name : string) =
    let stem = if name.EndsWith(".json", StringComparison.Ordinal) then name.Substring(0, name.Length - 5) else name
    if not (saveStem.IsMatch stem) then
        raise (FormatException "A save name has 1 to 64 characters out of A-Z, a-z, 0-9, _ and -.")
    Path.Combine(dataDir ctx "saves", stem + ".json")

let private body (ctx : HttpContext) = task {
    use ms = new MemoryStream()
    do! ctx.Request.Body.CopyToAsync ms
    return ms.ToArray() }

let listSaves : HttpHandler =
    tryQuery "saves" (fun ctx -> task {
        let names = Directory.GetFiles(dataDir ctx "saves", "*.json") |> Array.map Path.GetFileName |> Array.sort
        return json (fun w ->
            w.WriteStartArray()
            for n in names do w.WriteStringValue n
            w.WriteEndArray()) })

let getSave (name : string) : HttpHandler =
    tryQuery "saves" (fun ctx -> task {
        let! bytes = File.ReadAllBytesAsync (savePath ctx name)
        return setHttpHeader "Content-Type" "application/json" >=> setBody bytes })

// Stored byte for byte, after a check that it reads as a scenario file.
let putSave (name : string) : HttpHandler =
    tryQuery "saves" (fun ctx -> task {
        let path = savePath ctx name
        let! bytes = body ctx
        match Json.fileOfJson (Text.Encoding.UTF8.GetString bytes) with
        | Error e -> raise (FormatException e)
        | Ok _ -> ()
        do! File.WriteAllBytesAsync(path, bytes)
        return setStatusCode 204 })

let postLog : HttpHandler =
    tryQuery "logs" (fun ctx -> task {
        let! bytes = body ctx
        use doc = JsonDocument.Parse(ReadOnlyMemory bytes)
        if doc.RootElement.ValueKind <> JsonValueKind.Array then raise (FormatException "A session log is an array of events.")
        let name = sprintf "log-%s.json" (DateTime.Now.ToString "yyyyMMdd-HHmmss")
        do! File.WriteAllBytesAsync(Path.Combine(dataDir ctx "logs", name), bytes)
        return json (fun w ->
            w.WriteStartObject()
            w.WriteString("file", name)
            w.WriteEndObject()) })

let selfTest : HttpHandler =
    tryQuery "selftest" (fun _ -> task {
        let! output =
            Task.Run(fun () ->
                use out = new StringWriter()
                SelfTest.runTo out |> ignore
                out.ToString())
        return setHttpHeader "Content-Type" "text/plain; charset=utf-8" >=> setBodyFromString output })
