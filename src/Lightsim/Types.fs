namespace Lightsim

[<AutoOpen>]
module Constants =
    let [<Literal>] TEXEL_ROOM = 0.25
    let [<Literal>] TEXEL_FURN = 0.125
    let [<Literal>] PATCH = 1.0
    let [<Literal>] EPS = 0.0001
    let [<Literal>] R2_MIN = 0.01
    let [<Literal>] BOUNCES = 1
    let [<Literal>] MAX_OCCLUDERS = 64
    let [<Literal>] SNAP_FURN = 0.25
    let [<Literal>] LIGHT_SNAP_RADIUS = 1.0
    let [<Literal>] HOURS_PER_YEAR = 2750.0
    let [<Literal>] PRICE_PER_KWH = 0.25
    let [<Literal>] BINDING_TOL = 0.02
    let [<Literal>] TOP_N = 8
    let [<Literal>] UNDO_DEPTH = 50
    let [<Literal>] FOV = 45.0
    let [<Literal>] UNREACHABLE_KEEP = 0.9
    // Relative tolerance of "E reaches the target": the feasibility tolerance
    // of the optimizer's repair step, applied wherever E is compared with Tgt.
    let [<Literal>] MET_TOL = 1e-6

[<Struct>]
type V3 =
    { X : float; Y : float; Z : float }
    static member (+) (a : V3, b : V3) = { X = a.X + b.X; Y = a.Y + b.Y; Z = a.Z + b.Z }
    static member (-) (a : V3, b : V3) = { X = a.X - b.X; Y = a.Y - b.Y; Z = a.Z - b.Z }
    static member (*) (a : V3, s : float) = { X = a.X * s; Y = a.Y * s; Z = a.Z * s }

module V3 =
    let mk x y z : V3 = { X = x; Y = y; Z = z }
    let zero = mk 0.0 0.0 0.0
    let dot (a : V3) (b : V3) = a.X * b.X + a.Y * b.Y + a.Z * b.Z
    let length (a : V3) = sqrt (dot a a)
    let dist (a : V3) (b : V3) = length (a - b)

type Reflectance = { Ceiling : float; Walls : float; Floor : float }

type Room = { Size : V3; Reflectance : Reflectance }

type TexelSize = { Room : float; Furniture : float }

// Point (ix, iy) sits at (X0 + ix·Dx, Y0 + iy·Dy); index m = iy·Nx + ix.
type MountGrid = { X0 : float; Y0 : float; Dx : float; Dy : float; Nx : int; Ny : int }

type Light =
    { Id : string; Type : string; Mount : int
      Yaw : int      // degrees, 0 or 90
      D : float      // dimming level 0..1
      Locked : bool }

type Box =
    { Id : string; Kind : string
      X0 : float; Y0 : float      // minimum corner
      Size : V3                   // (bx, by, bz); stored because rotation swaps bx and by
      Movable : bool
      // Zone index per face (top, side_x0, side_x1, side_y0, side_y1), -1 = none.
      FaceZones : int[] }

type Zone = { Id : string; Name : string; Target : float; Color : string }

type Counters = { Light : int; Box : int; Zone : int }

type LegendKind = Continuous | Banded

type Legend =
    { Kind : LegendKind; Min : float; Max : float; Log : bool
      Breakpoints : float[]; Colormap : string }

type PowerUnit = Watt | KwhYear | EurYear

// Angles in degrees.
type Camera = { F : V3; Az : float; El : float; Dist : float }

type ViewSettings =
    { Mode : int                 // display mode V0..V10
      Unit : PowerUnit
      Exposure : float
      ReferenceLevel : float
      ShowZones : bool
      ShowMounts : bool
      BrushRadius : float
      ProbeRadius : float
      // Only the modes whose legend differs from its default.
      Legends : Map<int, Legend>
      Camera : Camera }

type SceneState =
    { Version : int
      Name : string
      Room : Room
      Texel : TexelSize
      Mount : MountGrid
      Lights : Light[]
      Boxes : Box[]
      Zones : Zone[]
      // Per room face (floor, ceiling, wall_x0, wall_x1, wall_y0, wall_y1) one
      // zone index per texel, row-major (i_v outer), -1 = none. Never mutated
      // in place: states are shared with the undo history.
      RoomPaint : int[][]
      Counters : Counters
      View : ViewSettings }

type ScenarioSummary =
    { Power : float; Fulfilment : float; WorstZone : float
      Lights : int; Investment : float; Unneeded : float }

type Scenario = { Id : string; Name : string; State : SceneState; Summary : ScenarioSummary }

type ScenarioFile = { Current : SceneState; Scenarios : Scenario[]; Reference : string option }
