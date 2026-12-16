namespace Lightsim

open System.Threading.Tasks

module Bounce =

    // Patch direct illuminance D_p of one light.
    let patchDirect (l : Layout) (adir : float32[]) : float[] =
        let d = Array.zeroCreate<float> l.NP
        for i in 0 .. l.N - 1 do
            if l.Valid.[i] then
                let p = l.PatchOf.[i]
                d.[p] <- d.[p] + l.Area.[i] * float adir.[i]
        for p in 0 .. l.NP - 1 do
            if l.PatchArea.[p] > 0.0 then d.[p] <- d.[p] / l.PatchArea.[p]
        d

    // Transfer matrix F[q·NP + p] (sender p → receiver q) with flux-conserving
    // columns, and the column sums S_p before normalization.
    let transfer (l : Layout) : float32[] * float[] =
        let np = l.NP
        let raw = Array.zeroCreate<float> (np * np)
        let nx = Array.init np (fun p -> l.Faces.[l.PatchFace.[p]].N.X)
        let ny = Array.init np (fun p -> l.Faces.[l.PatchFace.[p]].N.Y)
        let nz = Array.init np (fun p -> l.Faces.[l.PatchFace.[p]].N.Z)
        Parallel.For(0, np, fun q ->
            if l.PatchArea.[q] > 0.0 then
                let qx, qy, qz = l.PatchX.[q], l.PatchY.[q], l.PatchZ.[q]
                for p in 0 .. np - 1 do
                    if p <> q && l.PatchArea.[p] > 0.0 then
                        let vx = l.PatchX.[p] - qx
                        let vy = l.PatchY.[p] - qy
                        let vz = l.PatchZ.[p] - qz
                        let r2 = vx * vx + vy * vy + vz * vz
                        let r = sqrt r2
                        if r > 0.0 then
                            let cq = (nx.[q] * vx + ny.[q] * vy + nz.[q] * vz) / r
                            let cp = -(nx.[p] * vx + ny.[p] * vy + nz.[p] * vz) / r
                            if cq > 0.0 && cp > 0.0 then
                                if not (Rays.anyOccluder l qx qy qz l.PatchX.[p] l.PatchY.[p] l.PatchZ.[p]) then
                                    let ap = l.PatchArea.[p]
                                    raw.[q * np + p] <- cq * cp * ap / (System.Math.PI * r2 + ap)) |> ignore
        let s = Array.zeroCreate<float> np
        for q in 0 .. np - 1 do
            let aq = l.PatchArea.[q]
            if aq > 0.0 then
                let row = q * np
                for p in 0 .. np - 1 do
                    s.[p] <- s.[p] + raw.[row + p] * aq
        let f = Array.zeroCreate<float32> (np * np)
        Parallel.For(0, np, fun q ->
            let row = q * np
            for p in 0 .. np - 1 do
                if s.[p] > 0.0 then
                    f.[row + p] <- float32 (raw.[row + p] * l.PatchArea.[p] / s.[p])) |> ignore
        f, s

    let patchRho (s : SceneState) (l : Layout) : float[] =
        let faceRho = l.Faces |> Array.map (Layout.faceReflectance s)
        Array.init l.NP (fun p -> faceRho.[l.PatchFace.[p]])

    // Patch indirect illuminance G = sum over the bounces.
    let gather (l : Layout) (f : float32[]) (rho : float[]) (d : float[]) : float[] =
        let np = l.NP
        let total = Array.zeroCreate<float> np
        let mutable src = d
        for _ in 1 .. BOUNCES do
            let emit = Array.init np (fun p -> rho.[p] * src.[p])
            let g = Array.zeroCreate<float> np
            Parallel.For(0, np, fun q ->
                let row = q * np
                let mutable acc = 0.0
                for p in 0 .. np - 1 do
                    acc <- acc + float f.[row + p] * emit.[p]
                g.[q] <- acc) |> ignore
            for q in 0 .. np - 1 do total.[q] <- total.[q] + g.[q]
            src <- g
        total

    // Bilinear interpolation of G over the patch grid of each face; inactive
    // patches get weight 0 and the remaining weights are renormalized.
    let upsample (l : Layout) (g : float[]) : float32[] =
        let a = Array.zeroCreate<float32> l.N
        for f in l.Faces do
            for iv in 0 .. f.Nv - 1 do
                let gv = max 0.0 (min (float (f.Pv - 1)) ((float iv + 0.5) * float f.Pv / float f.Nv - 0.5))
                let v0 = min (int gv) (max 0 (f.Pv - 2))
                let v1 = min (v0 + 1) (f.Pv - 1)
                let fv = gv - float v0
                for iu in 0 .. f.Nu - 1 do
                    let i = f.Offset + iv * f.Nu + iu
                    if l.Valid.[i] then
                        let gu = max 0.0 (min (float (f.Pu - 1)) ((float iu + 0.5) * float f.Pu / float f.Nu - 0.5))
                        let u0 = min (int gu) (max 0 (f.Pu - 2))
                        let u1 = min (u0 + 1) (f.Pu - 1)
                        let fu = gu - float u0
                        let mutable wsum = 0.0
                        let mutable acc = 0.0
                        let p00 = f.PatchOffset + v0 * f.Pu + u0
                        let p10 = f.PatchOffset + v0 * f.Pu + u1
                        let p01 = f.PatchOffset + v1 * f.Pu + u0
                        let p11 = f.PatchOffset + v1 * f.Pu + u1
                        let w00 = (1.0 - fu) * (1.0 - fv)
                        let w10 = fu * (1.0 - fv)
                        let w01 = (1.0 - fu) * fv
                        let w11 = fu * fv
                        if l.PatchArea.[p00] > 0.0 then wsum <- wsum + w00; acc <- acc + w00 * g.[p00]
                        if l.PatchArea.[p10] > 0.0 then wsum <- wsum + w10; acc <- acc + w10 * g.[p10]
                        if l.PatchArea.[p01] > 0.0 then wsum <- wsum + w01; acc <- acc + w01 * g.[p01]
                        if l.PatchArea.[p11] > 0.0 then wsum <- wsum + w11; acc <- acc + w11 * g.[p11]
                        if wsum > 0.0 then a.[i] <- float32 (acc / wsum)
        a
