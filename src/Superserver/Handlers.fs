module Handlers

open Giraffe

let webApp : HttpHandler =
    choose [
        POST >=> route "/api/sim/columns" >=> QueryHandlers.columns
        POST >=> route "/api/sim/explain" >=> QueryHandlers.explain
        POST >=> route "/api/sim/jointmap" >=> QueryHandlers.jointmap
        POST >=> route "/api/sim/optimize" >=> QueryHandlers.optimize
        GET >=> route "/api/saves" >=> QueryHandlers.listSaves
        GET >=> routef "/api/saves/%s" QueryHandlers.getSave
        PUT >=> routef "/api/saves/%s" QueryHandlers.putSave
        POST >=> route "/api/logs" >=> QueryHandlers.postLog
        GET >=> route "/api/selftest" >=> QueryHandlers.selfTest
        routeStartsWith "/api/" >=> RequestErrors.notFound (text "unknown endpoint")
    ]
