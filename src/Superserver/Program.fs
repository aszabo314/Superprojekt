open Microsoft.AspNetCore.Builder
open Microsoft.Extensions.DependencyInjection
open Giraffe

// Posts the office preset with the zone region Z1 to the explain endpoint of
// a running server and compares the sum of the shap values with the mean of
// g_occ over that zone from a simulation built here.
let private checkExplain (baseUrl : string) : int =
    let s = (Lightsim.Presets.byName "office").Value
    let region = Lightsim.ZoneRegion "Z1"
    let sim = Lightsim.Sim.buildAll s
    let fields = Lightsim.Fields.computeFull sim s
    let texels = Lightsim.Region.resolve s sim.Geo.Layout fields region
    let expected = Lightsim.Region.meanOf sim.Geo.Layout texels fields.Gocc
    let body =
        Lightsim.Json.toText (fun w ->
            w.WriteStartObject()
            Lightsim.Json.writeState w "scene" s
            Lightsim.Json.writeRegion w "region" region
            w.WriteBoolean("suggestions", false)
            w.WriteEndObject())
    try
        use client = new System.Net.Http.HttpClient()
        use content = new System.Net.Http.StringContent(body, System.Text.Encoding.UTF8, "application/json")
        let resp = client.PostAsync(baseUrl.TrimEnd('/') + "/api/sim/explain", content).Result
        let text = resp.Content.ReadAsStringAsync().Result
        if not resp.IsSuccessStatusCode then
            printfn "CHECK-EXPLAIN FAIL HTTP %d: %s" (int resp.StatusCode) text
            1
        else
            use doc = System.Text.Json.JsonDocument.Parse text
            let shares = Lightsim.Json.readOccluders (doc.RootElement.GetProperty "occluders")
            let sum = shares |> Array.sumBy (fun o -> o.Shap)
            let rel = abs (sum - expected) / max 1e-12 (abs expected)
            let top = shares |> Array.sortBy (fun o -> -o.Shap) |> Array.truncate 3 |> Array.map (fun o -> sprintf "%s %.2f" o.Id o.Shap)
            printfn "CHECK-EXPLAIN %s zone=Z1 texels=%d occluders=%d sumShap=%.6f meanGocc=%.6f rel=%.2e limit=1e-4 top=%s suggestions=%s"
                (if rel <= 1e-4 && shares.Length > 0 then "PASS" else "FAIL") texels.Length shares.Length sum expected rel
                (System.String.Join(", ", top))
                (doc.RootElement.GetProperty("suggestions").ValueKind.ToString())
            if rel <= 1e-4 && shares.Length > 0 then 0 else 1
    with e ->
        printfn "CHECK-EXPLAIN NOT RUN no answer from %s (%s)" baseUrl (e.GetBaseException().Message)
        2

[<EntryPoint>]
let main args =
    if args |> Array.contains "--selftest" then
        exit (if Lightsim.SelfTest.run () = 0 then 0 else 1)
    match Array.tryFindIndex ((=) "--check-explain") args with
    | Some i -> exit (checkExplain (if i + 1 < args.Length && args.[i + 1].StartsWith "http" then args.[i + 1] else "http://localhost:8002"))
    | None -> ()
    match Array.tryFindIndex ((=) "--dump-preset") args with
    | Some i ->
        match (if i + 1 < args.Length then Lightsim.Presets.byName args.[i + 1] else None) with
        | Some s ->
            printfn "%s" (Lightsim.Json.stateToJson s)
            exit 0
        | None ->
            eprintfn "usage: --dump-preset office|hall"
            exit 1
    | None -> ()
    let builder = WebApplication.CreateBuilder(args)
    builder.Services.AddGiraffe() |> ignore
    let app = builder.Build()
    app.UseBlazorFrameworkFiles() |> ignore
    // no-cache (= revalidate every load) on the hand-edited shell assets — a stale
    // cached style.css silently breaks new overlay widgets; the Blazor framework
    // files stay on their own fingerprinted caching.
    let staticOpts = StaticFileOptions()
    staticOpts.OnPrepareResponse <- fun ctx ->
        let p = ctx.File.Name.ToLowerInvariant()
        if p.EndsWith ".css" || p.EndsWith ".html" || p.EndsWith ".js" then
            ctx.Context.Response.Headers.CacheControl <- "no-cache"
    app.UseStaticFiles(staticOpts) |> ignore
    app.UseGiraffe(Handlers.webApp) |> ignore
    app.MapFallbackToFile("index.html", staticOpts) |> ignore
    app.Run()
    0
