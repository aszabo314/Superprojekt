namespace Superprojekt

open Aardvark.Base
open FSharp.Data.Adaptive
open Aardvark.Dom

module Primitives =

    let parseFloat (s : string) =
        match System.Double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture) with
        | true, v when System.Double.IsFinite v -> Some v
        | _ -> None

    let showWhen (v : aval<bool>) =
        v |> AVal.map (fun on -> if on then None else Some (Class "hidden"))

    let classWhen (cls : string) (v : aval<bool>) =
        v |> AVal.map (fun on -> if on then Some (Class cls) else None)

    let always = AVal.constant true

    // A button of the bars and panels; an empty id or hint is left out.
    let tbButton (id : string) (hint : string) (enabled : aval<bool>) (text : string) (onClick : unit -> unit) =
        button {
            if id <> "" then Attribute("id", id)
            if hint <> "" then Attribute("title", hint)
            Class "tb-btn"
            enabled |> AVal.map (fun on -> if on then None else Some (Attribute("disabled", "disabled")))
            Dom.OnClick(fun _ -> onClick ())
            text
        }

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

    // A control sanitises its value at the moment it is assigned (a range
    // against min/max/step, a select against its options), and the framework
    // applies attributes in no fixed order — a value landing before its step
    // sticks at a wrong thumb position. The value therefore rides data-v and
    // is re-applied after every change of what `observe` names.
    let private syncJs (observe : string) (extra : string) = [
        "(function(){ var el=__THIS__;"
        "function sync(){ var v=el.getAttribute('data-v'); if(v!==null && el.value!==v) el.value=v; }"
        sprintf "new MutationObserver(sync).observe(el,{%s}); sync();" observe
        extra
        "})();"
    ]

    // An edit the model refused leaves data-v as it was: the control returns to it.
    let private resyncJs = "el.addEventListener('change', function(){ setTimeout(sync, 300); });"

    // A text input that shows `value`; any attribute change (`rev`) makes it
    // show the value again. `live` reports every keystroke and keeps what was
    // typed, otherwise the confirmed text is reported.
    let textInput (cls : string) (hint : string) (value : aval<string>) (rev : aval<int>) (live : bool) (onText : string -> unit) =
        input {
            Class cls
            Attribute("type", "text")
            Attribute("placeholder", hint)
            value |> AVal.map (fun v -> Some (Attribute("data-v", v)))
            rev |> AVal.map (fun r -> Some (Attribute("data-rev", string r)))
            OnBoot (syncJs "attributes:true" (if live then "" else resyncJs))
            if live then Dom.OnInput(fun e -> onText e.Value) else Dom.OnChange(fun e -> onText e.Value)
        }

    let private noRev = AVal.constant 0

    let private range (minV : float) (maxV : float) (stepV : float) (value : aval<float>) (extra : string)
                      (onInput : float -> unit) (onChange : float -> unit) =
        input {
            Class "is-range"
            Attribute("type", "range")
            Attribute("min",  sprintf "%.6g" minV)
            Attribute("max",  sprintf "%.6g" maxV)
            Attribute("step", sprintf "%.6g" stepV)
            value |> AVal.map (fun v -> Some (Attribute("data-v", sprintf "%.6g" v)))
            OnBoot (syncJs "attributes:true" (extra + resyncJs))
            Dom.OnInput(fun e -> parseFloat e.Value |> Option.iter onInput)
            Dom.OnChange(fun e -> parseFloat e.Value |> Option.iter onChange)
        }

    // `onChange` fires for every step of a drag, `onRelease` once when the
    // thumb is let go (or a typed value is confirmed).
    let dragSlider (labelText : string) (minV : float) (maxV : float) (stepV : float) (format : float -> string)
                   (value : aval<float>) (onChange : float -> unit) (onRelease : unit -> unit) =
        div {
            Class "is"
            span { Class "is-label"; labelText }
            range minV maxV stepV value "" onChange (fun _ -> onRelease ())
            textInput "is-value" "" (value |> AVal.map format) noRev false (fun text ->
                parseFloat text |> Option.iter (fun v -> onChange v; onRelease ()))
        }

    let inlineSlider labelText minV maxV stepV (format : float -> string) (value : aval<float>) (onChange : float -> unit) =
        dragSlider labelText minV maxV stepV format value onChange ignore

    // Reports only the released value; while dragging, the number beside the
    // thumb follows through the DOM alone.
    let releaseSlider (labelText : string) (minV : float) (maxV : float) (stepV : float) (decimals : int)
                      (value : aval<float>) (onRelease : float -> unit) =
        let mirror =
            sprintf "el.addEventListener('input', function(){ var t = el.parentElement.querySelector('.is-value'); if(t) t.value = parseFloat(el.value).toFixed(%d); });" decimals
        let text = value |> AVal.map (fun v -> v.ToString("F" + string decimals, System.Globalization.CultureInfo.InvariantCulture))
        div {
            Class "is"
            span { Class "is-label"; labelText }
            range minV maxV stepV value mirror ignore onRelease
            textInput "is-value" "" text noRev false (fun t -> parseFloat t |> Option.iter onRelease)
        }

    // options = (value, text). The select gives up the focus after a choice:
    // a key typed next is a shortcut, not a search in its options.
    let dropdown (labelText : string) (options : aval<(string * string)[]>) (value : aval<string>) (onChange : string -> unit) =
        div {
            Class "is"
            span { Class "is-label"; labelText }
            select {
                Class "is-select"
                value |> AVal.map (fun v -> Some (Attribute("data-v", v)))
                OnBoot (syncJs "attributes:true,childList:true" (resyncJs + "el.addEventListener('change', function(){ el.blur(); });"))
                Dom.OnChange(fun e -> onChange e.Value)
                options
                |> AVal.map IndexList.ofArray
                |> AList.ofAVal
                |> AList.map (fun (v, text) -> option { Attribute("value", v); text })
            }
        }

    let labelled (labelText : string) (value : aval<string>) =
        div {
            Class "is"
            span { Class "is-label"; labelText }
            span { Class "is-text-ro"; value }
        }

    // An edit the model rejects is undone by bumping `rev`.
    let textField (labelText : string) (value : aval<string>) (rev : aval<int>) (onChange : string -> unit) =
        div {
            Class "is"
            span { Class "is-label"; labelText }
            textInput "is-value is-text" "" value rev false onChange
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
                // In the capture phase: the Escape that closes a menu does nothing else.
                "document.addEventListener('keydown', function(e){"
                "  if(e.key === 'Escape' && el.classList.contains('open')){ el.classList.remove('open'); e.stopPropagation(); }"
                "}, true);"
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

