namespace Lightsim

// Per box, in lx: area-weighted mean over the region, weighted with the
// dimming levels.
type AttributionData = { Shap : float[]; Sole : float[]; Joint : float[] }

module Attribution =

    let region (l : Layout) (lights : LightData[]) (d : float[]) (texels : int[]) : AttributionData =
        let nb = l.BoxMin.Length / 3
        let shap = Array.zeroCreate<float> nb
        let sole = Array.zeroCreate<float> nb
        let joint = Array.zeroCreate<float> nb
        let area = texels |> Array.sumBy (fun i -> l.Area.[i])
        if area > 0.0 && nb > 0 then
            for j in 0 .. lights.Length - 1 do
                let dj = d.[j]
                if dj > 0.0 then
                    let rays = lights.[j].Rays
                    let ns = rays.Ns
                    for i in texels do
                        let scale = l.Area.[i] * dj / area
                        for si in 0 .. ns - 1 do
                            let o = rays.O.[i * ns + si]
                            if o <> 0UL then
                                let w = float rays.W.[i * ns + si] * scale
                                let count = System.Numerics.BitOperations.PopCount o
                                let part = w / float count
                                let mutable rest = o
                                while rest <> 0UL do
                                    let k = System.Numerics.BitOperations.TrailingZeroCount rest
                                    rest <- rest &&& (rest - 1UL)
                                    shap.[k] <- shap.[k] + part
                                    joint.[k] <- joint.[k] + w
                                    if count = 1 then sole.[k] <- sole.[k] + w
        { Shap = shap; Sole = sole; Joint = joint }

    let shares (s : SceneState) (a : AttributionData) : OccluderShare[] =
        [| for k in 0 .. a.Joint.Length - 1 do
            if a.Joint.[k] > 0.0 then
                yield { Id = s.Boxes.[k].Id; Shap = a.Shap.[k]; Sole = a.Sole.[k]; Joint = a.Joint.[k] } |]

    // joint of box k for every texel: direct light that returns when k and
    // all its co-occluders are removed.
    let jointMap (l : Layout) (lights : LightData[]) (d : float[]) (k : int) : float32[] =
        let acc = Array.zeroCreate<float> l.N
        let bit = 1UL <<< k
        for j in 0 .. lights.Length - 1 do
            let dj = d.[j]
            if dj > 0.0 then
                let rays = lights.[j].Rays
                let ns = rays.Ns
                for i in 0 .. l.N - 1 do
                    if rays.Blk.[i] > 0.0f then
                        for si in 0 .. ns - 1 do
                            if rays.O.[i * ns + si] &&& bit <> 0UL then
                                acc.[i] <- acc.[i] + dj * float rays.W.[i * ns + si]
        Array.map float32 acc
