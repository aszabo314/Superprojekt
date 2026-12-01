namespace Superprojekt

open FSharp.Data.Adaptive
open Aardvark.Base
open FSharp.Data.Adaptive // re-open after Aardvark.Base so HashSet resolves to the adaptive one
open Adaptify
open Aardvark.Dom

type RenderingMode =
    | Textured
    | Shaded
    | SlopeColor

module DatasetScale =
    let forMesh (scales : Map<string, float>) (meshName : string) =
        let i = meshName.IndexOf '/'
        let ds = if i >= 0 then meshName.[.. i - 1] else meshName
        Map.tryFind ds scales |> Option.defaultValue 1.0

    let active (activeDataset : string option) (scales : Map<string, float>) =
        activeDataset |> Option.bind (fun d -> Map.tryFind d scales) |> Option.defaultValue 1.0

// Load/Solved transforms are render-space; server queries work in world space and
// convert through these.
module RigidTransform =
    let worldToRender (scale : float) (cc : V3d) (worldT : Trafo3d) =
        Trafo3d.Scale(1.0 / scale)
        * Trafo3d.Translation(cc)
        * worldT
        * Trafo3d.Translation(-cc)
        * Trafo3d.Scale(scale)

    let renderToWorld (scale : float) (cc : V3d) (renderT : Trafo3d) =
        Trafo3d.Translation(-cc)
        * Trafo3d.Scale(scale)
        * renderT
        * Trafo3d.Scale(1.0 / scale)
        * Trafo3d.Translation(cc)

// One block of the canonical inspect sample stream: ONE pin's pooled error,
// always measured MOV-relative-to-REF. gid = an index into the concatenation of
// the blocks' Samples in stream order — the selected pair's pins inside the
// workspace, every established edge's pins (child vs parent) at Matrix; the
// brush addresses those gids, so both scopes read one stream shape.
type InspectBlock = {
    Mov : string
    Ref : string
    Pin : ScanPinId
    Err : Query.PairPinError
}

// One reaching-behaviour event — the workshop's primary data: WHICH surface
// an action came from (matrix / tree / rail / event), not just what
// happened. The reducer stamps the time; the session-log panel shows a tail
// and exports the whole list as JSON.
type ReachEvent = {
    At      : System.DateTime
    Source  : string
    Action  : string
    Subject : string
}

// The three-level focus rail: Matrix · Pair · Pin — each a strictly smaller
// scope of WHAT IS LOOKED AT, never a tool mode (tools stay a toolkit inside
// their level). Free navigation among enabled stops; Escape ascends one level.
type FocusLevel =
    | FocusMatrix
    | FocusPair
    | FocusPin

// User-study mode, launched by the /study URL: warm-up on the demo dataset
// first, then the proctored switch to the study dataset. Any debug-menu
// dataset change exits the mode.
type StudyPhase =
    | StudyOff
    | StudyWarmup
    | StudyLive

module StudyMode =
    [<Literal>]
    let warmupDataset = "ScanPin - UserStory"
    [<Literal>]
    let studyDataset = "study"

// Per-dataset defaults, keyed by dataset name — extend with one line each.
// A dataset switch seeds the live setting from here.
module DatasetDefaults =
    let private pinRadii = Map.ofList [ StudyMode.warmupDataset, 1.9 ]
    let pinRadius (dataset : string) =
        Map.tryFind dataset pinRadii |> Option.defaultValue 0.5

// The ONE per-mesh 2D top-down camera (Setup survey tiles AND the Pin panes —
// a mesh keeps its view across levels): Centre = the look-at point (render
// space), Radius = the eye height above it. Pan/zoom-to-cursor only — no
// orbit; absent from the map = the default bounds framing.
type TileCam = { Centre : V3d; Radius : float }

// The armed pick — the ONE picking mode (no pick without an arm; only camera
// moves are exempt): while armed, a click in ANY view (main 3D or any tile)
// places this pick and the left button no longer orbits; the ARM TARGET is
// the attribution (an ArmPoint pick raycasts its own mesh alone, ArmCentre
// raycasts both pair meshes — nearest hit lands). Disarm = a landed pick,
// Esc, or clicking the arm control again.
type ArmTarget =
    | ArmCentre
    | ArmPoint of string

// Transient hover preview of the Pin-level focus/arm buttons: what the 3D
// visibility WOULD narrow to on click (one side, or the whole pin).
type PinHover =
    | HoverSide of string
    | HoverBoth

// The scoped per-level selection: each level's choice, remembered across
// level jumps (Matrix keeps the last pair, Pair reopens the last pin);
// changing an ancestor clears its descendants. Point = the mesh side of the
// pin's correspondence point in focus (the Pin level's focus buttons): it
// narrows the 3D view to that mesh and re-frames the tiles onto the point;
// None = the whole pin (both meshes). Plain record → ONE aval.
type FocusSelection = {
    // PairCell.key order.
    Pair  : (string * string) option
    Pin   : ScanPinId option
    Point : string option
}

module FocusSelection =
    let empty : FocusSelection = { Pair = None; Pin = None; Point = None }

module FocusLevel =
    let parent = function
        | FocusPin -> FocusPair
        | FocusPair | FocusMatrix -> FocusMatrix

    // Reachability: Matrix always; Pair needs a chosen pair; Pin a chosen pin
    // or a placement transaction in flight.
    let enabled (sel : FocusSelection) (placing : bool) = function
        | FocusMatrix -> true
        | FocusPair -> sel.Pair.IsSome
        | FocusPin -> sel.Pair.IsSome && (sel.Pin.IsSome || placing)

// A per-focus-level view preference: one independent flag per rail stop
// (toggling at a level writes that level's flag alone). Plain record → ONE aval.
type LevelFlags = { AtMatrix : bool; AtPair : bool; AtPin : bool }

module LevelFlags =
    let get (f : FocusLevel) (lf : LevelFlags) =
        match f with
        | FocusMatrix -> lf.AtMatrix
        | FocusPair -> lf.AtPair
        | FocusPin -> lf.AtPin
    let set (f : FocusLevel) (v : bool) (lf : LevelFlags) =
        match f with
        | FocusMatrix -> { lf with AtMatrix = v }
        | FocusPair -> { lf with AtPair = v }
        | FocusPin -> { lf with AtPin = v }

// The ONE shown/clickable rule per focus level: Matrix shows all meshes
// (narrowed transiently by the matrix hover preview); Pair isolates the
// selected pair's two meshes; Pin narrows further to the effective focus mesh.
// The tile isolate intersects EVERY level's scope. Every consumer — render
// MeshActive, raycast candidate sets, coverage gating — goes through it.
module MeshVisibility =
    // The ONE effective (isolate, pinFocus) narrowing pair fed to `shown`: a
    // transient target — ◎-side hover > armed A/B pick > tile hover —
    // REPLACES the committed lock+point pair on BOTH components (hovering
    // another mesh while one is isolated must preview THAT mesh isolated;
    // intersecting with the stale lock would show nothing), and un-hover
    // falls back, so the committed state restores with zero bookkeeping.
    // ◉-Pin hover previews the release (no narrowing). An armed centre
    // keeps the lock but lifts the point narrowing (aiming needs both
    // meshes).
    let effectiveNarrowing (hover : PinHover option) (armed : ArmTarget option)
                           (isoHover : string option) (isoLock : string option)
                           (point : string option) =
        match hover with
        | Some (HoverSide m) -> Some m, Some m
        | Some HoverBoth -> None, None
        | None ->
            match armed with
            | Some (ArmPoint m) -> Some m, Some m
            | Some ArmCentre -> isoLock, None
            | None ->
                match isoHover with
                | Some m -> Some m, Some m
                | None -> isoLock, point

    // The brush's colour-isolation frame isolates the mesh the samples are
    // anchored to (the pair's MOV) — a DEFAULT isolate only: an explicit tile
    // lock (and through it every transient preview and the vis peek) still
    // wins, so the mode composes with the isolation state instead of overriding
    // it.
    let withBrushIsolate (brushMov : string option) (isoLock : string option) =
        match isoLock with
        | Some _ -> isoLock
        | None -> brushMov

    // `matrixScope` narrows the Matrix level to a named set (None = every
    // mesh): while the graph error map paints, only the meshes that CARRY a
    // parent-relative error stay solid — the reference root and unregistered
    // meshes drop to their outlines, since a white surface there would read as
    // "registered and fine".
    // `hidden` = the user's explicit per-mesh hide (▦ menu / camera-path
    // keys): it subtracts from every scope.
    let shown (hidden : Set<string>) (focus : FocusLevel) (selPair : (string * string) option)
              (isolate : string option) (hoverPair : (string * string) option)
              (matrixScope : Set<string> option) (pinFocus : string option) (name : string) =
        let inScope =
            match focus with
            | FocusMatrix ->
                (match hoverPair with Some (a, b) -> name = a || name = b | None -> true)
                && (match matrixScope with Some s -> Set.contains name s | None -> true)
            | FocusPair ->
                match selPair with
                | Some (a, b) -> name = a || name = b
                | None -> true
            | FocusPin ->
                match selPair with
                | Some (a, b) ->
                    (match pinFocus with
                     | Some m -> name = m
                     | None -> name = a || name = b)
                | None -> true
        inScope && (match isolate with Some m -> name = m | None -> true)
        && not (Set.contains name hidden)

    // Pin scoping mirrors mesh scoping: every pin at the Matrix survey, only
    // the selected pair's pins inside its Pair/Pin scope.
    let pinShown (focus : FocusLevel) (selPair : (string * string) option) (pair : string * string) =
        match focus with
        | FocusMatrix -> true
        | FocusPair | FocusPin -> selPair = Some pair

[<ModelType>]
type Model =
    {
        Camera         : OrbitState
        // The per-mesh 2D cameras (tiles + panes); reset on dataset switch.
        TileCams       : Map<string, TileCam>
        // The SHARED tile orientation: the world direction that reads as
        // screen-up, as a CCW angle from north-up (+Y). 0 = north-up; the
        // strip's align control matches it to the main camera's heading.
        // Reset on dataset switch.
        TileRotation   : float
        MeshOrder      : HashMap<string,int>
        MeshNames      : IndexList<string>
        MeshesLoaded   : HashSet<string>
        CommonCentroid : V3d

        Datasets         : string list
        ActiveDataset    : string option
        Study            : StudyPhase
        // The blocking confirm before the warm-up → study switch.
        StudyStartPending : bool
        DatasetScales    : Map<string, float>
        DatasetCentroids : Map<string, V3d>
        // Measured scan-station positions (*sensor.txt, absolute world) —
        // only meshes that have one; overrides the mesh-origin fallback in
        // ModelTransforms.sensorWorld.
        DatasetSensors   : Map<string, V3d>

        GhostSilhouette      : bool
        GhostOpacity         : float
        ShadingStrength      : float
        SlopeThresholdDeg    : float
        // "Isolate pins" (only the pin patches render) — an independent flag
        // per focus level (Pin defaults on, the survey levels off).
        AnchorGhostMode      : LevelFlags
        // Seeded from DatasetDefaults.pinRadius on every dataset switch.
        QuickPinRadius       : float
        // The overlap gate's world-space feather (m) — THE one overlap-area
        // definition, every scope: a spot counts as overlap when BOTH pair
        // meshes have surface within this radius (strict footprint overlap
        // alone is slightly too tight for real features). Compared live
        // against the PairProx vertex attribute.
        FeatherRadius        : float
        // How strongly the non-isolated meshes darken toward the scrim ink
        // while a tile isolation (lock or preview) is in effect.
        IsoDimStrength       : float
        // Gear multiplier on the screen-constant 3D pin-flag size AND its
        // world-metre clamp bounds (ScanPin.flagHeightRender).
        FlagScale            : float
        // Outermost metric radius of the correspondence markers' local-
        // geometry reveal (rings at ×0.2/×0.6/×1.0, cuts fade over it).
        RevealRadius         : float
        // Gear multiplier on the correspondence glyph's stroke widths (the
        // crosshair triplex + the reveal's ground lines) — texture noise is
        // dataset-dependent, so legibility needs a knob.
        MarkerWeight         : float
        // Stroke-width multiplier of the pin area ring and contact rings.
        PinLineWeight        : float

        SceneBounds    : Box3d
        MeshBounds     : Map<string, Box3d>

        // The immutable per-mesh as-loaded baseline (render-space); a mesh
        // without a composed graph pose displays this.
        LoadTransforms        : Map<string, Trafo3d>
        // The registration graph: root (★ — the pose anchor all error is
        // relative to) + committed pairwise edges. Plain record → ONE aval.
        RegGraph              : RegGraph
        // worldPose per tree mesh in RENDER space (edge transforms composed to
        // the root, conjugated through the dataset similarity) — the displayed
        // registered pose. Derived from RegGraph by the reducer (recompose on
        // any edge/root change); mirrors Edges 1:1, so empty ⇔ unregistered.
        ComposedPoses         : Map<string, Trafo3d>
        // Pairwise registerability, unordered pair key (PairCell.key) →
        // sufficient overlap. Evaluated ONCE per dataset at the as-loaded
        // baselines (registerability is intrinsic to the pair, not the poses) by
        // the lazy overlap sweep; drives the navigator's impossible/possible.
        PairOverlaps          : Map<string * string, bool>

        Toast                 : string option

        // Per-mesh intrinsic single-mesh error visualization (incidence / range /
        // shape), set from the Overview mesh list. Absent ⇒ HeatOff (textured).
        // Respected in the 3D view and the Setup survey tiles alike.
        MeshHeatmap           : Map<string, HeatmapMode>
        // Tile-strip mesh isolation (any level): the clicked lock + the
        // transient tile-hover preview (hover wins over the lock). Both are
        // wiped on any focus jump — never a persistent mode.
        TileIsolate           : string option
        TileIsolateHover      : string option
        // Matrix-cell hover: the pair whose screen-space overlap area previews
        // in 3D (per-pixel coverage test in the mesh shader). Transient — wiped
        // on cell leave, descend, tab switch and dataset switch.
        MatrixHoverPair       : (string * string) option
        // Shape-quality cutoff: fragments below it render transparent in the Shp
        // heatmap (3D + focus). 0 = show everything.
        ShapeThreshold        : float

        ScanPins              : ScanPinModel

        RenderingMode       : RenderingMode
        // The focus rail's current stop + the per-level selection it navigates.
        Focus               : FocusLevel
        Sel                 : FocusSelection
        // The reaching-behaviour session log, newest first — never trimmed
        // and deliberately kept across dataset switches (session data, not
        // dataset state); the popover shows a tail, export dumps everything.
        ReachLog            : ReachEvent list
        // The top-bar session-log popover (closed by default; arming closes it
        // with the other top-bar popovers).
        ReachLogOpen        : bool
        // The ⚙ debug menu's data-state checkpoints (browser localStorage):
        // the stored names, refreshed by the view around every store
        // operation, and the save-as name being typed.
        Checkpoints         : string list
        CheckpointName      : string
        // Crash protection: auto-save the data state to the reserved
        // "autosave" checkpoint every ~minute (debug-menu checkbox).
        AutoCkOn            : bool

        // ── In-cell error inspection (transient per cell — every cache clears
        // on nav/pin/pose changes via invalidateCellError). Sample values are
        // stored MOV-relative-to-REF (flipped at landing if the request
        // orientation differed).
        // Per-pin pairwise error at the CURRENT poses, canonical pin order.
        CellError           : (ScanPinId * Query.PairPinError)[] option
        // The same pins at the pair edge's BEFORE poses (registered pairs) —
        // the diagram's before/after diff outline.
        CellErrorBefore     : (ScanPinId * Query.PairPinError)[] option
        // MOV's per-vertex signed distance vs REF (the false-colour buffer).
        CellDist            : float32[] option
        // The same buffer at the workspace pose peek's geometry — MOV at its
        // as-loaded baseline, REF as displayed; registered pairs only (the
        // peek is guarded to them). The held peek paints this one, so the
        // colours describe the blinked pose. Lands with CellDist in ONE
        // message, so a peek never reads a half-landed flip.
        CellDistBefore      : float32[] option
        // Per subject-pair mesh, each vertex's Euclidean distance (metric m)
        // to the OTHER pair mesh at the displayed poses, in served vertex
        // order — the feathered overlap gate's test data (entries exist for
        // ONE pair at a time: the selected pair in the workspace, the
        // hovered cell's at Matrix; rides the cellErrorGen invalidation).
        PairProx            : Map<string, float32[]>
        // The GRAPH-scope error stream (Matrix): every established edge's pins,
        // child-relative-to-parent, in canonical edge×pin order — the pooled
        // union the graph histogram and its brush read. Held in BOTH states so
        // the Matrix pose peek flips the error field with the geometry:
        // After = both endpoints at their composed poses (the residual),
        // Before = both at their as-loaded baselines (the raw disagreement).
        // They land in one message, so the two are never out of step.
        GraphError          : InspectBlock[] option
        GraphErrorBefore    : InspectBlock[] option
        // The GRAPH-scope twin (Matrix): per registered CHILD mesh, its
        // per-vertex signed distance vs its PARENT — every established edge's
        // moving-side buffer at once, in the same two states. Empty ⇔ nothing
        // to paint (a zero-edge graph is legitimately blank).
        GraphDist           : Map<string, float32[]>
        GraphDistBefore     : Map<string, float32[]>
        // False-colour error map toggle (in-cell inspect tool; MOV only).
        CellMapOn           : bool
        // Diagram brush: sample gids = indices into the canonical inspect
        // sample stream of the CURRENT scope (MeshView.inspectBlocksAt),
        // capped at 12000; it clears when a jump crosses between scopes.
        BrushedSamples      : Set<int>
        // 3D-hovered brushed sample (diagram cross-highlight) + its exact
        // value from the exact-point endpoint.
        HoverSample         : int option
        HoverReadout        : (int * float) option
        // The armed pick + its cursor preview (metric world, on the armed
        // surface) — the preview renders in EVERY view at once. Both
        // transient: wiped on disarm, any focus jump, dataset switch.
        ArmedPick           : ArmTarget option
        ArmPreview          : V3d option
        // Focus/arm button hover: the transient Pin-level visibility preview.
        PinFocusHover       : PinHover option
        // Pin-row hover: the tile cameras preview-frame this pin while it
        // lasts (a click makes the framing persistent via SelectPin).
        TilePinHover        : ScanPinId option
        // ○ New pin button hover: lights the pair's feathered placement gate
        // in the main 3D (only the feathered overlap is a valid pin
        // location). Transient.
        NewPinHover         : bool
        // The Pin panel's radius disclosure: the slider stays hidden until its
        // edit is clicked. Transient — collapses on pin change and focus jump.
        PinRadiusEditOpen   : bool
        // The two spring-loaded blink-comparator keys (pair scope; hold to
        // swap, release to return; zero config):
        //   PeekVis  — the isolation flips to the pair's OTHER mesh (same spot,
        //              other epoch); derived in the shown rule, the isolate
        //              lock itself never moves. Needs a pair-mesh isolate, so
        //              it exists in the pair workspace ALONE.
        //   PeekPose — as-loaded instead of composed: the pair's MOV inside the
        //              workspace (REF static — "did registration help?"), the
        //              WHOLE graph at Matrix. Visual layer only, but the error
        //              field flips in lockstep at every scope (resident
        //              before-buffers: GraphDistBefore / CellDistBefore).
        PeekVis             : bool
        PeekPose            : bool
        // The transient loop awaiting FORCED resolution — the blocking modal is
        // the whole interaction; the committed graph stays the prior tree.
        LoopPending         : LoopPending option
        // The Pin exit-guard: leaving Pin with an incomplete pin (an in-flight
        // draft) parks the wanted destination here and raises the blocking
        // confirm-delete popup — confirm jumps (the jump rolls the draft
        // back), cancel stays. Esc and rail jumps share this one path.
        PinExitPending      : FocusLevel option
        // Pre-warning on a redundant pair: opening a cell whose meshes are
        // already connected THROUGH the tree (no direct edge) parks the pair
        // here behind a blocking confirm — registering it can only close a
        // loop. Confirm enters the pair, cancel/Esc stays at the matrix.
        PairConnectWarn     : (string * string) option
        // Re-solve cascade: (child, parent) pairs whose edges a pin-edit
        // cascade dropped (their pins survive), parent-first — each solve
        // commit drains the head; an entry that can no longer solve is
        // flagged and skipped, never silent.
        PendingResolves     : (string * string) list
        GearPopoverOpen     : bool
        // The hidden top-bar mesh menu: reference-root designation + per-mesh
        // render toggles (deliberately out of the workflow rail).
        MeshMenuOpen        : bool
        // The docked inspection toolbox's expand state (collapsed = the thin
        // header edge alone) — an independent flag per focus level (Matrix
        // defaults collapsed, the pair workspace open); survives level jumps.
        InspectOpen         : LevelFlags
        // Screenshot mode: a documentation layout (tree + tile strip hidden,
        // the histogram beside the rail, level chrome in the top bar). Layout
        // only — no workflow state changes with it.
        ScreenshotMode      : bool
        // Screenshot mode's histogram panel: shown/hidden wholesale (the
        // per-level InspectOpen collapse is not used there).
        ShotInspectOpen     : bool
        // Screenshot mode's coordinate cross (+ axis labels) and reference
        // bbox outline on/off; outside the mode both always show.
        ShotOriginOn        : bool
        ShotBoxOn           : bool
        // Screenshot mode's scale-bar target length in CSS px (the bar snaps
        // to the nice distance nearest this length).
        ScaleBarTargetPx    : float
        // Explicitly hidden meshes (the ▦ menu's eye; camera-path keys carry
        // and restore the set). Reset on dataset switch.
        HiddenMeshes        : Set<string>
        // Opacity of the meshes the playing camera path is dissolving in or
        // out right now (absent = fully shown or hidden per HiddenMeshes).
        MeshFade            : Map<string, float>
        // The pin marks / the correspondence points hidden wholesale (the ▦
        // menu; camera-path keys carry both). Drafts in placement ignore them.
        PinsHidden          : bool
        PointsHidden        : bool
        // Individually hidden pin parts: part 0 = the pin's own marks (area
        // ring, contact rings, flag, label), 1 / 2 = its point A / B.
        HiddenPins          : Set<ScanPinId * int>
        // All DOM chrome hidden (F8) — the bare 3D view for recording.
        GuiHidden           : bool
        // Recording layout (F7; set while the control window is connected):
        // the main window keeps only the pair matrix and the histogram dock,
        // the top bar is operated from the control window's mirror.
        VideoLayout         : bool
        // The top bar's ? popover (keys and actions).
        HelpOpen            : bool
        // Pair workspace: the pair renders solid only in its feathered
        // overlap area (the placement gate held on).
        OverlapOnly         : bool
        // The camera path: keyframes, the editor popover, and whether the
        // player currently owns the main camera.
        CamPath             : CamKey list
        CamPathOpen         : bool
        CamPlaying          : bool
        // Named camera paths in localStorage (the view owns the storage IO).
        PathSlots           : string list
        PathName            : string

        // Outline edge-detect threshold (depth Laplacian) + isoline band count over
        // the scene Z range + isoline alpha. Tunable from the gear menu; see
        // OutlineEdge / buildOutlineNode. Image-space outlines + isolines are always on.
        OutlineThreshold    : float
        // Silhouette/footprint line thickness (px) — the edge detect dilates by
        // sampling at ±this many texels (gear slider, per participant).
        OutlineWidthPx      : float
        IsolineBands        : float
        IsolineOpacity      : float

        // In-view near-plane slice: the cut plane sits at this fraction of the
        // eye→orbit-centre distance, ⊥ the view direction; 0 = off. Non-modal —
        // the camera stays free, a thick line marks the intersection.
        NearCutFrac         : float
        // The far twin: fragments BEYOND this fraction discard. Off sits at
        // the slider's RIGHT end (≥ 2.495) — a small fraction cuts almost
        // everything, so "off" cannot be the 0 end like the near cut.
        FarCutFrac          : float
    }

// Displayed = the pose a mesh currently shows: its composed graph pose when it
// is in the registration tree, its immutable as-loaded baseline otherwise.
// Every query and scene-graph consumer goes through these.
module ModelTransforms =
    let loadRender (model : Model) (mesh : string) =
        Map.tryFind mesh model.LoadTransforms |> Option.defaultValue Trafo3d.Identity

    let displayedRender (model : Model) (mesh : string) =
        match Map.tryFind mesh model.ComposedPoses with
        | Some t -> t
        | None -> loadRender model mesh

    let private toWorld (model : Model) (mesh : string) (renderT : Trafo3d) =
        RigidTransform.renderToWorld
            (DatasetScale.forMesh model.DatasetScales mesh) model.CommonCentroid renderT

    let displayedWorld (model : Model) (mesh : string) =
        toWorld model mesh (displayedRender model mesh)

    // The as-loaded baseline in metric world — anchor seeding and solve inputs
    // evaluate here (correspondences are baseline data, never pose followers).
    let loadWorld (model : Model) (mesh : string) =
        toWorld model mesh (loadRender model mesh)

    // Per-edge before/after pose of `mesh` (the pose query the pair peek and
    // cell diagrams read): the committed composition, with `edgeChild`'s edge
    // zeroed on EdgeBefore. Meshes outside the tree stay at their baseline.
    let edgeWorld (edgeChild : string) (side : EdgeSide) (model : Model) (mesh : string) : Trafo3d =
        match Map.tryFind mesh (RegGraph.composeEdge edgeChild side model.RegGraph) with
        | Some w -> w
        | None -> loadWorld model mesh

    // Rebuild ComposedPoses from the graph: compose the edge transforms to the
    // root in metric world (RegGraph.composeAll), conjugate each into render
    // space. Full recompute — the subtree-memoized path (composeSubtree) is for
    // the per-edge re-solve flows.
    let recomposePoses (model : Model) : Model =
        let render =
            RegGraph.composeAll model.RegGraph
            |> Map.map (fun mesh w ->
                RigidTransform.worldToRender (DatasetScale.forMesh model.DatasetScales mesh) model.CommonCentroid w)
        { model with ComposedPoses = render }

    // A mesh's sensor position, metric world at load pose: the measured
    // station (*sensor.txt) when the dataset provides one, else the mesh
    // origin, whose world coordinate is the *centroid.txt value (the
    // radial-scan pipeline centres each OPC on its scan station — but a
    // re-centred re-export loses that, e.g. Job_0791's stored mean is exactly
    // 0, so its origin is the crop mean; hence the measured override).
    let sensorWorld (model : Model) (mesh : string) =
        match Map.tryFind mesh model.DatasetSensors with
        | Some s -> s
        | None -> Map.tryFind mesh model.DatasetCentroids |> Option.defaultValue model.CommonCentroid

    // …and in render space (load pose): (world − common)·scale.
    let sensorRender (model : Model) (mesh : string) =
        ScanPin.renderCentre model.CommonCentroid (DatasetScale.forMesh model.DatasetScales mesh)
            (sensorWorld model mesh)

    // The first mesh in the list's sensor position (render space), the anchor for the
    // coordinate cross + the camera's resting target. Empty list → render origin.
    let firstSensorRender (model : Model) =
        match model.MeshNames |> IndexList.toList with
        | first :: _ -> sensorRender model first
        | [] -> V3d.Zero

module Model =
    let initial =
        {
            Camera         = OrbitState.create V3d.Zero 1.0 0.3 3.0 Button.Left Button.Middle
            TileCams       = Map.empty
            TileRotation   = 0.0
            MeshOrder      = HashMap.empty
            MeshNames      = IndexList.empty
            MeshesLoaded   = HashSet.empty
            CommonCentroid = V3d.Zero
            Datasets         = []
            ActiveDataset    = None
            Study            = StudyOff
            StudyStartPending = false
            DatasetScales    = Map.ofList ["SETSM_glacier", 0.01]
            DatasetCentroids = Map.empty
            DatasetSensors   = Map.empty
            GhostSilhouette     = true
            GhostOpacity        = 0.12
            ShadingStrength     = 0.15
            SlopeThresholdDeg   = 15.0
            AnchorGhostMode     = { AtMatrix = false; AtPair = false; AtPin = true }
            QuickPinRadius      = 0.5
            FeatherRadius       = 1.0
            IsoDimStrength      = 0.65
            FlagScale           = 1.0
            RevealRadius        = 0.5
            MarkerWeight        = 1.0
            PinLineWeight       = 2.0
            SceneBounds    = Box3d.Invalid
            MeshBounds     = Map.empty
            LoadTransforms        = Map.empty
            RegGraph              = RegGraph.empty
            ComposedPoses         = Map.empty
            PairOverlaps          = Map.empty
            Toast                 = None
            MeshHeatmap           = Map.empty
            TileIsolate           = None
            TileIsolateHover      = None
            MatrixHoverPair       = None
            ShapeThreshold        = 0.0
            ScanPins              = ScanPinModel.initial
            RenderingMode       = Textured
            Focus               = FocusMatrix
            Sel                 = FocusSelection.empty
            ReachLog            = []
            ReachLogOpen        = false
            Checkpoints         = []
            CheckpointName      = ""
            AutoCkOn            = true
            CellError           = None
            CellErrorBefore     = None
            CellDist            = None
            CellDistBefore      = None
            PairProx            = Map.empty
            GraphError          = None
            GraphErrorBefore    = None
            GraphDist           = Map.empty
            GraphDistBefore     = Map.empty
            CellMapOn           = false
            BrushedSamples      = Set.empty
            HoverSample         = None
            HoverReadout        = None
            ArmedPick           = None
            ArmPreview          = None
            PinFocusHover       = None
            TilePinHover        = None
            NewPinHover         = false
            PinRadiusEditOpen   = false
            PeekVis             = false
            PeekPose            = false
            LoopPending         = None
            PinExitPending      = None
            PairConnectWarn     = None
            PendingResolves     = []
            GearPopoverOpen     = false
            MeshMenuOpen        = false
            InspectOpen         = { AtMatrix = false; AtPair = true; AtPin = true }
            ScreenshotMode      = false
            ShotInspectOpen     = true
            ShotOriginOn        = true
            ShotBoxOn           = true
            ScaleBarTargetPx    = 100.0
            HiddenMeshes        = Set.empty
            MeshFade            = Map.empty
            PinsHidden          = false
            PointsHidden        = false
            HiddenPins          = Set.empty
            GuiHidden           = false
            VideoLayout         = false
            HelpOpen            = false
            OverlapOnly         = false
            CamPath             = []
            CamPathOpen         = false
            CamPlaying          = false
            PathSlots           = []
            PathName            = ""
            OutlineThreshold    = 0.004
            OutlineWidthPx      = 3.0
            IsolineBands        = 700.0
            IsolineOpacity      = 0.45
            NearCutFrac         = 0.0
            FarCutFrac          = 2.5
        }
