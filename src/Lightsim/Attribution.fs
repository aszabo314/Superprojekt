namespace Lightsim

// Per light j and box k, index j·nb + k, in lx (area-weighted mean over the
// region, weighted with the dimming levels).
type AttributionData =
    { Boxes : int
      ShapJK : float[]; SoleJK : float[]; JointJK : float[]
      Shap : float[]; Sole : float[]; Joint : float[] }

module Attribution =

    let region (l : Layout) (lights : LightData[]) (d : float[]) (texels : int[]) : AttributionData =
        let nb = l.BoxMin.Length / 3
        let nl = lights.Length
        let shap = Array.zeroCreate<float> (nl * nb)
        let sole = Array.zeroCreate<float> (nl * nb)
        let joint = Array.zeroCreate<float> (nl * nb)
        let area = texels |> Array.sumBy (fun i -> l.Area.[i])
        if area > 0.0 && nb > 0 then
            for j in 0 .. nl - 1 do
                let dj = d.[j]
                if dj > 0.0 then
                    let rays = lights.[j].Rays
                    let ns = rays.Ns
                    let row = j * nb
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
                                    shap.[row + k] <- shap.[row + k] + part
                                    joint.[row + k] <- joint.[row + k] + w
                                    if count = 1 then sole.[row + k] <- sole.[row + k] + w
        let total (a : float[]) =
            Array.init nb (fun k ->
                let mutable acc = 0.0
                for j in 0 .. nl - 1 do acc <- acc + a.[j * nb + k]
                acc)
        { Boxes = nb; ShapJK = shap; SoleJK = sole; JointJK = joint
          Shap = total shap; Sole = total sole; Joint = total joint }

    let shares (s : SceneState) (a : AttributionData) : OccluderShare[] =
        [| for k in 0 .. a.Boxes - 1 do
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
