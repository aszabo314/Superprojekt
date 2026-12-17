namespace Lightsim

open System
open System.IO
open System.Text

// Per light at d = 1, one value per texel.
type Columns = { Adir : float32[]; Aind : float32[]; Blk : float32[] }

// Everything of one light that depends only on geometry, type, mounting
// point and yaw (not on id, dimming or reflectance).
type LightData = { Rays : RayData; D : float[] }

type GeoData = { Layout : Layout; F : float32[]; S : float[] }

type FullSim = { Scene : SceneState; Geo : GeoData; Lights : LightData[]; Cols : Columns[] }

type ClientSim = { Layout : Layout; Cols : Map<string, Columns> }

module Sim =

    let buildGeo (s : SceneState) : GeoData =
        let l = Layout.build s
        let f, sums = Bounce.transfer l
        { Layout = l; F = f; S = sums }

    let buildLight (geo : GeoData) (s : SceneState) (typeKey : string) (mount : int) (yaw : int) : LightData =
        let rays = Rays.build geo.Layout s typeKey mount yaw
        { Rays = rays; D = Bounce.patchDirect geo.Layout rays.Adir }

    let indirectRho (geo : GeoData) (rho : float[]) (ld : LightData) : float32[] =
        Bounce.upsample geo.Layout (Bounce.gather geo.Layout geo.F rho ld.D)

    let indirect (geo : GeoData) (s : SceneState) (ld : LightData) : float32[] =
        indirectRho geo (Bounce.patchRho s geo.Layout) ld

    let columns (geo : GeoData) (rho : float[]) (ld : LightData) : Columns =
        { Adir = ld.Rays.Adir; Aind = indirectRho geo rho ld; Blk = ld.Rays.Blk }

    let buildAll (s : SceneState) : FullSim =
        let geo = buildGeo s
        let rho = Bounce.patchRho s geo.Layout
        let lights = s.Lights |> Array.map (fun l -> buildLight geo s l.Type l.Mount l.Yaw)
        { Scene = s; Geo = geo; Lights = lights; Cols = lights |> Array.map (columns geo rho) }

    let zeroColumns (n : int) : Columns =
        { Adir = Array.zeroCreate n; Aind = Array.zeroCreate n; Blk = Array.zeroCreate n }

    // Columns in the order of `lights`; a light without columns yet contributes nothing.
    let aligned (sim : ClientSim) (lights : Light[]) : Columns[] =
        let zero = lazy (zeroColumns sim.Layout.N)
        lights |> Array.map (fun l ->
            match Map.tryFind l.Id sim.Cols with
            | Some c when c.Adir.Length = sim.Layout.N -> c
            | _ -> zero.Value)

    let private num (x : float) = x.ToString("R", Globalization.CultureInfo.InvariantCulture)

    let geometryKey (s : SceneState) : string =
        let sb = StringBuilder()
        let add (x : float) = sb.Append(num x).Append(';') |> ignore
        add s.Room.Size.X; add s.Room.Size.Y; add s.Room.Size.Z
        add s.Texel.Room; add s.Texel.Furniture
        add s.Mount.X0; add s.Mount.Y0; add s.Mount.Dx; add s.Mount.Dy
        sb.Append(s.Mount.Nx).Append(';').Append(s.Mount.Ny).Append('|') |> ignore
        for b in s.Boxes do
            add b.X0; add b.Y0; add b.Size.X; add b.Size.Y; add b.Size.Z
            sb.Append(b.Kind).Append('|') |> ignore
        let hash = Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()))
        Convert.ToHexString hash

    let lightKey (geoKey : string) (typeKey : string) (mount : int) (yaw : int) =
        sprintf "%s/%s/%d/%d" geoKey typeKey mount yaw

    let private writeFloats (bw : BinaryWriter) (a : float32[]) =
        bw.Write(Runtime.InteropServices.MemoryMarshal.AsBytes(ReadOnlySpan<float32>(a)))

    // Wire format "LSIM": version, N, L, then per light id + Adir + Aind + Blk.
    let encode (n : int) (lights : (string * Columns)[]) : byte[] =
        use ms = new MemoryStream()
        use bw = new BinaryWriter(ms)
        bw.Write("LSIM"B)
        bw.Write(1)
        bw.Write(n)
        bw.Write(lights.Length)
        for (id, c) in lights do
            let idBytes = Encoding.UTF8.GetBytes id
            bw.Write(idBytes.Length)
            bw.Write(idBytes)
            writeFloats bw c.Adir
            writeFloats bw c.Aind
            writeFloats bw c.Blk
        bw.Flush()
        ms.ToArray()

    let decode (data : byte[]) : Result<int * (string * Columns)[], string> =
        try
            if data.Length < 16 || data.[0] <> byte 'L' || data.[1] <> byte 'S' || data.[2] <> byte 'I' || data.[3] <> byte 'M' then
                Error "not a column file"
            elif BitConverter.ToInt32(data, 4) <> 1 then Error "unsupported column format version"
            else
                let n = BitConverter.ToInt32(data, 8)
                let count = BitConverter.ToInt32(data, 12)
                let mutable pos = 16
                let readFloats () =
                    let a = Array.zeroCreate<float32> n
                    Buffer.BlockCopy(data, pos, a, 0, n * 4)
                    pos <- pos + n * 4
                    a
                let lights =
                    Array.init count (fun _ ->
                        let len = BitConverter.ToInt32(data, pos)
                        let id = Encoding.UTF8.GetString(data, pos + 4, len)
                        pos <- pos + 4 + len
                        let adir = readFloats ()
                        let aind = readFloats ()
                        let blk = readFloats ()
                        id, { Adir = adir; Aind = aind; Blk = blk })
                Ok (n, lights)
        with e -> Error ("column file damaged: " + e.Message)

    // Wire format "LMAP": N, then one float32 per texel.
    let encodeMap (map : float32[]) : byte[] =
        use ms = new MemoryStream()
        use bw = new BinaryWriter(ms)
        bw.Write("LMAP"B)
        bw.Write(map.Length)
        writeFloats bw map
        bw.Flush()
        ms.ToArray()

    let decodeMap (data : byte[]) : Result<float32[], string> =
        if data.Length < 8 || data.[0] <> byte 'L' || data.[1] <> byte 'M' || data.[2] <> byte 'A' || data.[3] <> byte 'P' then
            Error "not a texel map"
        else
            let n = BitConverter.ToInt32(data, 4)
            if n < 0 || data.Length <> 8 + 4 * n then Error "texel map damaged"
            else
                let a = Array.zeroCreate<float32> n
                Buffer.BlockCopy(data, 8, a, 0, n * 4)
                Ok a
