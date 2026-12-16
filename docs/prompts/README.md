# Work packages P0 to P9

Ten prompts, run in this order. P1 and P2 build and verify all numeric logic without a browser. P3 to P9 add the server endpoints and the user interface, one feature group per prompt.

| Prompt | Result | SPEC sections | Self-test at the end | New smoke cases |
| --- | --- | --- | --- | --- |
| P0 Shell and plumbing | Scaffold without the mesh pipeline. Project `src/Lightsim`. Self-test runner. Smoke script. | 2.1 | Runs, zero tests | `shell` |
| P1 Core A: simulation | Scene model, layout, direct light, occluder sets, bounce, state functions, JSON, presets. | 2 to 5, 8 (rules), 10.1, 11 | T1 to T5, T7, T9, T11, T15, T18, T20 | – |
| P2 Core B: analysis | Targets, causes, attribution, cost, optimizer, suggestions, display values, picking, panel view models. | 6, 7.3, 7.4, 9, 10.2 | T1 to T20 | – |
| P3 Server API and viewer | Endpoint `columns` with cache. Rendering, camera, picking, hover readout, display modes, legends, status bar, preset menu. | 7 | T1 to T20 | `office-V0`, `office-V1`, `office-V2`, `office-V6`, `hall-V0`, `hall-V1`, `office-bench` |
| P4 Editing tools | Select, place, move, delete. Properties tab. Undo and redo. Keys. Palettes. | 8.1 to 8.3, 8.6 to 8.8 | T1 to T20 | `office-edit` |
| P5 Zones and paint | Zone list, paint tool. | 6.1, 8.4 | T1 to T20 | `office-paint` |
| P6 Probe and Explain | Endpoints `explain` and `jointmap`. Probe tool, Explain tab, links, preview without a box. | 8.5, 9.1 | T1 to T20 | `office-P1`, `office-P2`, `office-P3`, `hall-H1`, `office-preview` |
| P7 Cost and optimizer | Endpoint `optimize`. Cost tab, unit switch. | 6.6, 9.2 | T1 to T20 | `office-cost`, `office-V4`, `office-V5`, `office-optimize` |
| P8 Suggestions | Suggestions tab with ghost, preview and apply. | 9.3 | T1 to T20 | `office-P2-sugg`, `hall-H1-sugg`, `hall-H1-apply` |
| P9 Scenarios and finish | Scenarios tab, save and load, V10, session log, help overlay, final checks and cleanup. | 10, 12.5 | T1 to T20 | `office-scenarios` |

Every prompt has the same parts: goal, read first, preconditions, tasks, not in this prompt, verification, done when. The rules that apply to all prompts are in `docs/META-PROMPT.md` (process) and in section 2 of `docs/BINDINGS.md` (project). They are not repeated in the prompts.
