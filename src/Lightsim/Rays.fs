namespace Lightsim

open System.Threading.Tasks

// Ray records of one light at d = 1: index i·Ns + s.
type RayData =
    { Ns : int
      W : float32[]       // unoccluded direct illuminance of sample s on texel i
      O : uint64[]        // occluder set, bit k = box k
      Adir : float32[]
      Blk : float32[] }

module Rays =

    // Slab test of the segment p → p + d (t in [0, 1]) against box k; a box
    // counts when the overlap interval is longer than 1e-9.
    let segmentHitsBox (bmin : float[]) (bmax : float[]) (k : int)
                       (px : float) (py : float) (pz : float)
                       (dx : float) (dy : float) (dz : float) : bool =
        let mutable t0 = 0.0
        let mutable t1 = 1.0
        let mutable ok = true
        let b = 3 * k
        if abs dx < 1e-12 then
            if px < bmin.[b] || px > bmax.[b] then ok <- false
        else
            let inv = 1.0 / dx
            let ta = (bmin.[b] - px) * inv
            let tb = (bmax.[b] - px) * inv
            if ta < tb then
                (if ta > t0 then t0 <- ta)
                (if tb < t1 then t1 <- tb)
            else
                (if tb > t0 then t0 <- tb)
                (if ta < t1 then t1 <- ta)
        if ok then
            if abs dy < 1e-12 then
                if py < bmin.[b + 1] || py > bmax.[b + 1] then ok <- false
            else
                let inv = 1.0 / dy
                let ta = (bmin.[b + 1] - py) * inv
                let tb = (bmax.[b + 1] - py) * inv
                if ta < tb then
                    (if ta > t0 then t0 <- ta)
                    (if tb < t1 then t1 <- tb)
                else
                    (if tb > t0 then t0 <- tb)
                    (if ta < t1 then t1 <- ta)
        if ok then
            if abs dz < 1e-12 then
                if pz < bmin.[b + 2] || pz > bmax.[b + 2] then ok <- false
            else
                let inv = 1.0 / dz
                let ta = (bmin.[b + 2] - pz) * inv
                let tb = (bmax.[b + 2] - pz) * inv
                if ta < tb then
                    (if ta > t0 then t0 <- ta)
                    (if tb < t1 then t1 <- tb)
                else
                    (if tb > t0 then t0 <- tb)
                    (if ta < t1 then t1 <- ta)
        ok && t1 - t0 > 1e-9

    // All boxes are tested, no early exit: the set feeds the attribution.
    let occluders (l : Layout) (px : float) (py : float) (pz : float)
                  (qx : float) (qy : float) (qz : float) : uint64 =
        let dx = qx - px
        let dy = qy - py
        let dz = qz - pz
        let nb = l.BoxMin.Length / 3
        let mutable set = 0UL
        for k in 0 .. nb - 1 do
            if segmentHitsBox l.BoxMin l.BoxMax k px py pz dx dy dz then
                set <- set ||| (1UL <<< k)
        set

    let anyOccluder (l : Layout) (px : float) (py : float) (pz : float)
                    (qx : float) (qy : float) (qz : float) : bool =
        let dx = qx - px
        let dy = qy - py
        let dz = qz - pz
        let nb = l.BoxMin.Length / 3
        let mutable hit = false
        let mutable k = 0
        while not hit && k < nb do
            if segmentHitsBox l.BoxMin l.BoxMax k px py pz dx dy dz then hit <- true
            k <- k + 1
        hit

    // Unoccluded direct illuminance of one sample at q on a point p with normal n.
    let sampleW (table : float[]) (scale : float)
                (px : float) (py : float) (pz : float)
                (nx : float) (ny : float) (nz : float)
                (qx : float) (qy : float) (qz : float) : float =
        let vx = qx - px
        let vy = qy - py
        let vz = qz - pz
        let r2 = vx * vx + vy * vy + vz * vz
        let r = sqrt r2
        if r <= 0.0 then 0.0
        else
            let cosT = (nx * vx + ny * vy + nz * vz) / r
            if cosT <= 0.0 then 0.0
            else
                let c = vz / r
                let gamma = acos (if c > 1.0 then 1.0 elif c < -1.0 then -1.0 else c)
                scale * Emission.tableAt table gamma * cosT / (if r2 > R2_MIN then r2 else R2_MIN)

    let build (l : Layout) (s : SceneState) (typeKey : string) (mount : int) (yaw : int) : RayData =
        let t = Catalog.lightType typeKey
        let scale = Emission.scale t
        let table = t.Table
        let q = Layout.samplePositions s typeKey mount yaw
        let ns = q.Length
        let w = Array.zeroCreate<float32> (l.N * ns)
        let o = Array.zeroCreate<uint64> (l.N * ns)
        let adir = Array.zeroCreate<float32> l.N
        let blk = Array.zeroCreate<float32> l.N
        let fnx = l.Faces |> Array.map (fun f -> f.N.X)
        let fny = l.Faces |> Array.map (fun f -> f.N.Y)
        let fnz = l.Faces |> Array.map (fun f -> f.N.Z)
        Parallel.For(0, l.N, fun i ->
            if l.Valid.[i] then
                let fi = l.FaceOf.[i]
                let px, py, pz = l.Px.[i], l.Py.[i], l.Pz.[i]
                let mutable a = 0.0
                let mutable b = 0.0
                for si in 0 .. ns - 1 do
                    let qs = q.[si]
                    let ws = sampleW table scale px py pz fnx.[fi] fny.[fi] fnz.[fi] qs.X qs.Y qs.Z
                    if ws > 0.0 then
                        let set = occluders l px py pz qs.X qs.Y qs.Z
                        let w32 = float32 ws
                        w.[i * ns + si] <- w32
                        o.[i * ns + si] <- set
                        if set = 0UL then a <- a + float w32 else b <- b + float w32
                adir.[i] <- float32 a
                blk.[i] <- float32 b) |> ignore
        { Ns = ns; W = w; O = o; Adir = adir; Blk = blk }

    // Direct illuminance at d = 1 of a light that is not installed, with
    // occlusion, on the listed texels only.
    let directOn (l : Layout) (s : SceneState) (typeKey : string) (mount : int) (yaw : int) (texels : int[]) : float[] =
        let t = Catalog.lightType typeKey
        let scale = Emission.scale t
        let q = Layout.samplePositions s typeKey mount yaw
        texels |> Array.map (fun i ->
            let n = l.Faces.[l.FaceOf.[i]].N
            let px, py, pz = l.Px.[i], l.Py.[i], l.Pz.[i]
            let mutable a = 0.0
            for qs in q do
                let ws = sampleW t.Table scale px py pz n.X n.Y n.Z qs.X qs.Y qs.Z
                if ws > 0.0 && not (anyOccluder l px py pz qs.X qs.Y qs.Z) then a <- a + float (float32 ws)
            a)
