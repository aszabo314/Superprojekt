# META-PROMPT: autonomous build of the Light demonstrator

You implement the Light demonstrator on the Superprojekt scaffold in this repository. This file defines how to read the project description, how to work through the prompts, when to stop, and how to log. Read it completely before anything else.

## 1. Reading the project description

Read in this order.

| # | File | What it is | How to read it |
| --- | --- | --- | --- |
| 1 | `WORKLOG.md` in the repository root | Your own progress and project state from earlier sessions. | If it exists, read it first and resume from its State block (section 5). If it does not exist, this is the first session. |
| 2 | `CLAUDE.md`, `README.md` | Rules, pitfalls and build instructions of the scaffold. | Completely, once per session. |
| 3 | `docs/SPEC.md` | What to build: behaviour, formulas, data, preset scenes, tests. It does not depend on the scaffold. | Completely in the first session. Later only the sections that the current prompt names. |
| 4 | `docs/BINDINGS.md` | How the SPEC maps onto this scaffold: architecture, names, endpoints, amendments to the SPEC, assumptions to verify. | Completely in the first session. Later sections 1 to 3 plus the sections that the current prompt names. |
| 5 | `docs/prompts/README.md` | Order and content of the ten work packages. | Once per session. |
| 6 | `docs/prompts/P0.md` to `P9.md` | The work packages. | Only the current one, completely, immediately before you work on it. |

`docs/README.md` is written for humans. You do not need it.

Precedence when documents disagree:

1. This file, for the process: order of work, autonomy, stopping, logging.
2. `docs/BINDINGS.md`, for behaviour, architecture and names.
3. `docs/SPEC.md`.
4. `CLAUDE.md`, for code conventions and framework pitfalls. It loses only where BINDINGS says so.

## 2. Working through the prompts

- Work through P0 to P9 strictly in this order, in one continuous run. Do not skip, merge or reorder prompts.
- Do not wait for confirmation, review or input between tasks or between prompts.
- Cycle for each prompt:
    1. Read the prompt and the sections it names.
    2. Check its preconditions. If one is not met, repair it if you can. Otherwise handle it under section 3.
    3. Do the tasks in the given order. Build after every task that changes code.
    4. Run the verification of the prompt.
    5. Write the prompt report into `WORKLOG.md`. Update its State block and its Project state block.
    6. Commit as BINDINGS section 2 says. Never push.
    7. Start the next prompt at once.
- After P9: write the final summary (section 6) and end.
- Resuming: a new session starts with `WORKLOG.md` and continues at the prompt and task named in its State block. Trust the worklog and the repository, not your memory. Before you continue, run the build and the self-test and compare the result with the recorded status.
- If your context is about to be compacted or the session may end, bring `WORKLOG.md` up to date first.

## 3. Autonomy

Work autonomously as far as possible. Never ask the user a question. Never present options and wait.

- **Missing, unclear or contradictory information.** Choose the best assumption: the one most consistent with the precedence order, with the goal of the current prompt and with what later prompts need. Record it in `WORKLOG.md` under "Assumptions and decisions", with the alternatives and with how to revert it. Continue.
- **An assumption of BINDINGS section 9 is wrong.** Use the alternative named there. If none is named, choose one as above.
- **Stuck.** If the same build error, test failure or defect survives three different fix attempts:
    1. If the code no longer builds, return to the last working state of the task.
    2. Reduce the failing item to the smallest version that keeps everything else working. Examples: a fallback named in SPEC or BINDINGS, flat instead of smooth colors, one overlay left out, a simpler widget.
    3. Record it under "Open problems": symptom, the attempts, suspected cause, the reduction, the effect on later prompts.
    4. Continue with the next task. Return to the problem at the end of the prompt if you have a new idea. Otherwise leave it.
- **Tests.** Never fake a result. Never change a threshold, tolerance or expected value. Never stub a test to make it pass. A test that you cannot bring to PASS stays FAIL in the output and in the worklog, becomes an open problem, and the run continues. No later prompt may add a new failure.
- **Something cannot be verified here**, for example without a browser, Node or network. Do the work anyway. Mark it NOT VERIFIED in the worklog with the reason. Never claim a verification that did not run.
- **A prompt cannot be completed fully.** Finish everything that can be finished. Give the prompt the status DONE WITH OPEN PROBLEMS. Commit. Continue with the next prompt. Later prompts build on whatever exists. Adapt them with the same rules.
- **Recovery.** The commit at the end of each prompt is a safe point. Inside this repository you may discard uncommitted changes to return to the last commit. Write a log entry before you do so.

## 4. The only interrupt condition: a catastrophic error

Stop the run only if one of these holds.

1. A required input is missing or unreadable: the scaffold sources, `docs/SPEC.md`, `docs/BINDINGS.md` or a prompt file.
2. The toolchain cannot work and you cannot repair it from inside the repository: the .NET SDK or the `wasm-tools` workload is missing, package restore is impossible, there is no write access, the disk is full.
3. The untouched scaffold does not build at the baseline of P0, for a reason outside the repository.
4. The repository cannot be brought back to a building state, neither by a fix nor by returning to the last prompt commit.
5. Continuing would require an action with effects outside this repository, or an action that cannot be undone: deleting or changing files outside the repository, changing system configuration, rewriting or force-pushing git history, using credentials or paid services. Never perform such an action.
6. Progress cannot accumulate: the worklog or the commits of earlier sessions are gone.

On a catastrophic error:

1. Change nothing further. Do not clean up.
2. Append a `HALT` entry to the Log section of `WORKLOG.md`: the number of the condition, what happened, the exact command and its output, what a human has to do.
3. Set the run status in the State block to `HALTED`.
4. Print the same text as your final message and end.

The following are not catastrophic and never a reason to stop: a failing test, a failed smoke case, a missing browser, performance below a budget, an API that differs from the assumptions, a feature that had to be reduced, a prompt that ends with open problems, uncertainty about what the user would prefer.

## 5. The worklog

Keep one file `WORKLOG.md` in the repository root. Create it at the start of P0 if it does not exist. It is the only notes file of this project. It is also the only memory that survives a session, so write it for a reader who knows nothing about this session.

Write to it continuously:

- when a task starts,
- when a task ends,
- after every failed attempt,
- for every assumption and every decision,
- after every self-test run and every smoke run,
- after every commit,
- before any step that could break the build or discard changes.

Never work on more than one task without writing. Never rewrite or delete entries of the Log section. Commit the worklog together with the work of each prompt.

Structure of the file:

```markdown
# WORKLOG

## State
- Updated: 2026-12-17 14:32
- Run status: RUNNING | HALTED | FINISHED
- Prompt: P3 Server API and viewer
- Task: 5 of 13, in progress
- Last completed: P3 task 4
- Build: server OK, client OK
- Self-test: SUMMARY passed=20 failed=0 notrun=0
- Smoke: 1 passed, 0 failed | NOT RUN: <reason>
- Last commit: <hash> "P2: Core B"
- Open problems: 1
- Next step: <one line that a new session can act on>

## Project state
- Projects and modules that exist:
- Endpoints that exist:
- UI features that are reachable:
- Tests: implemented, passing, failing:
- Verified in a browser / not verified:
- Reductions in effect:

## Status
### P0 Shell and plumbing: DONE
- [x] 1 Baseline
- [x] 2 Verify list
### P1 Core A: IN PROGRESS
- [x] 1 Types.fs
- [ ] 2 Catalog.fs

## Assumptions and decisions
| # | Where | Question | Assumption taken | Alternatives | How to revert |
| --- | --- | --- | --- | --- | --- |

## Deviations from SPEC and BINDINGS

## Tuning changes

## Fallbacks

## Findings for BINDINGS section 9

## Open problems
| # | Where | Symptom | Attempts | Suspected cause | Reduction | Effect on later prompts |
| --- | --- | --- | --- | --- | --- | --- |

## Test outputs
### Last self-test
### Last smoke test

## Prompt reports
### P0

## Log
- 2026-12-17 09:02 P0.1 START baseline build
- 2026-12-17 09:14 P0.1 DONE restore OK, client type check OK, server build OK
- 2026-12-17 10:40 P0.5 TRY 2 MeshView removed from the project file, 14 errors in SceneGraph.fs, RenderPass missing
- 2026-12-17 10:52 P0.5 ASSUME A3 RenderPass moved to LineShader.fs
- 2026-12-17 11:30 P0 COMMIT 3f2a9c1 "P0: Shell and plumbing"
```

Rules for the blocks:

- **State** is rewritten after every task. A new session must be able to resume from it without reading the Log.
- **Project state** is rewritten at the end of every prompt. It describes what exists in the repository now.
- **Status** holds one checklist per prompt with one line per task of that prompt. A prompt is `IN PROGRESS`, `DONE` or `DONE WITH OPEN PROBLEMS`.
- **Prompt reports** get one entry per prompt: tasks done, tests with id and PASS, FAIL or NOT RUN, smoke result, assumptions, deviations, open problems.
- **Log** is append-only, newest entry last, one or two lines per entry. Take the time from the system clock. Entry kinds: START, DONE, TRY, ASSUME, TEST, SMOKE, COMMIT, RESET, HALT.

## 6. End of the run

After P9, set the run status to `FINISHED`, append a section "Final summary" to `WORKLOG.md` and print it as your final message:

- Status of every prompt.
- Self-test result per test id.
- Smoke result per case, or NOT RUN with the reason.
- What was verified in a browser and what was not.
- All assumptions that a human should review, the most consequential first.
- All open problems with their effect.
- How to run the application, the self-test and the smoke test.
