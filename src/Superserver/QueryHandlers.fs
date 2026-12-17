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
