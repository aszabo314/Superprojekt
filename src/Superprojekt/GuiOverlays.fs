namespace Superprojekt

open Aardvark.Base
open Aardvark.Rendering
open FSharp.Data.Adaptive
open Aardvark.Dom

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

    // Colour legend bar. `json` = { title, min, max, stops: [colour], ticks: [{p,l,z}] };
    // callers gate the json on `visible` (showWhen only hides via CSS).
    let colorLegend (visible : aval<bool>) (json : aval<string>) =
        div {
            Class "color-legend"
            Primitives.showWhen visible
            div {
                Class "cl-body"
                json |> AVal.map (fun json -> Some (Attribute("data-legend", json)))
                Primitives.observedRender "data-legend" "{}" [
                    "  if(!d.stops) return;"
                    "  var W = 240, BH = 12, H = 44, PAD = 6;"
                    "  var svg = document.createElementNS(ns, 'svg');"
                    "  svg.setAttribute('width', W); svg.setAttribute('height', H);"
                    "  svg.setAttribute('viewBox', '0 0 ' + W + ' ' + H);"
                    "  var bw = W - 2 * PAD, n = d.stops.length;"
                    "  var gid = 'clg' + Math.floor(Math.random() * 1e9);"
                    "  var defs = document.createElementNS(ns, 'defs');"
                    "  var gr = document.createElementNS(ns, 'linearGradient');"
                    "  gr.setAttribute('id', gid);"
                    "  d.stops.forEach(function(c, i){"
                    "    var st = document.createElementNS(ns, 'stop');"
                    "    st.setAttribute('offset', (100 * i / (n - 1)) + '%');"
                    "    st.setAttribute('stop-color', c);"
                    "    gr.appendChild(st);"
                    "  });"
                    "  defs.appendChild(gr); svg.appendChild(defs);"
                    "  var bar = document.createElementNS(ns, 'rect');"
                    "  bar.setAttribute('x', PAD); bar.setAttribute('y', 2);"
                    "  bar.setAttribute('width', bw); bar.setAttribute('height', BH);"
                    "  bar.setAttribute('fill', 'url(#' + gid + ')');"
                    "  bar.setAttribute('stroke', '#94a3b8'); bar.setAttribute('stroke-width', '0.5');"
                    "  svg.appendChild(bar);"
                    "  function txt(x, anchor, s, y){"
                    "    var tx = document.createElementNS(ns, 'text');"
                    "    tx.setAttribute('x', x); tx.setAttribute('y', y || 28);"
                    "    tx.setAttribute('fill', '#0f172a'); tx.setAttribute('font-size', '9');"
                    "    tx.setAttribute('font-family', 'SF Mono, Monaco, monospace');"
                    "    tx.setAttribute('text-anchor', anchor); tx.textContent = s;"
                    "    svg.appendChild(tx);"
                    "  }"
                    "  (d.ticks || []).forEach(function(tk){"
                    "    var x = PAD + tk.p * bw;"
                    "    var ln = document.createElementNS(ns, 'line');"
                    "    ln.setAttribute('x1', x); ln.setAttribute('y1', 2);"
                    "    ln.setAttribute('x2', x); ln.setAttribute('y2', BH + 6);"
                    "    ln.setAttribute('stroke', '#475569'); ln.setAttribute('stroke-width', '1');"
                    "    svg.appendChild(ln);"
                    "    txt(x, 'middle', tk.l, tk.z ? 37 : 28);"
                    "  });"
                    "  txt(PAD, 'start', d.min, 28);"
                    "  txt(W - PAD, 'end', d.max, 28);"
                    "  el.innerHTML = '';"
                    "  var tt = document.createElement('div'); tt.className = 'cl-title';"
                    "  tt.textContent = d.title; el.appendChild(tt);"
                    "  el.appendChild(svg);"
                ]
            }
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
