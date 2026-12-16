namespace Lightsim

type BoxKind =
    { Key : string
      Size : V3            // Z = 0 means room height (column)
      Reflectance : float
      Color : string
      Movable : bool }

type LightType =
    { Key : string
      Name : string
      IsArea : bool
      Flux : float                  // lm
      Drop : float                  // m below the ceiling
      Offsets : (float * float)[]   // sample offsets (x, y) in m
      Table : float[]               // relative intensity at gamma = 0, 10, ..., 180 degrees
      Price : float
      Color : string
      Power : (float * float)[] }   // (d, W)

module Catalog =

    let boxKinds : BoxKind[] =
        let k key bx by bz rho color movable =
            { Key = key; Size = V3.mk bx by bz; Reflectance = rho; Color = color; Movable = movable }
        [| k "desk"      1.6 0.8  0.75 0.50 "#c8ad7f" true
           k "table"     2.4 1.2  0.75 0.50 "#b99a6b" true
           k "cabinet"   0.8 0.45 1.2  0.40 "#9aa0a6" true
           k "shelf"     1.2 0.4  2.2  0.40 "#8a8f98" true
           k "partition" 1.6 0.1  1.6  0.50 "#9fb3c8" true
           k "workbench" 3.0 1.0  0.9  0.40 "#7d8a70" true
           k "machine"   2.0 2.0  3.0  0.30 "#5f6b73" true
           k "rack"      1.2 10.0 4.5  0.30 "#4f6d8a" true
           k "column"    0.5 0.5  0.0  0.50 "#d9d5cc" false |]

    let tryBoxKind (key : string) = boxKinds |> Array.tryFind (fun k -> k.Key = key)

    // Unknown kinds (test scenes) fall back to the desk material.
    let boxKind (key : string) = tryBoxKind key |> Option.defaultValue boxKinds.[0]

    let kindSize (roomHeight : float) (k : BoxKind) =
        if k.Size.Z <= 0.0 then V3.mk k.Size.X k.Size.Y roomHeight else k.Size

    let private up (down : float[]) (upper : float[]) = Array.append down upper
    let private zeros9 = Array.zeroCreate<float> 9

    let LAMBERT = up [| 1.000; 0.985; 0.940; 0.866; 0.766; 0.643; 0.500; 0.342; 0.174; 0.0 |] zeros9
    let NARROW  = up [| 1.000; 0.885; 0.608; 0.316; 0.119; 0.029; 0.004; 0.0; 0.0; 0.0 |] zeros9
    let BATWING = up [| 0.55; 0.62; 0.78; 0.95; 1.00; 0.85; 0.50; 0.18; 0.04; 0.0 |] zeros9
    let MEDIUM  = up [| 1.000; 0.955; 0.830; 0.650; 0.450; 0.266; 0.125; 0.040; 0.005; 0.0 |] zeros9
    let UPDOWN  =
        up [| 0.600; 0.591; 0.564; 0.520; 0.460; 0.386; 0.300; 0.205; 0.104; 0.0 |]
           [| 0.069; 0.137; 0.200; 0.257; 0.306; 0.346; 0.376; 0.394; 0.400 |]

    let lightTypes : LightType[] =
        [| { Key = "PANEL"; Name = "Panel 60×60"; IsArea = true; Flux = 6500.0; Drop = 0.05
             Offsets = [| (-0.15, -0.15); (0.15, -0.15); (-0.15, 0.15); (0.15, 0.15) |]
             Table = LAMBERT; Price = 120.0; Color = "#ffd24a"
             Power = [| (0.0, 0.5); (0.1, 7.5); (0.25, 15.5); (0.5, 28.0); (0.75, 40.0); (1.0, 52.0) |] }
           { Key = "LINEAR"; Name = "Linear batwing 1.5 m"; IsArea = true; Flux = 6000.0; Drop = 0.05
             Offsets = [| (-0.6, 0.0); (-0.3, 0.0); (0.0, 0.0); (0.3, 0.0); (0.6, 0.0) |]
             Table = BATWING; Price = 150.0; Color = "#ff9f43"
             Power = [| (0.0, 0.5); (0.1, 7.0); (0.5, 24.5); (1.0, 45.0) |] }
           { Key = "SPOT"; Name = "Downlight narrow"; IsArea = false; Flux = 2000.0; Drop = 0.05
             Offsets = [| (0.0, 0.0) |]
             Table = NARROW; Price = 60.0; Color = "#ff6b6b"
             Power = [| (0.0, 0.3); (0.1, 3.2); (0.5, 9.8); (1.0, 18.0) |] }
           { Key = "PENDANT"; Name = "Pendant direct/indirect"; IsArea = false; Flux = 9000.0; Drop = 0.60
             Offsets = [| (0.0, 0.0) |]
             Table = UPDOWN; Price = 220.0; Color = "#54a0ff"
             Power = [| (0.0, 0.5); (0.2, 18.0); (0.5, 39.0); (1.0, 72.0) |] }
           { Key = "HIGHBAY"; Name = "High-bay"; IsArea = false; Flux = 14000.0; Drop = 0.30
             Offsets = [| (0.0, 0.0) |]
             Table = MEDIUM; Price = 260.0; Color = "#1dd1a1"
             Power = [| (0.0, 1.0); (0.1, 14.0); (0.5, 53.0); (1.0, 100.0) |] } |]

    // Test type of the self-test; not offered in the palette.
    let TESTLAMB : LightType =
        { Key = "TESTLAMB"; Name = "Test Lambert"; IsArea = false; Flux = 1000.0; Drop = 0.05
          Offsets = [| (0.0, 0.0) |]
          Table = LAMBERT; Price = 0.0; Color = "#ffffff"
          Power = [| (0.0, 0.0); (1.0, 10.0) |] }

    let tryLightType (key : string) =
        if key = TESTLAMB.Key then Some TESTLAMB
        else lightTypes |> Array.tryFind (fun t -> t.Key = key)

    let lightType (key : string) = tryLightType key |> Option.defaultValue lightTypes.[0]

    let roomColorCeiling = "#f2f2f2"
    let roomColorWalls   = "#e6e2d8"
    let roomColorFloor   = "#8c8c86"

    let zoneColors = [| "#2980b9"; "#27ae60"; "#d35400"; "#8e44ad"; "#16a085"; "#c0392b" |]

    // Cause classes in the order DIM, OCC, DIM_OCC, COVERAGE; then "no deficit".
    let causeNames  = [| "DIM"; "OCC"; "DIM_OCC"; "COVERAGE" |]
    let causeColors = [| "#f1c40f"; "#e74c3c"; "#e67e22"; "#8e44ad" |]
    let causeNoDeficitColor = "#2ecc71"

    // Target status in the order UNMET, BINDING, SLACK.
    let statusNames  = [| "UNMET"; "BINDING"; "SLACK" |]
    let statusColors = [| "#e74c3c"; "#f39c12"; "#3498db" |]

    let linkGreen  = "#2ecc71"
    let linkOrange = "#f39c12"
    let linkRed    = "#e74c3c"

    let colormaps : (string * string[])[] =
        [| "SEQ",       [| "#440154"; "#3b528b"; "#21918c"; "#5ec962"; "#fde725" |]
           "LIGHTING",  [| "#1a1a6e"; "#1f6fd6"; "#19b8c4"; "#3fbf4a"; "#f4e11c"; "#f08a1c"; "#d7191c" |]
           "DIVERGING", [| "#b2182b"; "#ef8a62"; "#f7f7f7"; "#67a9cf"; "#2166ac" |] |]

    let colormapStops (name : string) =
        colormaps |> Array.tryFind (fun (n, _) -> n = name) |> Option.map snd
        |> Option.defaultValue (snd colormaps.[0])

    // "#rrggbb" → components 0..1.
    let hexRgb (hex : string) : struct (float * float * float) =
        let h (i : int) = float (System.Convert.ToInt32(hex.Substring(i, 2), 16)) / 255.0
        if hex.Length = 7 && hex.[0] = '#' then struct (h 1, h 3, h 5) else struct (0.5, 0.5, 0.5)
