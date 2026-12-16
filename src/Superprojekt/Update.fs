namespace Superprojekt

open Aardvark.Dom
open Superprojekt
open UpdateHelpers

module Update =

    let update (env : Env<Message>) (model : Model) (msg : Message) =
        match msg with
        | CameraMessage msg ->
            if msg = OrbitMessage.Rendered then markLoadingDone ()
            { model with Camera = OrbitController.update (Env.map CameraMessage env) model.Camera msg }
        | ShowToast s ->
            showToast env s model
        | ClearToast ->
            if model.Toast.IsNone then model else { model with Toast = None }
