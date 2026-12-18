namespace Superprojekt

module Http =
    let client = new System.Net.Http.HttpClient()

module ApiConfig =
    open Aardworx.WebAssembly

    let apiBase =
        lazy (
            let uri = System.Uri(Window.Location.Href)
            let path = uri.AbsolutePath
            let dir = if path.Contains('.') then path.Substring(0, path.LastIndexOf('/') + 1) else path
            uri.GetLeftPart(System.UriPartial.Authority) + dir.TrimEnd('/') + "/api"
        )

    let private urlParams =
        lazy (
            System.Uri(Window.Location.Href).Query.TrimStart('?').Split('&')
            |> Array.choose (fun kv ->
                let i = kv.IndexOf '='
                if i > 0 then Some (kv.Substring(0, i), System.Uri.UnescapeDataString(kv.Substring(i + 1).Replace('+', ' ')))
                else None)
            |> Map.ofArray
        )

    let urlParam (name : string) =
        Map.tryFind name urlParams.Value |> Option.filter (fun s -> s <> "")
