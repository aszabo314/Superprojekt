namespace Superprojekt

open Aardvark.Base
open Aardvark.Rendering
open FSharp.Data.Adaptive
open Aardvark.Dom
open Lightsim

module GuiOverlays =

    let private formatMeters (m : float) =
        if m >= 1000.0 then sprintf "%g km" (m / 1000.0)
        elif m >= 1.0 then sprintf "%g m" m
        else sprintf "%g cm" (m * 100.0)


    let private niceRoundDistance (d : float) =
        if d <= 0.0 || System.Double.IsNaN d || System.Double.IsInfinity d then 1.0
        else
            let steps = [| 0.1; 0.2; 0.5; 1.0; 2.0; 5.0; 10.0; 20.0; 50.0; 100.0; 200.0; 500.0; 1000.0 |]
            let mag = 10.0 ** floor (log10 d)
            let norm = d / mag
            let picked =
                if norm < 0.15 then 0.1
                elif norm < 0.35 then 0.2
                elif norm < 0.75 then 0.5
                elif norm < 1.5 then 1.0
                elif norm < 3.5 then 2.0
                elif norm < 7.5 then 5.0
                else 10.0
            let v = picked * mag
            steps |> Array.minBy (fun s -> abs (log (s / v)))


    let toast (model : AdaptiveModel) =
        div {
            Class "app-toast"
            Primitives.showWhen (model.Toast |> AVal.map Option.isSome)
            model.Toast |> AVal.map (Option.defaultValue "")
        }

    let scaleBar (model : AdaptiveModel) (viewportSize : aval<V2i>) (fovYDeg : float) =
        let targetPx = 100.0
        let barInfo =
            AVal.custom (fun t ->
                let radius = model.Camera.radius.GetValue t
                let vp = viewportSize.GetValue t
                let h = max 1 vp.Y
                let metersPerPixel = 2.0 * tan (fovYDeg * 0.5 * Constant.RadiansPerDegree) * radius / float h
                let nice = niceRoundDistance (targetPx * metersPerPixel)
                let px = nice / metersPerPixel
                let px = if System.Double.IsNaN px || System.Double.IsInfinity px then targetPx else max 10.0 (min (max 400.0 (2.0 * targetPx)) px)
                px, formatMeters nice)
        let barPx = barInfo |> AVal.map fst
        let barLabel = barInfo |> AVal.map snd
        div {
            Class "scale-bar"
            div {
                Class "sb-bar"
                barPx |> AVal.map (fun px -> Some (Style [Width (sprintf "%.0fpx" px)]))
                span { Class "sb-cap sb-cap-l" }
                span { Class "sb-line" }
                span { Class "sb-cap sb-cap-r" }
            }
            div { Class "sb-label"; barLabel }
        }

    let legendJson (l : LegendInfo) : string =
        Json.toText (fun w ->
            w.WriteStartObject()
            w.WriteString("title", l.Title)
            w.WriteString("unit", l.Unit)
            w.WriteBoolean("editable", l.Editable)
            w.WriteStartArray "stops"
            for (o, c) in l.Stops do
                w.WriteStartObject()
                w.WriteNumber("o", o)
                w.WriteString("c", c)
                w.WriteEndObject()
            w.WriteEndArray()
            w.WriteStartArray "ticks"
            for (p, label) in l.Ticks do
                w.WriteStartObject()
                w.WriteNumber("p", p)
                w.WriteString("l", label)
                w.WriteEndObject()
            w.WriteEndArray()
            w.WriteStartArray "classes"
            for (label, c) in l.Classes do
                w.WriteStartObject()
                w.WriteString("l", label)
                w.WriteString("c", c)
                w.WriteEndObject()
            w.WriteEndArray()
            w.WriteEndObject())

    // Legend of the display mode. `json` = { title, unit, editable, stops: [{o,c}],
    // ticks: [{p,l}], classes: [{l,c}] }; a banded bar passes two equal stops per band.
    let colorLegend (visible : aval<bool>) (json : aval<string>) (onClick : unit -> unit) =
        div {
            Class "color-legend"
            Primitives.showWhen visible
            Dom.OnClick(fun _ -> onClick ())
            div {
                Class "cl-body"
                json |> AVal.map (fun json -> Some (Attribute("data-legend", json)))
                Primitives.observedRender "data-legend" "{}" [
                    "  if(!d.title) return;"
                    "  el.setAttribute('data-editable', d.editable ? '1' : '0');"
                    "  var tt = document.createElement('div'); tt.className = 'cl-title';"
                    "  tt.textContent = d.title + (d.unit ? ' [' + d.unit + ']' : ''); el.appendChild(tt);"
                    "  if(d.classes && d.classes.length){"
                    "    d.classes.forEach(function(c){"
                    "      var row = document.createElement('div'); row.className = 'cl-class';"
                    "      var sw = document.createElement('span'); sw.className = 'cl-swatch'; sw.style.background = c.c;"
                    "      var lb = document.createElement('span'); lb.textContent = c.l;"
                    "      row.appendChild(sw); row.appendChild(lb); el.appendChild(row);"
                    "    });"
                    "    return;"
                    "  }"
                    "  if(!d.stops || !d.stops.length) return;"
                    "  var W = 340, BH = 12, H = 31, PAD = 16;"
                    "  var svg = document.createElementNS(ns, 'svg');"
                    "  svg.setAttribute('width', W); svg.setAttribute('height', H);"
                    "  svg.setAttribute('viewBox', '0 0 ' + W + ' ' + H);"
                    "  var bw = W - 2 * PAD;"
                    "  var gid = 'clg' + Math.floor(Math.random() * 1e9);"
                    "  var defs = document.createElementNS(ns, 'defs');"
                    "  var gr = document.createElementNS(ns, 'linearGradient');"
                    "  gr.setAttribute('id', gid);"
                    "  d.stops.forEach(function(s){"
                    "    var st = document.createElementNS(ns, 'stop');"
                    "    st.setAttribute('offset', (100 * s.o) + '%');"
                    "    st.setAttribute('stop-color', s.c);"
                    "    gr.appendChild(st);"
                    "  });"
                    "  defs.appendChild(gr); svg.appendChild(defs);"
                    "  var bar = document.createElementNS(ns, 'rect');"
                    "  bar.setAttribute('x', PAD); bar.setAttribute('y', 2);"
                    "  bar.setAttribute('width', bw); bar.setAttribute('height', BH);"
                    "  bar.setAttribute('fill', 'url(#' + gid + ')');"
                    "  bar.setAttribute('stroke', '#94a3b8'); bar.setAttribute('stroke-width', '0.5');"
                    "  svg.appendChild(bar);"
                    "  (d.ticks || []).forEach(function(tk){"
                    "    var x = PAD + tk.p * bw;"
                    "    var ln = document.createElementNS(ns, 'line');"
                    "    ln.setAttribute('x1', x); ln.setAttribute('y1', 2);"
                    "    ln.setAttribute('x2', x); ln.setAttribute('y2', BH + 5);"
                    "    ln.setAttribute('stroke', '#475569'); ln.setAttribute('stroke-width', '1');"
                    "    svg.appendChild(ln);"
                    "    var tx = document.createElementNS(ns, 'text');"
                    "    tx.setAttribute('x', x); tx.setAttribute('y', 28);"
                    "    tx.setAttribute('fill', '#0f172a'); tx.setAttribute('font-size', '10');"
                    "    tx.setAttribute('text-anchor', 'middle'); tx.textContent = tk.l;"
                    "    svg.appendChild(tx);"
                    "  });"
                    "  el.appendChild(svg);"
                ]
            }
        }

    let legendEditor (env : Env<Message>) (model : AdaptiveModel) =
        let legend = model.ViewSettings |> AVal.map (fun v -> Display.legendOfView v v.Mode)
        let field (f : Legend -> 'a) (fallback : 'a) =
            legend |> AVal.map (fun l -> match l with Some l -> f l | None -> fallback)
        let change (f : Legend -> Legend) =
            let v = AVal.force model.ViewSettings
            match Display.legendOfView v v.Mode with
            | Some l -> env.Emit [SetLegend(v.Mode, f l)]
            | None -> ()
        let number (apply : float -> Legend -> Legend) (text : string) =
            match Primitives.parseFloat text with
            | Some x -> change (apply x)
            | None -> env.Emit [RejectLegendInput]
        let breakpoints (text : string) =
            let parts =
                text.Split([| ','; ';' |], System.StringSplitOptions.RemoveEmptyEntries)
                |> Array.map (fun p -> Primitives.parseFloat (p.Trim()))
            if parts.Length >= 2 && Array.forall Option.isSome parts then
                let b = Array.map Option.get parts
                change (fun l -> { l with Breakpoints = b; Min = b.[0]; Max = b.[b.Length - 1] })
            else env.Emit [RejectLegendInput]
        let fmt (x : float) = x.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
        let isContinuous = field (fun l -> l.Kind = Continuous) true
        let isBanded = isContinuous |> AVal.map not
        let visible = (model.LegendEditorOpen, legend) ||> AVal.map2 (fun o l -> o && l.IsSome)
        let title = model.Legend |> AVal.map (fun l -> "Legend · " + l.Title)
        let minText = field (fun l -> fmt l.Min) ""
        let maxText = field (fun l -> fmt l.Max) ""
        let isLog = field (fun l -> l.Log) false
        let breakText = field (fun l -> l.Breakpoints |> Array.map fmt |> String.concat ", ") ""
        let colormaps =
            [ for (name, _) in Catalog.colormaps ->
                name, field (fun l -> l.Colormap = name) false, (fun () -> change (fun l -> { l with Colormap = name })) ]
        div {
            Class "legend-editor"
            Primitives.showWhen visible
            div {
                Class "le-head"
                span { title }
                button { Class "le-close"; Dom.OnClick(fun _ -> env.Emit [SetLegendEditor false]); "×" }
            }
            div {
                Class "le-row"
                span { Class "is-label"; "Kind" }
                Primitives.compactButtonBar [
                    "Continuous", isContinuous, (fun () -> change (Display.withKind Continuous))
                    "Banded", isBanded, (fun () -> change (Display.withKind Banded))
                ]
            }
            div {
                Primitives.showWhen isContinuous
                Primitives.textField "Min" minText model.LegendRev (number (fun x l -> { l with Min = x }))
                Primitives.textField "Max" maxText model.LegendRev (number (fun x l -> { l with Max = x }))
                Primitives.compactToggle "Logarithmic" isLog (fun () -> change (fun l -> { l with Log = not l.Log }))
            }
            div {
                Primitives.showWhen isBanded
                Primitives.textField "Breakpoints" breakText model.LegendRev breakpoints
            }
            div {
                Class "le-row"
                span { Class "is-label"; "Colours" }
                Primitives.compactButtonBar colormaps
            }
            div {
                Class "le-row"
                button {
                    Class "tb-btn"
                    Dom.OnClick(fun _ -> env.Emit [ResetLegend (AVal.force model.ViewSettings).Mode])
                    "Reset"
                }
            }
        }

    // The position follows the pointer in the DOM; the model only knows what is hovered.
    let hoverReadout (model : AdaptiveModel) =
        let title = model.Hover |> AVal.map (fun h -> match h with Some h -> h.Title | None -> "")
        let lines =
            model.Hover
            |> AVal.map (fun h -> match h with Some h -> IndexList.ofArray h.Lines | None -> IndexList.empty)
            |> AList.ofAVal
        div {
            Class "hover-readout"
            Primitives.showWhen (model.Hover |> AVal.map Option.isSome)
            OnBoot [
                "(function(){ var el = __THIS__;"
                "document.addEventListener('pointermove', function(e){"
                "  var x = e.clientX + 16, y = e.clientY + 18;"
                "  var view = document.querySelector('.render-control');"
                "  var r = view ? view.getBoundingClientRect() : { right: window.innerWidth, bottom: window.innerHeight };"
                "  if(x + 270 > r.right) x = e.clientX - 270;"
                "  if(y + 140 > r.bottom) y = e.clientY - 140;"
                "  el.style.left = x + 'px'; el.style.top = y + 'px';"
                "}, true);"
                "})();"
            ]
            div { Class "hr-title"; title }
            lines |> AList.map (fun (k, v) ->
                div {
                    Class "hr-line"
                    span { Class "hr-key"; k }
                    span { v }
                })
        }

    let previewBanner (model : AdaptiveModel) =
        div {
            Attribute("id", "preview-banner")
            Class "preview-banner"
            Primitives.showWhen (model.PreviewVM |> AVal.map Option.isSome)
            model.PreviewVM |> AVal.map (function
                | Some p when p.Ready -> "Preview: " + p.Label
                | Some p -> "Preview: " + p.Label + " (computing)"
                | None -> "")
        }

    let fileDialog (env : Env<Message>) (model : AdaptiveModel) =
        let dialog = model.FileDialog
        let saving = dialog |> AVal.map (function SaveDialog _ -> true | _ -> false)
        let loading = dialog |> AVal.map (function LoadDialog _ -> true | _ -> false)
        let files =
            dialog
            |> AVal.map (function LoadDialog (Some f) -> IndexList.ofArray f | _ -> IndexList.empty)
            |> AList.ofAVal
            |> AList.map (fun name ->
                button {
                    Class "tb-btn dlg-file"
                    Dom.OnClick(fun _ -> env.Emit [LoadFile name])
                    name
                })
        let listNote =
            dialog |> AVal.map (function
                | LoadDialog None -> "loading"
                | LoadDialog (Some f) when f.Length = 0 -> "No stored files."
                | _ -> "")
        div {
            Attribute("id", "file-dialog")
            Class "dlg"
            Primitives.showWhen (dialog |> AVal.map (fun d -> d <> NoFileDialog))
            div {
                Primitives.showWhen saving
                div { Class "rp-head"; "Save" }
                Primitives.textField "Name" (dialog |> AVal.map (function SaveDialog n -> n | _ -> "")) model.LegendRev (fun text ->
                    env.Emit [SetSaveName text])
                div { Class "rp-hint"; "Letters, digits, _ and -, at most 64. Stored on the server as <name>.json." }
                div {
                    Class "rp-buttons"
                    button { Attribute("id", "btn-save-ok"); Class "tb-btn"; Dom.OnClick(fun _ -> env.Emit [SaveFile]); "Save" }
                    button { Class "tb-btn"; Dom.OnClick(fun _ -> env.Emit [CloseFileDialog]); "Cancel" }
                }
            }
            div {
                Primitives.showWhen loading
                div { Class "rp-head"; "Load" }
                div { Class "rp-hint"; Primitives.showWhen (listNote |> AVal.map (fun t -> t <> "")); listNote }
                div { Attribute("id", "file-list"); Class "dlg-files"; files }
                div { Class "rp-hint"; "Loading replaces the scene and the scenarios and clears the undo history." }
                div {
                    Class "rp-buttons"
                    button { Class "tb-btn"; Dom.OnClick(fun _ -> env.Emit [CloseFileDialog]); "Cancel" }
                }
            }
        }

    let private helpCamera =
        [ "Right drag", "Orbit"
          "Left drag", "Orbit, with the select tool on a room face or the background"
          "Middle drag", "Pan in the view plane"
          "Shift + drag", "Pan in the floor plane"
          "Wheel", "Zoom"
          "Double-click", "Move the orbit centre to the surface under the pointer"
          "F", "Centre on the selection"
          "T", "Top view"
          "Home", "Default view" ]

    let private helpKeys =
        [ "V, L, B, P, R", "Tools: select, light, box, paint, probe"
          "Delete, Backspace", "Delete the selected light or movable box"
          "Y", "Rotate the selected box by 90°; toggle the yaw of the selected light"
          "K", "Lock or unlock the selected light"
          "[ and ]", "Dimming of the selected light −5 % and +5 %"
          "0 to 9", "Display modes V0 to V9 (V10 in the Display menu)"
          "Ctrl+Z, Ctrl+Y", "Undo, redo"
          "Escape", "Close a dialog, cancel a preview, clear the region, leave a tool"
          "H", "This help" ]

    let help (env : Env<Message>) (model : AdaptiveModel) =
        let table (rows : (string * string) list) =
            div {
                Class "help-table"
                AList.ofList rows |> AList.map (fun (key, action) ->
                    div { Class "help-row"; span { Class "help-key"; key }; span { action } })
            }
        div {
            Attribute("id", "help")
            Class "dlg help"
            Primitives.showWhen model.HelpOpen
            div { Class "rp-head"; "Help" }
            div {
                Class "help-columns"
                div { div { Class "pn-title"; "Camera" }; table helpCamera }
                div { div { Class "pn-title"; "Keys" }; table helpKeys }
            }
            div {
                Class "rp-buttons"
                button { Attribute("id", "btn-selftest"); Class "tb-btn"; Dom.OnClick(fun _ -> env.Emit [RunSelfTest]); "Run self-test" }
                button { Attribute("id", "btn-export-log"); Class "tb-btn"; Dom.OnClick(fun _ -> env.Emit [ExportLog]); "Export log" }
                span {
                    Attribute("id", "log-file")
                    Class "rp-hint"
                    model.LogFile |> AVal.map (fun f -> if f = "" then "" else "Log written on the server: " + f)
                }
                button { Attribute("id", "btn-help-close"); Class "tb-btn help-close"; Dom.OnClick(fun _ -> env.Emit [SetHelp false]); "Close" }
            }
            pre {
                Attribute("id", "selftest-text")
                Class "help-selftest"
                Primitives.showWhen (model.SelfTestText |> AVal.map (fun t -> t <> ""))
                model.SelfTestText
            }
        }

    let statusBar (model : AdaptiveModel) =
        let item (label : string) (id : string) (value : aval<string>) =
            span {
                Class "st-item"
                span { Class "st-key"; label }
                span { Class "st-val"; Attribute("id", id); value }
            }
        let vm (f : StatusVM -> string) = model.StatusVM |> AVal.map f
        let recompute = model.RecomputeMs |> AVal.map (fun ms -> if ms > 0.0 then sprintf "%.0f ms" ms else "")
        let busy = model.Busy |> AVal.map (fun b -> if b then "computing" else "")
        div {
            Class "status-bar"
            item "Power" "status-power" (vm (fun v -> v.Power))
            item "Fulfilment" "status-fulfilment" (vm (fun v -> v.Fulfilment))
            item "Lights" "status-lights" (vm (fun v -> v.Lights))
            item "Investment" "status-investment" (vm (fun v -> v.Investment))
            item "Last recompute" "status-recompute" recompute
            item "Scene" "status-scenario" (vm (fun v -> v.Scenario))
            span { Class "st-busy"; Attribute("id", "status-busy"); busy }
        }

    // Read by the smoke test.
    let bench (model : AdaptiveModel) =
        let frame = model.Bench |> AVal.map (fun b -> match b with Some (f, _) -> f | None -> "")
        div {
            Class "hidden"
            Attribute("id", "bench")
            model.Bench |> AVal.map (fun b -> b |> Option.map (fun (_, c) -> Attribute("data-compute", c)))
            frame
        }

    let orientationIndicator (model : AdaptiveModel) =
        let axisJson =
            model.Camera.view |> AVal.map (fun cv ->
                let vt = CameraView.viewTrafo cv
                let tr (v : V3d) = vt.Forward.TransformDir v
                let x = tr V3d.IOO
                let y = tr V3d.OIO
                let z = tr V3d.OOI
                let fmt (v : V3d) (name : string) (color : string) =
                    sprintf "{\"x\":%f,\"y\":%f,\"z\":%f,\"n\":\"%s\",\"c\":\"%s\"}" v.X v.Y v.Z name color
                sprintf "[%s,%s,%s]"
                    (fmt x "X" "#dc2626")
                    (fmt y "Y" "#16a34a")
                    (fmt z "Z" "#2563eb"))
        div {
            Class "orient-indicator"
            axisJson |> AVal.map (fun json -> Some (Attribute("data-axes", json)))
            Primitives.observedRender "data-axes" "[]" [
                "  var W = 60, H = 60, L = 22, cx = W/2, cy = H/2;"
                "  var svg = document.createElementNS(ns, 'svg');"
                "  svg.setAttribute('width', W); svg.setAttribute('height', H);"
                "  svg.setAttribute('viewBox', '0 0 ' + W + ' ' + H);"
                "  d.sort(function(a,b){return a.z - b.z;});"
                "  d.forEach(function(a){"
                "    var ex = cx + a.x * L, ey = cy - a.y * L;"
                "    var ln = document.createElementNS(ns, 'line');"
                "    ln.setAttribute('x1', cx); ln.setAttribute('y1', cy);"
                "    ln.setAttribute('x2', ex); ln.setAttribute('y2', ey);"
                "    ln.setAttribute('stroke', a.c); ln.setAttribute('stroke-width','2');"
                "    ln.setAttribute('stroke-linecap','round');"
                "    svg.appendChild(ln);"
                "    if(a.z > -0.2){"
                "      var tx = document.createElementNS(ns, 'text');"
                "      tx.setAttribute('x', cx + a.x * (L + 6));"
                "      tx.setAttribute('y', cy - a.y * (L + 6) + 3);"
                "      tx.setAttribute('fill', a.c);"
                "      tx.setAttribute('font-size','9');"
                "      tx.setAttribute('font-family','monospace');"
                "      tx.setAttribute('text-anchor','middle');"
                "      tx.textContent = a.n;"
                "      svg.appendChild(tx);"
                "    }"
                "  });"
                "  el.appendChild(svg);"
            ]
        }
