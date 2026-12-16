module Handlers

open Giraffe

let webApp : HttpHandler =
    choose [
        routeStartsWith "/api/" >=> RequestErrors.notFound (text "unknown endpoint")
    ]
