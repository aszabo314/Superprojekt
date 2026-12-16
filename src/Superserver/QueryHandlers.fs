module QueryHandlers

open System
open System.IO
open System.Threading.Tasks
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.Logging
open Giraffe
open Aardvark.Base
open Aardvark.Embree

[<CLIMutable>]
type RayRequest     = { Name: string; Index: int; Origin: float[]; Direction: float[] }

[<CLIMutable>]
type ClosestRequest = { Name: string; Index: int; Point: float[] }

let inline toV3d (a : float[]) = V3d(a.[0], a.[1], a.[2])
let inline fromV3d (v : V3d)   = [| v.X; v.Y; v.Z |]

let splitName (fullName : string) =
    let parts = fullName.Split([|'/'|], 2)
    if parts.Length = 2 then parts.[0], parts.[1]
    else "", fullName

let loadMesh (fullName : string) (index : int) =
    let dataset, name = splitName fullName
    MeshCache.get dataset name index

// One error shell for every query handler: malformed / degenerate bodies → 400,
// a missing dataset/mesh → 404, anything unexpected → 500.
let private tryQuery (name : string) (body : HttpContext -> Task<HttpHandler>) : HttpHandler =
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

let rayHandler : HttpHandler =
    tryQuery "ray" (fun ctx -> task {
        let! req = ctx.BindJsonAsync<RayRequest>()
        let lm   = loadMesh req.Name req.Index
        let c    = lm.parsed.centroid
        let orig = V3f(toV3d req.Origin - c)
        let dir  = V3f(toV3d req.Direction)
        let mutable hit = RayHit()
        let ok = lm.scene.Intersect(orig, dir, &hit)
        if ok then
            let worldHit = V3d(orig + dir * hit.T) + c
            return json {| hit = true; t = hit.T; point = fromV3d worldHit; triangleId = int hit.PrimitiveId |}
        else
            return json {| hit = false |}
    })

let closestHandler : HttpHandler =
    tryQuery "closest" (fun ctx -> task {
        let! req = ctx.BindJsonAsync<ClosestRequest>()
        let lm   = loadMesh req.Name req.Index
        let c    = lm.parsed.centroid
        let res  = lm.scene.GetClosestPoint(V3f(toV3d req.Point - c))
        if res.IsValid then
            let worldPt = V3d res.Point + c
            return json {| found = true; point = fromV3d worldPt; distanceSquared = res.DistanceSquared; triangleId = int res.PrimID |}
        else
            return json {| found = false |}
    })
