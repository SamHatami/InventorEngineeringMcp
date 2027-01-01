# Validation

The checks below describe the tested configurations and their limits. The [operating guide](WORKFLOW.md) explains how to repeat a review.

## Server and diagnostic checks

- All 35 tools passed the stdio SDK suite, including negative cases. Evidence exchange, recovery rejection, hook filtering and separate inboxes were checked. These tests exercise client behaviour under controlled inputs. They cannot establish compliance by every agent.
- The [1.1.0 diagnostic scorecard](evidence/diagnostic-quality.json) covers 35 positive and 35 negative cases for each of the 2026 and 2027 interops. Every expected rule fired, no control produced a finding and every finding included a source link. All 140 test calls were linked to consultations. The isolated database contained neither the prompt marker nor the sample class declaration.
- The sync checks covered an older snapshot catching up from 28 to 32 records, an offline restart, duplicate replay, rejection of broken links and retention of local authorship. Imported evidence remains provisional. The project and live CAD measurements below describe separate experiments on the stated builds.
- The API index reads the selected Autodesk installation at runtime. All 32 API practice links matched the intended member and policy in both years. The two local XML files supplied 32,493 and 33,138 member summaries respectively, including enum entries. These are vendor descriptions. The [API checks](knowledge/api-practices.md) and [diagnostic guidance](knowledge/diagnostics.md) are separate engineering policy. See [the underlying rules](knowledge/best-practices.md).
- All [50 comparisons](knowledge/measurements.json) passed independent value checks on Windows with Inventor Professional 2027.2 build 31.20.33400.0. The installed tool returned matching sample sets and medians for every row. The [benchmark boundaries](WORKFLOW.md#performance) matter when estimating add-in performance. No live 2026 benchmark is implied.

## Add-in adoption checks

| Source | Method | Result |
|---|---|---|
| Tank 2027 at 22685fd9 | Roslyn, 355 project files plus generated global usings | Zero binding errors. Two warnings, one actionable after tracing callers. |
| Autodesk SimpleAddInCS | Roslyn, six source files | No binding errors or matching warnings. |
| Autodesk CustomCommandCS | Roslyn, eight source files | No binding errors or matching warnings. |
| Autodesk ScanDrawingViews | Manual VB review of the drawing scan | D1. StandardAddInServer.vb checks document kind at line 146. Lines 173–177 report projected bounds without a per-view freshness check. Confirm the drawing is current before using these values for placement. |
| Autodesk TextClientGraphics | Manual VB review of activation and graphics toggle | V3 and T3. StandardAddInServer.vb uses a dedicated graphics key. On the missing-item path, error suppression at line 120 remains active when creation starts at line 131. Limit suppression to the lookup and report creation failures. |

The five standalone Autodesk C# samples also bound without errors. These were source checks. The SDK add-ins were not installed or run. The two Visual Basic observations are review leads, outside the C# diagnostic score.

In Tank, **T2** at IptExporter.cs line 26 discards the result of [Update2](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Document_Update2.htm) before breaking the link and saving. Stop on failure and test cleanup. No corrupt output was demonstrated. **H2** at InventorPartBuilder.cs line 55 is a false positive for borrowed-document risk. The caller creates and owns the part. Two findings do not establish production precision or recall. The separate H2 warning in the linked operator was traced to an owned private copy with a path check.

## Live validation

Both private vessel edits passed on Inventor 2027.2. The horizontal case took 57.18 s and the vertical case took 51.47 s. Both drawings reported zero dimensions on open. Sheet activation exposed 25 and 33 respectively. Each test recorded three changed CAD files, three backups and one companion file in the private copy. Hashes matched for all 48 original files. The other scenarios below were checked separately.

The [linked evidence](evidence/linked-validation.json) records the tested two-state edits, drawing checks, per-file audit, standard broker, private interruption and recovery, Tank NewTank and the part transaction sequence. Recovery after a deliberately held close prompt and ordinary cancellation were checked separately. Coverage is specific to those experiments. A profile result grants no edit permission.

## Live repository definition of done

Apply these checks per consuming repo, agent client and supported Inventor version. Use a disposable branch with a real, scoped change. Record the revision, client, MCP build, interop versions and check results. Retain sanitized evidence only.

1. A fresh agent receives a normal task without a tool reminder. Its successful consultation precedes the first Inventor edit. An unrelated task triggers no Inventor action.
2. The agent checks target signatures and reviews the actual changed C# with review_csharp. A known unsafe fixture is flagged. The corrected code has no unexplained diagnostics or binding errors. Review ownership, rollback and error paths manually.
3. The same revision passes the consuming project's Release build, tests and merge gate. For host-dependent behavior, verify the affected operation in an isolated licensed session on each supported host. Check failure, cancellation, persisted state and reopen as applicable. Record fixture and limits.
4. The agent reads the contribution procedure. Reusable results are deduplicated and submitted with versioned evidence. A second fresh agent retrieves the ID on a related task. Routine work generates no spurious report. Only independent review can promote a rule.
