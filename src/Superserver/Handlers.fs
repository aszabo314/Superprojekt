module Handlers

open Giraffe

let webApp : HttpHandler =
    choose [
        POST >=> route "/api/sim/columns" >=> QueryHandlers.columns
        routeStartsWith "/api/" >=> RequestErrors.notFound (text "unknown endpoint")
    ]
