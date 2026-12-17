namespace Superprojekt

open Aardvark.Base
open FSharp.Data.Adaptive
open Aardvark.Dom

module Primitives =

    let c4bToV3d (c : C4b) = V3d(float c.R / 255.0, float c.G / 255.0, float c.B / 255.0)
    let c4bToRgbCss (c : C4b) = sprintf "rgb(%d,%d,%d)" (int c.R) (int c.G) (int c.B)
    let c4bToHex (c : C4b) = sprintf "#%02x%02x%02x" c.R c.G c.B

    // The near-black warm grey of every 3D mark's dark outline — deliberately
    // not pure #000 and warmer than the slate UI text.
    let markInk    = C4b(41uy, 37uy, 36uy)          // #292524
    let markInkV3d = c4bToV3d markInk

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

    // A text input that follows `value`. An edit the model rejects is undone
    // by bumping `rev`: any attribute change re-applies data-v.
    let textField (labelText : string) (value : aval<string>) (rev : aval<int>) (onChange : string -> unit) =
        div {
            Class "is"
            span { Class "is-label"; labelText }
            input {
                Class "is-value is-text"
                Attribute("type", "text")
                value |> AVal.map (fun v -> Some (Attribute("data-v", v)))
                rev |> AVal.map (fun r -> Some (Attribute("data-rev", string r)))
                OnBoot rangeSyncJs
                Dom.OnChange(fun e -> onChange e.Value)
            }
        }

    // Drop-down of the top bar; entries = (element id, text, active, action).
    // Open/closed is DOM state (class "open" on the wrapper). The document
    // listener runs after the wrapper's own and closes every menu that was
    // not just asked to open.
    let menu (label : aval<string>) (entries : (string * string * aval<bool> * (unit -> unit)) list) =
        div {
            Class "tb-menu"
            OnBoot [
                "(function(){ var el = __THIS__; var opening = false;"
                "el.addEventListener('click', function(e){"
                "  opening = !!(e.target.closest && e.target.closest('.tb-menu-btn')) && !el.classList.contains('open');"
                "});"
                "document.addEventListener('click', function(){"
                "  if(opening) el.classList.add('open'); else el.classList.remove('open');"
                "  opening = false;"
                "});"
                "document.addEventListener('keydown', function(e){ if(e.key === 'Escape') el.classList.remove('open'); });"
                "})();"
            ]
            button { Class "tb-btn tb-menu-btn"; label }
            div {
                Class "tb-menu-list"
                AList.ofList entries
                |> AList.map (fun (id, text, isActive, onClick) ->
                    button {
                        Attribute("id", id)
                        Class "tb-menu-item"
                        classWhen "tb-menu-item-active" isActive
                        Dom.OnClick(fun _ -> onClick ())
                        text
                    })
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

