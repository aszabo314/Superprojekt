namespace Superprojekt

module Http =
    let client = new System.Net.Http.HttpClient()

module ApiConfig =
    open Aardworx.WebAssembly

    let apiBase =
        lazy (
            let uri = System.Uri(Window.Location.Href)
            let mutable path = uri.AbsolutePath
            if path.Contains('.') then path <- path.Substring(0, path.LastIndexOf('/') + 1)
            path <- path.TrimEnd('/')
            uri.GetLeftPart(System.UriPartial.Authority) + path + "/api"
        )

    let private urlParams =
        lazy (
            let uri = System.Uri(Window.Location.Href)
            uri.Query.TrimStart('?').Split('&')
            |> Array.choose (fun kv ->
                let i = kv.IndexOf '='
                if i > 0 then
                    Some (kv.Substring(0, i), System.Uri.UnescapeDataString(kv.Substring(i + 1).Replace('+', ' ')))
                else None)
            |> Map.ofArray
        )

    let urlParam (name : string) =
        Map.tryFind name urlParams.Value |> Option.filter (fun s -> s <> "")
