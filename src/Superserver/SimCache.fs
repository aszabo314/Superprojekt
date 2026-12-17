module SimCache

open System
open System.Collections.Generic
open Lightsim

type private Entry<'T> = { Value : Lazy<'T>; mutable Stamp : int64; mutable Bytes : int64 }

let private maxGeo = 4
let private maxLightBytes = 256L * 1024L * 1024L

let private gate = obj ()
let private geos = Dictionary<string, Entry<GeoData>>()
let private lights = Dictionary<string, Entry<LightData>>()
let mutable private clock = 0L

let private lightBytes (ld : LightData) =
    int64 ld.Rays.W.Length * 4L + int64 ld.Rays.O.Length * 8L
    + int64 ld.Rays.Adir.Length * 4L + int64 ld.Rays.Blk.Length * 4L + int64 ld.D.Length * 8L

let private evictOldest (table : Dictionary<string, Entry<'T>>) (keep : string) =
    let mutable oldest = null
    let mutable stamp = Int64.MaxValue
    for kv in table do
        if kv.Key <> keep && kv.Value.Stamp < stamp then
            oldest <- kv.Key
            stamp <- kv.Value.Stamp
    if isNull oldest then false else table.Remove oldest

// The Lazy makes concurrent requests for a missing key compute it once; it is
// forced outside the lock so that unrelated keys do not wait for each other.
let private getOrAdd (table : Dictionary<string, Entry<'T>>) (key : string) (compute : unit -> 'T)
                     (afterInsert : string -> 'T -> Entry<'T> -> unit) : 'T =
    let entry, isNew =
        lock gate (fun () ->
            clock <- clock + 1L
            match table.TryGetValue key with
            | true, e ->
                e.Stamp <- clock
                e, false
            | _ ->
                let e = { Value = Lazy<'T>(compute, Threading.LazyThreadSafetyMode.ExecutionAndPublication); Stamp = clock; Bytes = 0L }
                table.[key] <- e
                e, true)
    try
        let v = entry.Value.Value
        if isNew then lock gate (fun () -> afterInsert key v entry)
        v
    with _ ->
        lock gate (fun () ->
            match table.TryGetValue key with
            | true, e when obj.ReferenceEquals(e, entry) -> table.Remove key |> ignore
            | _ -> ())
        reraise ()

let geo (key : string) (compute : unit -> GeoData) : GeoData =
    getOrAdd geos key compute (fun key _ _ ->
        while geos.Count > maxGeo && evictOldest geos key do ())

let light (key : string) (compute : unit -> LightData) : LightData =
    getOrAdd lights key compute (fun key ld entry ->
        entry.Bytes <- lightBytes ld
        let total () = lights.Values |> Seq.sumBy (fun e -> e.Bytes)
        while total () > maxLightBytes && evictOldest lights key do ())
