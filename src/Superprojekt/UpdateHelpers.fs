namespace Superprojekt

open Aardworx.WebAssembly
open Aardvark.Dom
open Superprojekt

// Debounce/generation state lives at module level, never in the model.
module UpdateHelpers =

    let mutable toastCts : System.Threading.CancellationTokenSource =
        new System.Threading.CancellationTokenSource()

    let showToast (env : Env<Message>) (text : string) (model : Model) =
        toastCts.Cancel()
        toastCts.Dispose()
        toastCts <- new System.Threading.CancellationTokenSource()
        let token = toastCts.Token
        task {
            try
                do! System.Threading.Tasks.Task.Delay(3000, token)
                if not token.IsCancellationRequested then env.Emit [ClearToast]
            with _ -> ()
        } |> ignore
        { model with Toast = Some text }

    let mutable private loadingDone = false

    // The hidden marker the smoke and shader-precompile scripts wait for.
    let markLoadingDone () =
        if not loadingDone then
            loadingDone <- true
            let d = Window.Document.CreateElement("div")
            d.Id <- "loading-done"
            d.Style.Visibility <- "hidden"
            d.Style.Position <- "fixed"
            d.Style.PointerEvents <- "none"
            Window.Document.Body.AppendChild(d) |> ignore
