module Handlers

open Giraffe

let webApp : HttpHandler =
    choose [
        POST >=> route "/api/sim/columns" >=> QueryHandlers.columns
        POST >=> route "/api/sim/explain" >=> QueryHandlers.explain
        POST >=> route "/api/sim/jointmap" >=> QueryHandlers.jointmap
        POST >=> route "/api/sim/optimize" >=> QueryHandlers.optimize
        routeStartsWith "/api/" >=> RequestErrors.notFound (text "unknown endpoint")
    ]
