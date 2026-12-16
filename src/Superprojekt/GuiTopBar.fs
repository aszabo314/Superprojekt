namespace Superprojekt

open Aardvark.Dom

module GuiTopBar =

    let topBar (env : Env<Message>) (model : AdaptiveModel) =
        div {
            Class "top-bar"
            span { Class "tb-title"; "Light demonstrator" }
        }
