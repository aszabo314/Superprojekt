namespace Lightsim

open System.IO
open System.Text
open System.Text.Json

type OptAnswer = { Levels : Map<string, float>; Result : OptResult; ZoneCosts : Map<string, float> option }

module Json =

    let modeName (m : int) = "V" + string m

    let parseMode (s : string) =
        match System.Int32.TryParse(s.TrimStart('V', 'v')) with
        | true, m when m >= 0 && m <= 10 -> Some m
        | _ -> None

    let unitName (u : PowerUnit) = match u with Watt -> "W" | KwhYear -> "kWh" | EurYear -> "EUR"

    let parseUnit (s : string) = match s with "kWh" -> KwhYear | "EUR" -> EurYear | _ -> Watt

    let toText (write : Utf8JsonWriter -> unit) : string =
        use ms = new MemoryStream()
        (
            use w = new Utf8JsonWriter(ms)
            write w
        )
        Encoding.UTF8.GetString(ms.ToArray())

    // A property for a name, a value for null.
    let private writeObject (w : Utf8JsonWriter) (name : string) (fields : unit -> unit) =
        if isNull name then w.WriteStartObject() else w.WriteStartObject name
        fields ()
        w.WriteEndObject()

    let private writeArray (w : Utf8JsonWriter) (name : string) (items : seq<'T>) (item : 'T -> unit) =
        w.WriteStartArray name
        for x in items do item x
        w.WriteEndArray()

    let private writeObjects (w : Utf8JsonWriter) (name : string) (items : seq<'T>) (fields : 'T -> unit) =
        writeArray w name items (fun x -> writeObject w null (fun () -> fields x))

    let private writeNumbers (w : Utf8JsonWriter) (fields : (string * float) list) =
        for (name, x) in fields do w.WriteNumber(name, x)

    let private writeV3 (w : Utf8JsonWriter) (name : string) (v : V3) = writeArray w name [ v.X; v.Y; v.Z ] w.WriteNumberValue

    let private writeLegend (w : Utf8JsonWriter) (name : string) (l : Legend) =
        writeObject w name (fun () ->
            w.WriteString("kind", (match l.Kind with Continuous -> "continuous" | Banded -> "banded"))
            writeNumbers w [ "min", l.Min; "max", l.Max ]
            w.WriteBoolean("log", l.Log)
            writeArray w "breakpoints" l.Breakpoints w.WriteNumberValue
            w.WriteString("colormap", l.Colormap))

    let private zoneId (s : SceneState) (z : int) =
        if z >= 0 && z < s.Zones.Length then s.Zones.[z].Id else null

    let writeStateValue (w : Utf8JsonWriter) (s : SceneState) =
        let v = s.View
        writeObject w null (fun () ->
            w.WriteNumber("version", s.Version)
            w.WriteString("name", s.Name)
            writeObject w "room" (fun () ->
                writeV3 w "size" s.Room.Size
                writeObject w "reflectance" (fun () ->
                    writeNumbers w [ "ceiling", s.Room.Reflectance.Ceiling; "walls", s.Room.Reflectance.Walls; "floor", s.Room.Reflectance.Floor ]))
            writeObject w "texel" (fun () -> writeNumbers w [ "room", s.Texel.Room; "furniture", s.Texel.Furniture ])
            writeObject w "mount" (fun () ->
                writeNumbers w [ "x0", s.Mount.X0; "y0", s.Mount.Y0; "dx", s.Mount.Dx; "dy", s.Mount.Dy ]
                w.WriteNumber("nx", s.Mount.Nx); w.WriteNumber("ny", s.Mount.Ny))
            writeObjects w "lights" s.Lights (fun l ->
                w.WriteString("id", l.Id)
                w.WriteString("type", l.Type)
                w.WriteNumber("mount", l.Mount)
                w.WriteNumber("yaw", l.Yaw)
                w.WriteNumber("d", l.D)
                w.WriteBoolean("locked", l.Locked))
            writeObjects w "boxes" s.Boxes (fun b ->
                w.WriteString("id", b.Id)
                w.WriteString("kind", b.Kind)
                writeArray w "pos" [ b.X0; b.Y0 ] w.WriteNumberValue
                writeV3 w "size" b.Size
                w.WriteBoolean("movable", b.Movable)
                writeObject w "faceZones" (fun () ->
                    for slot in 0 .. 4 do
                        let id = zoneId s b.FaceZones.[slot]
                        if not (isNull id) then w.WriteString(Layout.boxFaceNames.[slot], id)))
            writeObjects w "zones" s.Zones (fun z ->
                w.WriteString("id", z.Id)
                w.WriteString("name", z.Name)
                w.WriteNumber("target", z.Target)
                w.WriteString("color", z.Color))
            writeObject w "roomPaint" (fun () ->
                for slot in 0 .. 5 do
                    let paint = s.RoomPaint.[slot]
                    if paint |> Array.exists (fun z -> z >= 0) then
                        let nu, nv = Layout.roomPaintSize s slot
                        writeObject w Layout.roomFaceNames.[slot] (fun () ->
                            w.WriteNumber("nu", nu)
                            w.WriteNumber("nv", nv)
                            w.WriteStartArray "runs"
                            let mutable i = 0
                            while i < paint.Length do
                                let z = paint.[i]
                                let mutable j = i
                                while j < paint.Length && paint.[j] = z do j <- j + 1
                                w.WriteStartArray()
                                let id = zoneId s z
                                if isNull id then w.WriteNullValue() else w.WriteStringValue id
                                w.WriteNumberValue (j - i)
                                w.WriteEndArray()
                                i <- j
                            w.WriteEndArray()))
            writeObject w "counters" (fun () ->
                w.WriteNumber("light", s.Counters.Light)
                w.WriteNumber("box", s.Counters.Box)
                w.WriteNumber("zone", s.Counters.Zone))
            writeObject w "view" (fun () ->
                w.WriteString("mode", modeName v.Mode)
                w.WriteString("unit", unitName v.Unit)
                writeNumbers w [ "exposure", v.Exposure; "referenceLevel", v.ReferenceLevel ]
                w.WriteBoolean("showZones", v.ShowZones)
                w.WriteBoolean("showMounts", v.ShowMounts)
                writeNumbers w [ "brushRadius", v.BrushRadius; "probeRadius", v.ProbeRadius ]
                writeObject w "legends" (fun () -> for KeyValue (mode, l) in v.Legends do writeLegend w (modeName mode) l)
                writeObject w "camera" (fun () ->
                    writeV3 w "f" v.Camera.F
                    writeNumbers w [ "az", v.Camera.Az; "el", v.Camera.El; "dist", v.Camera.Dist ])))

    let writeState (w : Utf8JsonWriter) (name : string) (s : SceneState) =
        w.WritePropertyName name
        writeStateValue w s

    let stateToJson (s : SceneState) : string = toText (fun w -> writeStateValue w s)

    let private tryProp (e : JsonElement) (name : string) : JsonElement option =
        let mutable v = Unchecked.defaultof<JsonElement>
        if e.ValueKind = JsonValueKind.Object && e.TryGetProperty(name, &v) && v.ValueKind <> JsonValueKind.Null then Some v
        else None

    let private field (read : JsonElement -> 'T) (e : JsonElement) (name : string) (def : 'T) =
        match tryProp e name with Some v -> read v | None -> def

    let private num = field (fun v -> v.GetDouble())
    let private int' = field (fun v -> v.GetInt32())
    let private str = field (fun v -> v.GetString())
    let private bool' = field (fun v -> v.GetBoolean())

    // Throws on a missing field.
    let private number (e : JsonElement) (name : string) = e.GetProperty(name).GetDouble()

    let private floats (e : JsonElement) = [| for v in e.EnumerateArray() -> v.GetDouble() |]

    let readV3 (e : JsonElement) =
        let a = floats e
        V3.mk a.[0] a.[1] a.[2]

    let private readLegend (e : JsonElement) : Legend =
        { Kind = (if str e "kind" "continuous" = "banded" then Banded else Continuous)
          Min = num e "min" 0.0
          Max = num e "max" 1.0
          Log = bool' e "log" false
          Breakpoints = (match tryProp e "breakpoints" with Some b -> floats b | None -> [||])
          Colormap = str e "colormap" "SEQ" }

    let private bad (msg : string) = raise (System.FormatException msg)

    let private checkVersion (e : JsonElement) =
        let version = int' e "version" 0
        if version <> 1 then bad (sprintf "Unsupported file version %d." version)

    [<Literal>]
    let private MAX_TEXELS = 500000.0

    // What `Edit.fs` guarantees for every state it produces. A state that
    // breaks one of these would crash the simulation or exhaust the memory.
    let private validate (s : SceneState) =
        let positive (x : float) = x > 0.0 && x < infinity
        let unique (ids : string[]) = (Array.distinct ids).Length = ids.Length
        let r = s.Room.Size
        if not (positive r.X && positive r.Y && positive r.Z) then bad "The room size must be positive."
        if not (positive s.Texel.Room && positive s.Texel.Furniture) then bad "The texel sizes must be positive."
        let rho = s.Room.Reflectance
        if not ([ rho.Ceiling; rho.Walls; rho.Floor ] |> List.forall (fun x -> x >= 0.0 && x <= 1.0)) then
            bad "The room reflectances must lie between 0 and 1."
        if s.Boxes.Length > MAX_OCCLUDERS then bad (sprintf "More than %d boxes." MAX_OCCLUDERS)
        for b in s.Boxes do
            if not (positive b.Size.X && positive b.Size.Y && positive b.Size.Z && System.Double.IsFinite b.X0 && System.Double.IsFinite b.Y0) then
                bad (sprintf "Box %s has no valid position and size." b.Id)
        let area (v : V3) = 2.0 * (v.X * v.Y + v.X * v.Z + v.Y * v.Z)
        let texels =
            area r / (s.Texel.Room * s.Texel.Room)
            + (s.Boxes |> Array.sumBy (fun b -> area b.Size)) / (s.Texel.Furniture * s.Texel.Furniture)
        if not (texels <= MAX_TEXELS) then bad "The texel grid is too fine for this room."
        if s.Mount.Nx < 1 || s.Mount.Ny < 1 then bad "The mounting grid is empty."
        for l in s.Lights do
            if (Catalog.tryLightType l.Type).IsNone then bad (sprintf "Light %s has the unknown type %s." l.Id l.Type)
            if l.Mount < 0 || l.Mount >= Layout.mountCount s.Mount then bad (sprintf "Light %s has no mounting point." l.Id)
            if not (l.D >= 0.0 && l.D <= 1.0) then bad (sprintf "Light %s has no valid dimming level." l.Id)
        for z in s.Zones do
            if not (positive z.Target) then bad (sprintf "Zone %s has no valid target." z.Id)
        if not (unique (s.Lights |> Array.map (fun l -> l.Id)) && unique (s.Boxes |> Array.map (fun b -> b.Id)) && unique (s.Zones |> Array.map (fun z -> z.Id))) then
            bad "Two lights, boxes or zones share an id."

    // Throws on a malformed document; `stateOfJson` wraps it.
    let readState (e : JsonElement) : SceneState =
        checkVersion e
        let room = e.GetProperty "room"
        let refl = room.GetProperty "reflectance"
        let texel = e.GetProperty "texel"
        let mount = e.GetProperty "mount"
        let zones =
            [| for z in (e.GetProperty "zones").EnumerateArray() ->
                { Id = str z "id" ""; Name = str z "name" ""; Target = num z "target" 100.0; Color = str z "color" "#888888" } |]
        let zoneIdx (id : string) = zones |> Array.tryFindIndex (fun z -> z.Id = id) |> Option.defaultValue -1
        let boxes =
            [| for b in (e.GetProperty "boxes").EnumerateArray() ->
                let pos = floats (b.GetProperty "pos")
                let fz = Array.create 5 -1
                tryProp b "faceZones" |> Option.iter (fun o ->
                    for p in o.EnumerateObject() do
                        let slot = System.Array.IndexOf(Layout.boxFaceNames, p.Name)
                        if slot >= 0 && p.Value.ValueKind = JsonValueKind.String then fz.[slot] <- zoneIdx (p.Value.GetString()))
                { Id = str b "id" ""; Kind = str b "kind" "desk"; X0 = pos.[0]; Y0 = pos.[1]
                  Size = readV3 (b.GetProperty "size"); Movable = bool' b "movable" true; FaceZones = fz } |]
        let lights =
            [| for l in (e.GetProperty "lights").EnumerateArray() ->
                { Id = str l "id" ""; Type = str l "type" "PANEL"; Mount = int' l "mount" 0
                  Yaw = int' l "yaw" 0; D = num l "d" 1.0; Locked = bool' l "locked" false } |]
        let size = readV3 (room.GetProperty "size")
        let view =
            match tryProp e "view" with
            | None -> bad "The file has no view settings."
            | Some v ->
                let c = v.GetProperty "camera"
                let legends =
                    match tryProp v "legends" with
                    | Some o ->
                        o.EnumerateObject()
                        |> Seq.choose (fun p -> parseMode p.Name |> Option.map (fun m -> m, readLegend p.Value))
                        |> Seq.filter (fun (_, lg) -> Display.validLegend lg)
                        |> Map.ofSeq
                    | None -> Map.empty
                { Mode = parseMode (str v "mode" "V0") |> Option.defaultValue 0
                  Unit = parseUnit (str v "unit" "W")
                  Exposure = num v "exposure" 0.0
                  ReferenceLevel = num v "referenceLevel" 500.0
                  ShowZones = bool' v "showZones" true
                  ShowMounts = bool' v "showMounts" false
                  BrushRadius = num v "brushRadius" 0.5
                  ProbeRadius = num v "probeRadius" 0.75
                  Legends = legends
                  Camera = { F = readV3 (c.GetProperty "f"); Az = num c "az" -60.0; El = num c "el" 40.0; Dist = num c "dist" 20.0 } }
        let counters = e.GetProperty "counters"
        let s =
            { Version = 1
              Name = str e "name" "Scene"
              Room = { Size = size
                       Reflectance = { Ceiling = num refl "ceiling" 0.7; Walls = num refl "walls" 0.5; Floor = num refl "floor" 0.2 } }
              Texel = { Room = num texel "room" TEXEL_ROOM; Furniture = num texel "furniture" TEXEL_FURN }
              Mount = { X0 = num mount "x0" 0.0; Y0 = num mount "y0" 0.0; Dx = num mount "dx" 1.0; Dy = num mount "dy" 1.0
                        Nx = int' mount "nx" 0; Ny = int' mount "ny" 0 }
              Lights = lights; Boxes = boxes; Zones = zones
              RoomPaint = [||]
              Counters = { Light = counters.GetProperty("light").GetInt32(); Box = counters.GetProperty("box").GetInt32()
                           Zone = counters.GetProperty("zone").GetInt32() }
              View = view }
        validate s
        let paint = Layout.emptyRoomPaint s
        for slot in 0 .. 5 do
            tryProp e "roomPaint" |> Option.bind (fun o -> tryProp o Layout.roomFaceNames.[slot]) |> Option.iter (fun f ->
                let nu, nv = Layout.roomPaintSize s slot
                // An entry of another grid size is dropped.
                if int' f "nu" -1 = nu && int' f "nv" -1 = nv then
                    let a = Array.create (nu * nv) -1
                    let mutable i = 0
                    let mutable ok = true
                    for run in (f.GetProperty "runs").EnumerateArray() do
                        let z = if run.[0].ValueKind = JsonValueKind.String then zoneIdx (run.[0].GetString()) else -1
                        let count = run.[1].GetInt32()
                        if count < 0 || i + count > a.Length then ok <- false
                        else
                            for j in i .. i + count - 1 do a.[j] <- z
                            i <- i + count
                    if ok && i = a.Length then paint.[slot] <- a)
        { s with RoomPaint = paint }

    let private parse (json : string) (read : JsonElement -> 'T) : Result<'T, string> =
        try
            use doc = JsonDocument.Parse json
            Ok (read doc.RootElement)
        with e -> Error e.Message

    let stateOfJson (json : string) : Result<SceneState, string> = parse json readState

    // Region descriptor of the query bodies. "faces" carries the named
    // regions that span whole faces.
    let writeRegion (w : Utf8JsonWriter) (name : string) (r : Region) =
        writeObject w name (fun () ->
            match r with
            | Disc (face, c, radius) ->
                w.WriteString("kind", "disc")
                w.WriteString("face", face)
                writeV3 w "center" c
                w.WriteNumber("radius", radius)
            | ZoneRegion id ->
                w.WriteString("kind", "zone")
                w.WriteString("zone", id)
            | Deficit -> w.WriteString("kind", "deficit")
            | Faces keys ->
                w.WriteString("kind", "faces")
                writeArray w "faces" keys w.WriteStringValue)

    let readRegion (e : JsonElement) : Region =
        let text (name : string) =
            match tryProp e name with
            | Some v when v.ValueKind = JsonValueKind.String -> v.GetString()
            | _ -> bad (sprintf "The region has no field \"%s\"." name)
        match (if e.ValueKind = JsonValueKind.Object then str e "kind" "" else "") with
        | "disc" ->
            match tryProp e "center", tryProp e "radius" with
            | Some c, Some r when c.ValueKind = JsonValueKind.Array && c.GetArrayLength() = 3 && r.ValueKind = JsonValueKind.Number ->
                Disc (text "face", readV3 c, r.GetDouble())
            | _ -> bad "A disc region needs a center [x, y, z] and a radius."
        | "zone" -> ZoneRegion (text "zone")
        | "deficit" -> Deficit
        | "faces" ->
            match tryProp e "faces" with
            | Some a when a.ValueKind = JsonValueKind.Array -> Faces [| for k in a.EnumerateArray() -> k.GetString() |]
            | _ -> bad "A faces region needs the list of face keys."
        | other -> bad (sprintf "Unknown region kind \"%s\"." other)

    let writeOccluders (w : Utf8JsonWriter) (name : string) (shares : OccluderShare[]) =
        writeObjects w name shares (fun o ->
            w.WriteString("id", o.Id)
            writeNumbers w [ "shap", o.Shap; "sole", o.Sole; "joint", o.Joint ])

    let readOccluders (e : JsonElement) : OccluderShare[] =
        [| for o in e.EnumerateArray() ->
            { Id = o.GetProperty("id").GetString(); Shap = number o "shap"; Sole = number o "sole"; Joint = number o "joint" } |]

    // Fields that do not apply to the kind are null.
    let writeSuggestions (w : Utf8JsonWriter) (name : string) (list : Suggestion[] option) =
        match list with
        | None -> w.WriteNull name
        | Some list ->
            let optional (field : string) (v : 'T option) (write : 'T -> unit) =
                match v with
                | Some x ->
                    w.WritePropertyName field
                    write x
                | None -> w.WriteNull field
            writeObjects w name list (fun g ->
                w.WriteString("kind", Suggest.kindName g.Kind)
                optional "light" g.Light w.WriteStringValue
                optional "type" g.Type w.WriteStringValue
                optional "mount" g.Mount w.WriteNumberValue
                optional "box" g.Box w.WriteStringValue
                w.WriteNumber("gain", g.Gain)
                optional "gainMax" g.GainMax w.WriteNumberValue
                writeNumbers w [ "coverage", g.Coverage; "addedPower", g.AddedPower ]
                optional "sideEffect" g.SideEffect w.WriteNumberValue
                w.WriteString("text", g.Text))

    // None for null: the request did not ask for suggestions.
    let readSuggestions (e : JsonElement) : Suggestion[] option =
        if e.ValueKind <> JsonValueKind.Array then None
        else
            Some [| for o in e.EnumerateArray() ->
                    let name = o.GetProperty("kind").GetString()
                    let text (field : string) = tryProp o field |> Option.map (fun v -> v.GetString())
                    let integer (field : string) = tryProp o field |> Option.map (fun v -> v.GetInt32())
                    { Kind = (match Suggest.parseKind name with Some k -> k | None -> bad (sprintf "Unknown suggestion kind \"%s\"." name))
                      Light = text "light"; Type = text "type"; Mount = integer "mount"; Box = text "box"
                      Gain = num o "gain" 0.0; GainMax = tryProp o "gainMax" |> Option.map (fun v -> v.GetDouble())
                      Coverage = num o "coverage" 0.0; AddedPower = num o "addedPower" 0.0
                      SideEffect = integer "sideEffect"; Text = str o "text" "" } |]

    // Levels of the unlocked lights by light id, zone costs in W by zone id.
    let writeOptimize (w : Utf8JsonWriter) (s : SceneState) (r : OptResult) (zoneCosts : float[] option) =
        writeObject w null (fun () ->
            writeObject w "d" (fun () -> s.Lights |> Array.iteri (fun j x -> if not x.Locked then w.WriteNumber(x.Id, r.D.[j])))
            writeNumbers w [ "powerBefore", r.PowerBefore; "powerAfter", r.PowerAfter
                             "fulfilmentBefore", r.FulfilmentBefore; "fulfilmentAfter", r.FulfilmentAfter ]
            w.WriteNumber("unreachable", r.Unreachable)
            match zoneCosts with
            | Some costs -> writeObject w "zoneCosts" (fun () -> s.Zones |> Array.iteri (fun z zone -> w.WriteNumber(zone.Id, costs.[z])))
            | None -> w.WriteNull "zoneCosts")

    // `Result.D` is empty: the levels come by id.
    let readOptimize (e : JsonElement) : OptAnswer =
        let byId (o : JsonElement) = [ for p in o.EnumerateObject() -> p.Name, p.Value.GetDouble() ] |> Map.ofList
        { Levels = byId (e.GetProperty "d")
          Result =
            { D = [||]
              PowerBefore = number e "powerBefore"; PowerAfter = number e "powerAfter"
              FulfilmentBefore = number e "fulfilmentBefore"; FulfilmentAfter = number e "fulfilmentAfter"
              Unreachable = e.GetProperty("unreachable").GetInt32() }
          ZoneCosts = tryProp e "zoneCosts" |> Option.map byId }

    let writeSummary (w : Utf8JsonWriter) (name : string) (m : ScenarioSummary) =
        writeObject w name (fun () ->
            writeNumbers w [ "power", m.Power; "fulfilment", m.Fulfilment; "worstZone", m.WorstZone ]
            w.WriteNumber("lights", m.Lights)
            writeNumbers w [ "investment", m.Investment; "unneeded", m.Unneeded ])

    let fileToJson (f : ScenarioFile) : string =
        toText (fun w ->
            writeObject w null (fun () ->
                w.WriteNumber("version", 1)
                writeState w "current" f.Current
                writeObjects w "scenarios" f.Scenarios (fun sc ->
                    w.WriteString("id", sc.Id)
                    w.WriteString("name", sc.Name)
                    writeState w "state" sc.State
                    writeSummary w "summary" sc.Summary)
                match f.Reference with
                | Some id -> w.WriteString("reference", id)
                | None -> w.WriteNull "reference"))

    let fileOfJson (json : string) : Result<ScenarioFile, string> =
        parse json (fun e ->
            checkVersion e
            { Current = readState (e.GetProperty "current")
              Scenarios =
                [| for sc in (e.GetProperty "scenarios").EnumerateArray() ->
                    let m = sc.GetProperty "summary"
                    { Id = str sc "id" ""; Name = str sc "name" ""
                      State = readState (sc.GetProperty "state")
                      Summary = { Power = num m "power" 0.0; Fulfilment = num m "fulfilment" 0.0
                                  WorstZone = num m "worstZone" 0.0; Lights = int' m "lights" 0
                                  Investment = num m "investment" 0.0; Unneeded = num m "unneeded" 0.0 } } |]
              Reference = tryProp e "reference" |> Option.map (fun r -> r.GetString()) })
