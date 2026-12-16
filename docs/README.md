# Light demonstrator: agent package

Version 2026-12-16.

This folder holds everything a coding agent needs to build the Light demonstrator on the Superprojekt scaffold in one autonomous run: the design spec, the bindings to the scaffold, ten work packages and the meta-prompt that defines the process.

## 1. Contents

```
docs/
  README.md            this file, for humans
  META-PROMPT.md       process: reading order, sequence, autonomy, interrupt condition, worklog
  SPEC.md              design spec: behaviour, formulas, data, presets, tests
  BINDINGS.md          mapping of the spec onto the scaffold, amendments, names
  prompts/
    README.md          order and content of the work packages
    P0.md              Shell and plumbing
    P1.md              Core A: scene model and simulation
    P2.md              Core B: analysis, optimizer, suggestions, display, picking
    P3.md              Server API and viewer
    P4.md              Editing tools
    P5.md              Zones and paint
    P6.md              Probe and Explain (Q1)
    P7.md              Cost and optimizer (Q2)
    P8.md              Suggestions
    P9.md              Scenarios, files, log, help, finish
```

The agent creates `WORKLOG.md` in the repository root. It holds the progress, the project state, all assumptions and all open problems.

## 2. Procedure

1. Copy the scaffold into a new repository or branch.
2. Unpack this archive in the repository root, so that `docs/` lies next to `src/`. Commit.
3. Start one agent session in the repository root with this message:

   ```
   Read docs/META-PROMPT.md completely and follow it. Start now.
   ```

4. The agent works through P0 to P9 without asking. It stops only for a catastrophic error as defined in META-PROMPT section 4.
5. If a session ends before P9, start a new session with the same message. The agent resumes from `WORKLOG.md`.

Required on the machine of the agent: .NET 8 SDK with the `wasm-tools` workload, as in the scaffold README. Recommended: Node.js with puppeteer, which the scaffold already uses for shader precompilation. Without it the browser smoke test cannot run and the UI work of P3 to P9 ends unverified.

What to look at:

| When | Where | What |
| --- | --- | --- |
| Any time | `WORKLOG.md`, State block | Current prompt and task, build and test status, next step |
| After P2 | `WORKLOG.md`, Test outputs | Self-test T1 to T20. Planted cases P1 to P5 and H1. |
| After P3 | `out/smoke-*.png` | First images of both presets |
| After P9 | `WORKLOG.md`, Final summary | Assumptions to review, open problems, what was verified in a browser |
| After a halt | `WORKLOG.md`, last Log entry | The catastrophic error and what a human has to do |

## 3. Main decisions

The bindings file resolves section 13.1 of the spec against the scaffold. These are the decisions with the largest effect.

| Topic | Decision | Reason |
| --- | --- | --- |
| Location of the numeric code | A new shared F# library `src/Lightsim`, referenced by server and client. No Aardvark dependency. | One implementation for server, client and self-test. |
| Where it runs | Server: ray records, bounce, occluder attribution, optimizer, suggestions. Client: illuminance from the stored matrices, maps, colors, statistics, picking, state edits. | The client is Blazor WebAssembly. The scaffold rule is that heavy compute belongs on the server. A full build is about 10⁸ box tests. |
| Server state | None. Every request carries the scene. The server keeps a bounded cache keyed by geometry. | Scaffold rule: stateless per request. |
| Rendering | Every texel is a quad with vertex colors. No textures. The smooth look comes from averaging colors at texel corners. | No dependency on dynamic texture upload. Per-vertex buffers are a documented scaffold pattern. |
| Scaffold code | P0 removes the dataset and mesh pipeline from the build. The removed files stay in `scaffold-reference/` as API examples until P9. | The prototype has no datasets. The agent still needs working examples of the framework API. |
| Camera | The orbit controller of the scaffold is kept. The left button is handed to the tools. | Reuse. |
| Look | Light theme and CSS of the scaffold. Data colors (color maps, classes, zones, light types) from the spec. | Scaffold style rule. |
| Files | Save, load and log export use folders on the server. | Uses the existing HTTP plumbing. No browser file dialogs. |
| Self-test | `dotnet run --project src/Superserver -- --selftest`. It runs the shared library natively. | The numeric tests need no browser. |
| UI check | A puppeteer script `tools/smoke.js`: load, console errors, screenshots, timing. | The framework pitfalls listed in CLAUDE.md only show in a browser. |
| Order of work | All numeric logic first (P1, P2), then server and viewer (P3), then one UI feature group per prompt. | The automatically verifiable part is finished before the part that is hard to verify. |

## 4. Basis, limits, risks

The package was written from `CLAUDE.md` and `README.md` of the scaffold. The source code was not available.

- The prompts therefore name files, rules and helpers that appear in `CLAUDE.md`. For exact API calls they send the agent to the code.
- Section 9 of the bindings file lists every assumption about the scaffold that the agent must verify in the code before relying on it.
- The eight assumptions of spec section 13.2 are treated as confirmed.
- The agent commits after each prompt and never pushes. The commits are the recovery points of the run.
- The agent decides on its own wherever the documents leave a gap. Every such decision is listed in `WORKLOG.md` under "Assumptions and decisions".

| Risk | Effect | Handling |
| --- | --- | --- |
| P0 breaks the build while removing scaffold code | The run degrades or halts at the start | Removal file by file in reverse compile order, with a type check after each file. A baseline build comes first. |
| The WebAssembly client is too slow to recolor about 22,000 texels per dimming step | The dimming slider lags | The smoke test measures the time. Fallback: flat colors without corner averaging. |
| No browser in the environment of the agent | UI and shaders are unverified | The agent marks this as NOT VERIFIED and does not claim verification. A human then opens the page after P3 and after P9. |
| The framework API differs from what `CLAUDE.md` suggests (culling, pointer events, buffer binding) | Rework in P3 and P4 | The verify list names an alternative for each item. |
| Planted cases do not reproduce | T13 or T14 fail | Tuning rule of spec section 11.3. A test that still fails stays FAIL and is listed as an open problem. |
| Autonomous assumptions and reductions accumulate | Later prompts build on reduced features | All of them are listed in the worklog. Review them after P2 and after P9. |
| The run is longer than one session | The session ends before P9 | The worklog holds the state. A new session with the same start message resumes. |
