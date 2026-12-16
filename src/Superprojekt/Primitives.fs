namespace Superprojekt

open Aardvark.Base
open FSharp.Data.Adaptive
open Aardvark.Dom

module Primitives =

    // Mesh identity — Okabe-Ito colour-blind-safe hues (blue · bluish green ·
    // vermillion · reddish purple · sky blue · yellow), then distinct
    // off-palette extensions. They stay clear of the diverging map's ends
    // (#2151DB blue / #C00206 red) and its near-white centre, and ride on thin
    // marks only — gradients fill areas.
    let meshPalette =
        [| C4b(  0uy,114uy,178uy); C4b(  0uy,158uy,115uy); C4b(213uy, 94uy,  0uy)
           C4b(204uy,121uy,167uy); C4b( 86uy,180uy,233uy); C4b(240uy,228uy, 66uy)
           C4b(147uy, 51uy,234uy); C4b(146uy, 64uy, 14uy); C4b( 77uy,124uy, 15uy) |]

    let c4bToV3d (c : C4b) = V3d(float c.R / 255.0, float c.G / 255.0, float c.B / 255.0)
    let c4bToRgbCss (c : C4b) = sprintf "rgb(%d,%d,%d)" (int c.R) (int c.G) (int c.B)
    let c4bToRgbaCss (c : C4b) (a : float) = sprintf "rgba(%d,%d,%d,%.2f)" (int c.R) (int c.G) (int c.B) a

    let meshPaletteV4d =
        meshPalette |> Array.map (fun c -> V4d(c4bToV3d c, 1.0))

    let meshColor (idx : int) = meshPalette.[((idx % meshPalette.Length) + meshPalette.Length) % meshPalette.Length]

    // The near-black warm grey of every 3D mark's dark outline — deliberately
    // not pure #000 and warmer than the slate UI text.
    let markInk    = C4b(41uy, 37uy, 36uy)          // #292524
    let markInkV3d = c4bToV3d markInk

    let c4bToHex (c : C4b) = sprintf "#%02x%02x%02x" c.R c.G c.B

    // The diverging colourmap of signed scalar fields (Coolwarm, Colorcet
    // CET-D01): blue (neg) → near-white → red (pos), with a near-zero
    // perceptual boost (|t|^0.6) so small deviations stay visible. Mirrored in
    // MeshShaders (DistanceEncoding) — keep the two in sync.
    module Diff =
        // Anchors at 0 / ¼ / ½ / ¾ / 1 of the ramp. `neutral` is reserved for
        // NO DATA, so grey never reads as "0".
        let neutral = V3d(0.62, 0.63, 0.66)
        let zero    = V3d(0.930, 0.907, 0.917)
        let private posMid = V3d(0.906, 0.549, 0.464)
        let private posEnd = V3d(0.752, 0.008, 0.022)
        let private negMid = V3d(0.627, 0.612, 0.908)
        let private negEnd = V3d(0.128, 0.316, 0.858)
        let private ramp (v : float) (m : float) =
            let mid, e = if v >= 0.0 then posMid, posEnd else negMid, negEnd
            if m < 0.5 then zero + (mid - zero) * (m * 2.0)
            else mid + (e - mid) * ((m - 0.5) * 2.0)
        // Asymmetric signed range [lo ≤ 0, hi ≥ 0]: the zero centre stays welded to 0,
        // each side normalized by its own end (same t^0.6 near-zero boost). Values
        // outside clamp to the end colours.
        let colorSignedV3 (lo : float) (hi : float) (v : float) =
            let t =
                if v >= 0.0 then clamp 0.0 1.0 (v / max 1.0e-6 hi)
                else clamp 0.0 1.0 (v / min -1.0e-6 lo)
            ramp v (t ** 0.6)
        // Value step of the map's isolines: a nice 1/2/5 step giving ~8 bands
        // over the signed span, so contour k sits at exactly k·step (0 included).
        let isoStep (lo : float) (hi : float) =
            let span = max 1.0e-6 (hi - lo)
            let raw = span / 8.0
            let mag = 10.0 ** floor (log10 raw)
            let n = raw / mag
            (if n < 1.5 then 1.0 elif n < 3.5 then 2.0 elif n < 7.5 then 5.0 else 10.0) * mag

    // Mesh display name = the server folder name (the id minus the dataset
    // prefix).
    let meshFolder (name : string) =
        let s = name.IndexOf('/')
        if s >= 0 then name.[s + 1 ..] else name
    let parseFloat (s : string) =
        match System.Double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture) with
        | true, v -> Some v
        | _ -> None

    let showWhen (v : aval<bool>) =
        v |> AVal.map (fun on -> if on then None else Some (Class "hidden"))

    let classWhen (cls : string) (v : aval<bool>) =
        v |> AVal.map (fun on -> if on then Some (Class cls) else None)

    let classWhenNot (cls : string) (v : aval<bool>) =
        v |> AVal.map (fun on -> if on then None else Some (Class cls))

    let compactToggle (labelText : string) (value : aval<bool>) (onToggle : unit -> unit) =
        div {
            Class "ct"
            classWhen "ct-on" value
            Dom.OnClick(fun _ -> onToggle ())
            span {
                Class "ct-box"
                value |> AVal.map (fun v -> if v then "✓" else "")
            }
            labelText
        }

    // A range input sanitises its value against min/max/step at the moment it
    // is assigned, and the framework applies attributes in no fixed order — a
    // value landing before its step sticks at a wrong thumb position. The
    // value therefore rides data-v and is re-applied after every attribute
    // change.
    let private rangeSyncJs = [
        "(function(){ var el=__THIS__;"
        "function sync(){ var v=el.getAttribute('data-v'); if(v!==null && el.value!==v) el.value=v; }"
        "new MutationObserver(sync).observe(el,{attributes:true}); sync();"
        "})();"
    ]

    let inlineSlider
            (labelText : string)
            (minV : float) (maxV : float) (stepV : float)
            (format : float -> string)
            (value : aval<float>)
            (onChange : float -> unit) =
        div {
            Class "is"
            span { Class "is-label"; labelText }
            input {
                Class "is-range"
                Attribute("type", "range")
                Attribute("min",  sprintf "%.6g" minV)
                Attribute("max",  sprintf "%.6g" maxV)
                Attribute("step", sprintf "%.6g" stepV)
                value |> AVal.map (fun v -> Some (Attribute("data-v", sprintf "%.6g" v)))
                OnBoot rangeSyncJs
                Dom.OnInput(fun e -> parseFloat e.Value |> Option.iter onChange)
            }
            input {
                Class "is-value"
                Attribute("type", "text")
                value |> AVal.map (fun v -> Some (Attribute("value", format v)))
                Dom.OnChange(fun e -> parseFloat e.Value |> Option.iter onChange)
            }
        }

    let numberInput
            (labelText : string)
            (minV : float) (maxV : float) (stepV : float)
            (format : float -> string)
            (value : aval<float>)
            (onChange : float -> unit) =
        div {
            Class "is"
            span { Class "is-label"; labelText }
            input {
                Class "is-value"
                Attribute("type", "number")
                Attribute("min",  sprintf "%.6g" minV)
                Attribute("max",  sprintf "%.6g" maxV)
                Attribute("step", sprintf "%.6g" stepV)
                value |> AVal.map (fun v -> Some (Attribute("value", format v)))
                Dom.OnChange(fun e -> parseFloat e.Value |> Option.iter onChange)
            }
        }

    let inlineLogSlider
            (labelText : string)
            (minV : float) (maxV : float)
            (format : float -> string)
            (value : aval<float>)
            (onChange : float -> unit) =
        let toSlider v =
            let v = clamp minV maxV v
            log10 (v / minV) / log10 (maxV / minV) * 1000.0
        let fromSlider s =
            minV * (maxV / minV) ** (s / 1000.0)
        div {
            Class "is"
            span { Class "is-label"; labelText }
            input {
                Class "is-range"
                Attribute("type", "range")
                Attribute("min", "0")
                Attribute("max", "1000")
                Attribute("step", "1")
                value |> AVal.map (fun v -> Some (Attribute("data-v", sprintf "%.0f" (toSlider v))))
                OnBoot rangeSyncJs
                Dom.OnInput(fun e -> parseFloat e.Value |> Option.iter (fun s -> onChange (fromSlider s)))
            }
            span { Class "is-value-ro"; value |> AVal.map format }
        }

    let compactButtonBar (items : (string * aval<bool> * (unit -> unit)) list) =
        div {
            Class "cbb"
            AList.ofList items
            |> AList.map (fun (label, isActive, onClick) ->
                button {
                    Class "cbb-btn"
                    classWhen "cbb-btn-active" isActive
                    Dom.OnClick(fun _ -> onClick ())
                    label
                })
        }

    // Attribute-driven SVG/DOM rendering via OnBoot JS (the Aardvark.Dom CE has no
    // yield!): parses the JSON attribute into `d`, runs `body`, re-renders on mutation.
    let observedRender (attr : string) (fallback : string) (body : string list) =
        OnBoot (
            [ "(function(){"
              "var el = __THIS__;"
              "var ns = 'http://www.w3.org/2000/svg';"
              "var last = '';"
              "function render(){"
              sprintf "var raw = el.getAttribute('%s') || '%s';" attr fallback
              "if(raw === last) return; last = raw;"
              "var d; try { d = JSON.parse(raw); } catch(e) { return; }"
              "el.innerHTML = '';" ]
            @ body @
            [ "}"
              "render();"
              sprintf "new MutationObserver(render).observe(el,{attributes:true,attributeFilter:['%s']});" attr
              "})();" ])

