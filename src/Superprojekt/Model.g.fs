//60ea2940-d77e-96e7-c26e-6498c7be0760
//46b987d7-6852-ab90-b959-ad0c2bbe0b92
#nowarn "49" // upper case patterns
#nowarn "66" // upcast is unncecessary
#nowarn "1337" // internal types
#nowarn "1182" // value is unused
namespace rec Superprojekt

open System
open FSharp.Data.Adaptive
open Adaptify
open Superprojekt
[<System.Diagnostics.CodeAnalysis.SuppressMessage("NameConventions", "*")>]
type AdaptiveModel(value : Model) =
    let _Camera_ = AdaptiveOrbitState(value.Camera)
    let _Toast_ = FSharp.Data.Adaptive.cval(value.Toast)
    let _Scene_ = FSharp.Data.Adaptive.cval(value.Scene)
    let _ViewSettings_ = FSharp.Data.Adaptive.cval(value.ViewSettings)
    let _Legend_ = FSharp.Data.Adaptive.cval(value.Legend)
    let _Reflectance_ = FSharp.Data.Adaptive.cval(value.Reflectance)
    let _Zones_ = Adaptify.ChangeableValueCustomEquality(value.Zones, (fun (va : (Lightsim.Zone)[]) (vb : (Lightsim.Zone)[]) -> FSharp.Data.Adaptive.ShallowEqualityComparer<(Lightsim.Zone)[]>.ShallowEquals(va, vb)))
    let _Busy_ = FSharp.Data.Adaptive.cval(value.Busy)
    let _Hover_ = FSharp.Data.Adaptive.cval(value.Hover)
    let _CanUndo_ = FSharp.Data.Adaptive.cval(value.CanUndo)
    let _CanRedo_ = FSharp.Data.Adaptive.cval(value.CanRedo)
    let _Tool_ = FSharp.Data.Adaptive.cval(value.Tool)
    let _ActiveLightType_ = FSharp.Data.Adaptive.cval(value.ActiveLightType)
    let _ActiveBoxKind_ = FSharp.Data.Adaptive.cval(value.ActiveBoxKind)
    let _ActiveZone_ = FSharp.Data.Adaptive.cval(value.ActiveZone)
    let _ZoneForm_ = FSharp.Data.Adaptive.cval(value.ZoneForm)
    let _ZoneFormRev_ = FSharp.Data.Adaptive.cval(value.ZoneFormRev)
    let _Selection_ = FSharp.Data.Adaptive.cval(value.Selection)
    let _RightTab_ = FSharp.Data.Adaptive.cval(value.RightTab)
    let _Props_ = FSharp.Data.Adaptive.cval(value.Props)
    let _ExplainVM_ = FSharp.Data.Adaptive.cval(value.ExplainVM)
    let _PreviewVM_ = FSharp.Data.Adaptive.cval(value.PreviewVM)
    let _SuggestVM_ = FSharp.Data.Adaptive.cval(value.SuggestVM)
    let _ScenarioVM_ = FSharp.Data.Adaptive.cval(value.ScenarioVM)
    let _ScenarioRows_ = FSharp.Data.Adaptive.cval(value.ScenarioRows)
    let _ScenarioHighlight_ = FSharp.Data.Adaptive.cval(value.ScenarioHighlight)
    let _FileDialog_ = FSharp.Data.Adaptive.cval(value.FileDialog)
    let _HelpOpen_ = FSharp.Data.Adaptive.cval(value.HelpOpen)
    let _SelfTestText_ = FSharp.Data.Adaptive.cval(value.SelfTestText)
    let _LogFile_ = FSharp.Data.Adaptive.cval(value.LogFile)
    let _CostVM_ = FSharp.Data.Adaptive.cval(value.CostVM)
    let _CostZoneRows_ = FSharp.Data.Adaptive.cval(value.CostZoneRows)
    let _CostLightRows_ = FSharp.Data.Adaptive.cval(value.CostLightRows)
    let _SuggestRows1_ = FSharp.Data.Adaptive.cval(value.SuggestRows1)
    let _SuggestRows2_ = FSharp.Data.Adaptive.cval(value.SuggestRows2)
    let _OptLine_ = FSharp.Data.Adaptive.cval(value.OptLine)
    let _Optimizing_ = FSharp.Data.Adaptive.cval(value.Optimizing)
    let _SurfaceGeo_ = FSharp.Data.Adaptive.cval(value.SurfaceGeo)
    let _SurfaceTexels_ = Adaptify.ChangeableValueCustomEquality(value.SurfaceTexels, (fun (va : (Microsoft.FSharp.Core.float32)[]) (vb : (Microsoft.FSharp.Core.float32)[]) -> FSharp.Data.Adaptive.ShallowEqualityComparer<(Microsoft.FSharp.Core.float32)[]>.ShallowEquals(va, vb)))
    let _SurfaceFaces_ = Adaptify.ChangeableValueCustomEquality(value.SurfaceFaces, (fun (va : (Microsoft.FSharp.Core.float32)[]) (vb : (Microsoft.FSharp.Core.float32)[]) -> FSharp.Data.Adaptive.ShallowEqualityComparer<(Microsoft.FSharp.Core.float32)[]>.ShallowEquals(va, vb)))
    let _SurfaceStyle_ = FSharp.Data.Adaptive.cval(value.SurfaceStyle)
    let _MarkerGeo_ = FSharp.Data.Adaptive.cval(value.MarkerGeo)
    let _EdgeLines_ = Adaptify.ChangeableValueCustomEquality(value.EdgeLines, (fun (va : ((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]) (vb : ((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]) -> FSharp.Data.Adaptive.ShallowEqualityComparer<((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]>.ShallowEquals(va, vb)))
    let _MarkerLines_ = Adaptify.ChangeableValueCustomEquality(value.MarkerLines, (fun (va : ((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]) (vb : ((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]) -> FSharp.Data.Adaptive.ShallowEqualityComparer<((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]>.ShallowEquals(va, vb)))
    let _MountLines_ = Adaptify.ChangeableValueCustomEquality(value.MountLines, (fun (va : ((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]) (vb : ((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]) -> FSharp.Data.Adaptive.ShallowEqualityComparer<((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]>.ShallowEquals(va, vb)))
    let _OverlayLines_ = Adaptify.ChangeableValueCustomEquality(value.OverlayLines, (fun (va : ((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]) (vb : ((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]) -> FSharp.Data.Adaptive.ShallowEqualityComparer<((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]>.ShallowEquals(va, vb)))
    let _OverlayCores_ = Adaptify.ChangeableValueCustomEquality(value.OverlayCores, (fun (va : ((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]) (vb : ((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]) -> FSharp.Data.Adaptive.ShallowEqualityComparer<((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]>.ShallowEquals(va, vb)))
    let _StatusVM_ = FSharp.Data.Adaptive.cval(value.StatusVM)
    let _RecomputeMs_ = FSharp.Data.Adaptive.cval(value.RecomputeMs)
    let _LegendEditorOpen_ = FSharp.Data.Adaptive.cval(value.LegendEditorOpen)
    let _LegendRev_ = FSharp.Data.Adaptive.cval(value.LegendRev)
    let _Bench_ = FSharp.Data.Adaptive.cval(value.Bench)
    let mutable __value = value
    let __adaptive = FSharp.Data.Adaptive.AVal.custom((fun (token : FSharp.Data.Adaptive.AdaptiveToken) -> __value))
    static member Create(value : Model) = AdaptiveModel(value)
    static member Unpersist = Adaptify.Unpersist.create (fun (value : Model) -> AdaptiveModel(value)) (fun (adaptive : AdaptiveModel) (value : Model) -> adaptive.Update(value))
    member __.Update(value : Model) =
        if Microsoft.FSharp.Core.Operators.not((FSharp.Data.Adaptive.ShallowEqualityComparer<Model>.ShallowEquals(value, __value))) then
            __value <- value
            __adaptive.MarkOutdated()
            _Camera_.Update(value.Camera)
            _Toast_.Value <- value.Toast
            _Scene_.Value <- value.Scene
            _ViewSettings_.Value <- value.ViewSettings
            _Legend_.Value <- value.Legend
            _Reflectance_.Value <- value.Reflectance
            _Zones_.Value <- value.Zones
            _Busy_.Value <- value.Busy
            _Hover_.Value <- value.Hover
            _CanUndo_.Value <- value.CanUndo
            _CanRedo_.Value <- value.CanRedo
            _Tool_.Value <- value.Tool
            _ActiveLightType_.Value <- value.ActiveLightType
            _ActiveBoxKind_.Value <- value.ActiveBoxKind
            _ActiveZone_.Value <- value.ActiveZone
            _ZoneForm_.Value <- value.ZoneForm
            _ZoneFormRev_.Value <- value.ZoneFormRev
            _Selection_.Value <- value.Selection
            _RightTab_.Value <- value.RightTab
            _Props_.Value <- value.Props
            _ExplainVM_.Value <- value.ExplainVM
            _PreviewVM_.Value <- value.PreviewVM
            _SuggestVM_.Value <- value.SuggestVM
            _ScenarioVM_.Value <- value.ScenarioVM
            _ScenarioRows_.Value <- value.ScenarioRows
            _ScenarioHighlight_.Value <- value.ScenarioHighlight
            _FileDialog_.Value <- value.FileDialog
            _HelpOpen_.Value <- value.HelpOpen
            _SelfTestText_.Value <- value.SelfTestText
            _LogFile_.Value <- value.LogFile
            _CostVM_.Value <- value.CostVM
            _CostZoneRows_.Value <- value.CostZoneRows
            _CostLightRows_.Value <- value.CostLightRows
            _SuggestRows1_.Value <- value.SuggestRows1
            _SuggestRows2_.Value <- value.SuggestRows2
            _OptLine_.Value <- value.OptLine
            _Optimizing_.Value <- value.Optimizing
            _SurfaceGeo_.Value <- value.SurfaceGeo
            _SurfaceTexels_.Value <- value.SurfaceTexels
            _SurfaceFaces_.Value <- value.SurfaceFaces
            _SurfaceStyle_.Value <- value.SurfaceStyle
            _MarkerGeo_.Value <- value.MarkerGeo
            _EdgeLines_.Value <- value.EdgeLines
            _MarkerLines_.Value <- value.MarkerLines
            _MountLines_.Value <- value.MountLines
            _OverlayLines_.Value <- value.OverlayLines
            _OverlayCores_.Value <- value.OverlayCores
            _StatusVM_.Value <- value.StatusVM
            _RecomputeMs_.Value <- value.RecomputeMs
            _LegendEditorOpen_.Value <- value.LegendEditorOpen
            _LegendRev_.Value <- value.LegendRev
            _Bench_.Value <- value.Bench
            ()
    member __.Current = __adaptive
    member __.Camera = _Camera_
    member __.Toast = _Toast_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.option<Microsoft.FSharp.Core.string>>
    member __.Scene = _Scene_ :> FSharp.Data.Adaptive.aval<Lightsim.SceneState>
    member __.ViewSettings = _ViewSettings_ :> FSharp.Data.Adaptive.aval<Lightsim.ViewSettings>
    member __.Legend = _Legend_ :> FSharp.Data.Adaptive.aval<Lightsim.LegendInfo>
    member __.Reflectance = _Reflectance_ :> FSharp.Data.Adaptive.aval<Lightsim.Reflectance>
    member __.Zones = _Zones_ :> FSharp.Data.Adaptive.aval<(Lightsim.Zone)[]>
    member __.Sim = __value.Sim
    member __.ColLights = __value.ColLights
    member __.Busy = _Busy_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.bool>
    member __.Hover = _Hover_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.option<Lightsim.HoverVM>>
    member __.History = __value.History
    member __.CanUndo = _CanUndo_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.bool>
    member __.CanRedo = _CanRedo_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.bool>
    member __.Pending = __value.Pending
    member __.Tool = _Tool_ :> FSharp.Data.Adaptive.aval<Tool>
    member __.ActiveLightType = _ActiveLightType_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.string>
    member __.ActiveBoxKind = _ActiveBoxKind_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.string>
    member __.ActiveZone = _ActiveZone_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.option<Microsoft.FSharp.Core.string>>
    member __.ZoneForm = _ZoneForm_ :> FSharp.Data.Adaptive.aval<ZoneForm>
    member __.ZoneFormRev = _ZoneFormRev_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.int>
    member __.Selection = _Selection_ :> FSharp.Data.Adaptive.aval<Selection>
    member __.Ghost = __value.Ghost
    member __.RightTab = _RightTab_ :> FSharp.Data.Adaptive.aval<RightTab>
    member __.Props = _Props_ :> FSharp.Data.Adaptive.aval<PropsVM>
    member __.Region = __value.Region
    member __.RegionDrag = __value.RegionDrag
    member __.ExplainVM = _ExplainVM_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.option<Lightsim.ExplainVM>>
    member __.ExplainOcc = __value.ExplainOcc
    member __.LinkHover = __value.LinkHover
    member __.JointMap = __value.JointMap
    member __.Preview = __value.Preview
    member __.PreviewVM = _PreviewVM_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.option<PreviewVM>>
    member __.SuggestList1 = __value.SuggestList1
    member __.SuggestList2 = __value.SuggestList2
    member __.SuggestVM = _SuggestVM_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.option<Lightsim.SuggestVM>>
    member __.Scenarios = __value.Scenarios
    member __.ScenarioCounter = __value.ScenarioCounter
    member __.ReferenceId = __value.ReferenceId
    member __.ReferenceE = __value.ReferenceE
    member __.ScenarioVM = _ScenarioVM_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.option<Lightsim.ScenarioVM>>
    member __.ScenarioRows = _ScenarioRows_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.int>
    member __.ScenarioHighlight = _ScenarioHighlight_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.option<Microsoft.FSharp.Core.string>>
    member __.FileDialog = _FileDialog_ :> FSharp.Data.Adaptive.aval<FileDialog>
    member __.HelpOpen = _HelpOpen_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.bool>
    member __.SelfTestText = _SelfTestText_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.string>
    member __.LogFile = _LogFile_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.string>
    member __.CostVM = _CostVM_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.option<Lightsim.CostVM>>
    member __.CostZoneRows = _CostZoneRows_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.int>
    member __.CostLightRows = _CostLightRows_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.int>
    member __.SuggestRows1 = _SuggestRows1_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.int>
    member __.SuggestRows2 = _SuggestRows2_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.int>
    member __.ZoneCosts = __value.ZoneCosts
    member __.OptResult = __value.OptResult
    member __.OptLine = _OptLine_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.string>
    member __.Optimizing = _Optimizing_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.bool>
    member __.SurfaceGeo = _SurfaceGeo_ :> FSharp.Data.Adaptive.aval<SurfaceGeo>
    member __.SurfaceTexels = _SurfaceTexels_ :> FSharp.Data.Adaptive.aval<(Microsoft.FSharp.Core.float32)[]>
    member __.SurfaceFaces = _SurfaceFaces_ :> FSharp.Data.Adaptive.aval<(Microsoft.FSharp.Core.float32)[]>
    member __.SurfaceStyle = _SurfaceStyle_ :> FSharp.Data.Adaptive.aval<Lightsim.SurfaceStyle>
    member __.MarkerGeo = _MarkerGeo_ :> FSharp.Data.Adaptive.aval<MarkerGeo>
    member __.EdgeLines = _EdgeLines_ :> FSharp.Data.Adaptive.aval<((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]>
    member __.MarkerLines = _MarkerLines_ :> FSharp.Data.Adaptive.aval<((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]>
    member __.MountLines = _MountLines_ :> FSharp.Data.Adaptive.aval<((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]>
    member __.OverlayLines = _OverlayLines_ :> FSharp.Data.Adaptive.aval<((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]>
    member __.OverlayCores = _OverlayCores_ :> FSharp.Data.Adaptive.aval<((Aardvark.Base.V3d * Aardvark.Base.V3d * Aardvark.Base.V4d * Microsoft.FSharp.Core.float))[]>
    member __.StatusVM = _StatusVM_ :> FSharp.Data.Adaptive.aval<Lightsim.StatusVM>
    member __.RecomputeMs = _RecomputeMs_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.float>
    member __.LegendEditorOpen = _LegendEditorOpen_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.bool>
    member __.LegendRev = _LegendRev_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.int>
    member __.Bench = _Bench_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.option<(Microsoft.FSharp.Core.string * Microsoft.FSharp.Core.string)>>
    member __.GeoKey = __value.GeoKey
    member __.SimGeoKey = __value.SimGeoKey
    member __.Derived = __value.Derived
    member __.HoverTarget = __value.HoverTarget

