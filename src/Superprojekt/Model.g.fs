//26fe127d-caf9-97ef-8c66-63f775f11c5c
//eb177967-6a0b-2606-f43e-32954cb03b89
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
    let _TileCams_ = FSharp.Data.Adaptive.cval(value.TileCams)
    let _TileRotation_ = FSharp.Data.Adaptive.cval(value.TileRotation)
    let _MeshOrder_ = FSharp.Data.Adaptive.cmap(value.MeshOrder)
    let _MeshNames_ = FSharp.Data.Adaptive.clist(value.MeshNames)
    let _MeshesLoaded_ = FSharp.Data.Adaptive.cset(value.MeshesLoaded)
    let _CommonCentroid_ = FSharp.Data.Adaptive.cval(value.CommonCentroid)
    let _Datasets_ = FSharp.Data.Adaptive.cval(value.Datasets)
    let _DatasetsFetched_ = FSharp.Data.Adaptive.cval(value.DatasetsFetched)
    let _ActiveDataset_ = FSharp.Data.Adaptive.cval(value.ActiveDataset)
    let _DatasetScales_ = FSharp.Data.Adaptive.cval(value.DatasetScales)
    let _DatasetCentroids_ = FSharp.Data.Adaptive.cval(value.DatasetCentroids)
    let _DatasetSensors_ = FSharp.Data.Adaptive.cval(value.DatasetSensors)
    let _GhostSilhouette_ = FSharp.Data.Adaptive.cval(value.GhostSilhouette)
    let _GhostOpacity_ = FSharp.Data.Adaptive.cval(value.GhostOpacity)
    let _ShadingStrength_ = FSharp.Data.Adaptive.cval(value.ShadingStrength)
    let _SlopeThresholdDeg_ = FSharp.Data.Adaptive.cval(value.SlopeThresholdDeg)
    let _IsoDimStrength_ = FSharp.Data.Adaptive.cval(value.IsoDimStrength)
    let _SceneBounds_ = FSharp.Data.Adaptive.cval(value.SceneBounds)
    let _MeshBounds_ = FSharp.Data.Adaptive.cval(value.MeshBounds)
    let _MeshPoses_ = FSharp.Data.Adaptive.cval(value.MeshPoses)
    let _Toast_ = FSharp.Data.Adaptive.cval(value.Toast)
    let _MeshHeatmap_ = FSharp.Data.Adaptive.cval(value.MeshHeatmap)
    let _TileIsolate_ = FSharp.Data.Adaptive.cval(value.TileIsolate)
    let _TileIsolateHover_ = FSharp.Data.Adaptive.cval(value.TileIsolateHover)
    let _ShapeThreshold_ = FSharp.Data.Adaptive.cval(value.ShapeThreshold)
    let _HiddenMeshes_ = FSharp.Data.Adaptive.cval(value.HiddenMeshes)
    let _RenderingMode_ = FSharp.Data.Adaptive.cval(value.RenderingMode)
    let _GearPopoverOpen_ = FSharp.Data.Adaptive.cval(value.GearPopoverOpen)
    let _MeshMenuOpen_ = FSharp.Data.Adaptive.cval(value.MeshMenuOpen)
    let _OutlineThreshold_ = FSharp.Data.Adaptive.cval(value.OutlineThreshold)
    let _OutlineWidthPx_ = FSharp.Data.Adaptive.cval(value.OutlineWidthPx)
    let _IsolineBands_ = FSharp.Data.Adaptive.cval(value.IsolineBands)
    let _IsolineOpacity_ = FSharp.Data.Adaptive.cval(value.IsolineOpacity)
    let _NearCutFrac_ = FSharp.Data.Adaptive.cval(value.NearCutFrac)
    let _FarCutFrac_ = FSharp.Data.Adaptive.cval(value.FarCutFrac)
    let mutable __value = value
    let __adaptive = FSharp.Data.Adaptive.AVal.custom((fun (token : FSharp.Data.Adaptive.AdaptiveToken) -> __value))
    static member Create(value : Model) = AdaptiveModel(value)
    static member Unpersist = Adaptify.Unpersist.create (fun (value : Model) -> AdaptiveModel(value)) (fun (adaptive : AdaptiveModel) (value : Model) -> adaptive.Update(value))
    member __.Update(value : Model) =
        if Microsoft.FSharp.Core.Operators.not((FSharp.Data.Adaptive.ShallowEqualityComparer<Model>.ShallowEquals(value, __value))) then
            __value <- value
            __adaptive.MarkOutdated()
            _Camera_.Update(value.Camera)
            _TileCams_.Value <- value.TileCams
            _TileRotation_.Value <- value.TileRotation
            _MeshOrder_.Value <- value.MeshOrder
            _MeshNames_.Value <- value.MeshNames
            _MeshesLoaded_.Value <- value.MeshesLoaded
            _CommonCentroid_.Value <- value.CommonCentroid
            _Datasets_.Value <- value.Datasets
            _DatasetsFetched_.Value <- value.DatasetsFetched
            _ActiveDataset_.Value <- value.ActiveDataset
            _DatasetScales_.Value <- value.DatasetScales
            _DatasetCentroids_.Value <- value.DatasetCentroids
            _DatasetSensors_.Value <- value.DatasetSensors
            _GhostSilhouette_.Value <- value.GhostSilhouette
            _GhostOpacity_.Value <- value.GhostOpacity
            _ShadingStrength_.Value <- value.ShadingStrength
            _SlopeThresholdDeg_.Value <- value.SlopeThresholdDeg
            _IsoDimStrength_.Value <- value.IsoDimStrength
            _SceneBounds_.Value <- value.SceneBounds
            _MeshBounds_.Value <- value.MeshBounds
            _MeshPoses_.Value <- value.MeshPoses
            _Toast_.Value <- value.Toast
            _MeshHeatmap_.Value <- value.MeshHeatmap
            _TileIsolate_.Value <- value.TileIsolate
            _TileIsolateHover_.Value <- value.TileIsolateHover
            _ShapeThreshold_.Value <- value.ShapeThreshold
            _HiddenMeshes_.Value <- value.HiddenMeshes
            _RenderingMode_.Value <- value.RenderingMode
            _GearPopoverOpen_.Value <- value.GearPopoverOpen
            _MeshMenuOpen_.Value <- value.MeshMenuOpen
            _OutlineThreshold_.Value <- value.OutlineThreshold
            _OutlineWidthPx_.Value <- value.OutlineWidthPx
            _IsolineBands_.Value <- value.IsolineBands
            _IsolineOpacity_.Value <- value.IsolineOpacity
            _NearCutFrac_.Value <- value.NearCutFrac
            _FarCutFrac_.Value <- value.FarCutFrac
    member __.Current = __adaptive
    member __.Camera = _Camera_
    member __.TileCams = _TileCams_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Collections.Map<Microsoft.FSharp.Core.string, TileCam>>
    member __.TileRotation = _TileRotation_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.float>
    member __.MeshOrder = _MeshOrder_ :> FSharp.Data.Adaptive.amap<Microsoft.FSharp.Core.string, Microsoft.FSharp.Core.int>
    member __.MeshNames = _MeshNames_ :> FSharp.Data.Adaptive.alist<Microsoft.FSharp.Core.string>
    member __.MeshesLoaded = _MeshesLoaded_ :> FSharp.Data.Adaptive.aset<Microsoft.FSharp.Core.string>
    member __.CommonCentroid = _CommonCentroid_ :> FSharp.Data.Adaptive.aval<Aardvark.Base.V3d>
    member __.Datasets = _Datasets_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Collections.list<Microsoft.FSharp.Core.string>>
    member __.DatasetsFetched = _DatasetsFetched_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.bool>
    member __.ActiveDataset = _ActiveDataset_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.option<Microsoft.FSharp.Core.string>>
    member __.DatasetScales = _DatasetScales_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Collections.Map<Microsoft.FSharp.Core.string, Microsoft.FSharp.Core.float>>
    member __.DatasetCentroids = _DatasetCentroids_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Collections.Map<Microsoft.FSharp.Core.string, Aardvark.Base.V3d>>
    member __.DatasetSensors = _DatasetSensors_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Collections.Map<Microsoft.FSharp.Core.string, Aardvark.Base.V3d>>
    member __.GhostSilhouette = _GhostSilhouette_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.bool>
    member __.GhostOpacity = _GhostOpacity_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.float>
    member __.ShadingStrength = _ShadingStrength_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.float>
    member __.SlopeThresholdDeg = _SlopeThresholdDeg_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.float>
    member __.IsoDimStrength = _IsoDimStrength_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.float>
    member __.SceneBounds = _SceneBounds_ :> FSharp.Data.Adaptive.aval<Aardvark.Base.Box3d>
    member __.MeshBounds = _MeshBounds_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Collections.Map<Microsoft.FSharp.Core.string, Aardvark.Base.Box3d>>
    member __.MeshPoses = _MeshPoses_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Collections.Map<Microsoft.FSharp.Core.string, Aardvark.Base.Trafo3d>>
    member __.Toast = _Toast_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.option<Microsoft.FSharp.Core.string>>
    member __.MeshHeatmap = _MeshHeatmap_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Collections.Map<Microsoft.FSharp.Core.string, HeatmapMode>>
    member __.TileIsolate = _TileIsolate_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.option<Microsoft.FSharp.Core.string>>
    member __.TileIsolateHover = _TileIsolateHover_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.option<Microsoft.FSharp.Core.string>>
    member __.ShapeThreshold = _ShapeThreshold_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.float>
    member __.HiddenMeshes = _HiddenMeshes_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Collections.Set<Microsoft.FSharp.Core.string>>
    member __.RenderingMode = _RenderingMode_ :> FSharp.Data.Adaptive.aval<RenderingMode>
    member __.GearPopoverOpen = _GearPopoverOpen_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.bool>
    member __.MeshMenuOpen = _MeshMenuOpen_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.bool>
    member __.OutlineThreshold = _OutlineThreshold_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.float>
    member __.OutlineWidthPx = _OutlineWidthPx_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.float>
    member __.IsolineBands = _IsolineBands_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.float>
    member __.IsolineOpacity = _IsolineOpacity_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.float>
    member __.NearCutFrac = _NearCutFrac_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.float>
    member __.FarCutFrac = _FarCutFrac_ :> FSharp.Data.Adaptive.aval<Microsoft.FSharp.Core.float>

