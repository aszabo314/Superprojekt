namespace Lightsim

module Emission =

    // Relative intensity at polar angle gamma (radians, 0 = straight down).
    let tableAt (table : float[]) (gamma : float) =
        let g = gamma * (18.0 / System.Math.PI)
        if g <= 0.0 then table.[0]
        elif g >= 18.0 then table.[18]
        else
            let i = int g
            let f = g - float i
            table.[i] * (1.0 - f) + table.[i + 1] * f

    let private integrate (steps : int) (f : float -> float) =
        let h = System.Math.PI / float steps
        let mutable acc = 0.0
        for k in 0 .. steps - 1 do
            let g = (float k + 0.5) * h
            acc <- acc + f g * sin g
        2.0 * System.Math.PI * acc * h

    let norm (table : float[]) = integrate 1800 (tableAt table)

    let private normCache = System.Collections.Concurrent.ConcurrentDictionary<string, float>()

    // Candela per sample per unit of relative intensity: Flux / (N · n_s).
    let scale (t : LightType) =
        let n = normCache.GetOrAdd(t.Key, fun _ -> norm t.Table)
        t.Flux / (n * float t.Offsets.Length)

    let intensity (t : LightType) (gamma : float) = scale t * tableAt t.Table gamma

    let integratedFlux (t : LightType) (steps : int) =
        integrate steps (fun g -> float t.Offsets.Length * intensity t g)

    let power (t : LightType) (d : float) =
        let p = t.Power
        if d <= fst p.[0] then snd p.[0]
        elif d >= fst p.[p.Length - 1] then snd p.[p.Length - 1]
        else
            let mutable i = 0
            while d > fst p.[i + 1] do i <- i + 1
            let (d0, w0) = p.[i]
            let (d1, w1) = p.[i + 1]
            w0 + (w1 - w0) * (d - d0) / (d1 - d0)

    let convert (unit : PowerUnit) (watt : float) =
        match unit with
        | Watt -> watt
        | KwhYear -> watt * HOURS_PER_YEAR / 1000.0
        | EurYear -> watt * HOURS_PER_YEAR / 1000.0 * PRICE_PER_KWH

    let unitLabel (unit : PowerUnit) =
        match unit with
        | Watt -> "W"
        | KwhYear -> "kWh/a"
        | EurYear -> "EUR/a"

module Fmt =

    let num (x : float) =
        let a = abs x
        // thresholds at the rounding boundary, so that 99.96 prints "100" and not "100.0"
        if a >= 99.95 then sprintf "%.0f" x
        elif a >= 9.995 then sprintf "%.1f" x
        else sprintf "%.2f" x

    let power (unit : PowerUnit) (watt : float) =
        sprintf "%s %s" (num (Emission.convert unit watt)) (Emission.unitLabel unit)

    let lx (x : float) = sprintf "%.0f lx" x

    let pct (share : float) = sprintf "%.0f %%" (share * 100.0)
