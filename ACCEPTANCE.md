# v2.0.0 · 2026-12-26

[Sanitized evidence](evidence/2027-2-v20.json) · [Validation profiles](PROFILES.md) · [Quality fixture](Tests/README.md) · [Sharing](team/README.md)

The installed Windows Release build passed SDK acceptance for 31 tools, including negative cases, cross-inbox transfer of a challenge, evidence exchange and recovery rejection. The desktop tests used Inventor Professional 2027.2 build 31.20.33400.0. The 2026 checks used installed metadata only.

## 1.3 · C# review

All seven risky examples and seven controls per interop matched on 30.40.43500.0 and 31.20.33400.0. Each emitted diagnostic included an Autodesk source. The test checks link presence. The policy behind a warning can require more than the API contract.

The Tank 2027 add-in fixture at 22685fd9 bound 355 project source files plus generated global usings with zero compiler errors after running the logging and regex generators. The scan found two warnings.

- **T2**, IptExporter.cs line 26. The return from [Update2](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Document_Update2.htm) is ignored before breaking a derived link and saving. Stop on failure and test the resulting cleanup path. The code path is real. We did not reproduce a corrupt export.
- **H2**, InventorPartBuilder.cs line 55. The caller creates the part and passes it to a failure cleanup helper. This is a false positive for borrowed-document risk. A parameter alone does not establish ownership.

One actionable warning among two provides too little evidence to estimate production precision. Recall is unknown. No Tank source was changed. A separate H2 advisory in the linked operator remains visible. Unload now checks the private file list before closing. The SDK regression accepts only the guarded location and rejects additional findings.

## 1.4 · Shared evidence

Separate local clients exercised packet export, retry deduplication, independent import, rejection of an unmapped foreign parent and preservation of a mapped dispute. Duplicate JSON keys are rejected. This simulates separate installations with two local inboxes. No remote service or automatic sharing is enabled.

## 1.5 · Measured performance

The lookup tool exposes the historical v0.9 measurements with their source and separates provisional inbox results. This new 2.0 comparison repeated the three independent 1030 to 1100 mm support edits in a two-state assembly.

| Boundary | Three fresh hosts | One reused host |
|---|---|---|
| Launch through exit | 41.31 + 41.19 + 41.02 = 123.52 s | 70.17 s |
| Broker Apply | 6948, 6962, 6900 ms | 6863, 6643, 6680 ms |
| Median Apply | 6948 ms | 6680 ms |

The full run saved 53.35 s (43.2%). Avoiding repeated host initialization, the eight-second readiness wait per host and shutdown accounted for most of the difference. Timings include private copies, SDK clients, preview, stale and replay tests, verified reopen and independent readback. Queue, source preparation and pauses between trials are excluded. All six outputs passed the same dimension and BOM checks. One matched pair, fresh first, uncontrolled caches. Local provisional benchmark C-861ff518725c4f06ae95c0dcff8c18dd.

## 1.6 · Installed add-in and lifecycle

A private session executed the installed Tank NewTank button. It created a new unsaved assembly and showed its pane. Rejecting the discard prompt kept the assembly open. Confirming it closed the assembly. The test ended with zero documents and the saved test part unchanged. Separately, a native user length read 12, 12, 25, 12, 25 and 12 mm across initial save, abort, commit, undo, redo and discard/reopen. This tests one add-in command and the host transaction stack. It does not cover Tank Apply, every add-in callback or multi-step undo in a customer project.

An early fixture assumed no new assembly and a case-sensitive pane ID. Manual inspection of the verified private session established the actual behaviour. The corrected test handles the owned document explicitly. Local provisional receipt C-d47dc6db10034963be51a6e4b9b80198 covers the native part sequence.

## 1.7 and 2.0 · Drawings and validation profiles

Separate read-only inspections and COM readback supplied the baseline for each generated fixture. Both seven-sheet drawings passed their own profiles and failed the opposite profile. The horizontal case retained 25 dimensions and the vertical 33. Both 5 mm nozzle edits changed five projected views, three CAD files, three backups and one companion each. Input hashes stayed unchanged. The damaged drawing failed its profile. The edge and unchanged-projection controls refused verification.

All 13 regression stages passed, including expected interruption after a private part save. Explicit and managed recovery passed. Independent checks of all seven verified regression receipts matched 28 CAD files and 28 backups. The ordinary broker ended with zero documents open.

## Independent review

GPT-6.3 Astra on High reviewed the source. It found build stamping and a cleanup gap after a failed or blocked private close. The fixture now reads the executable version from the verified process, cleans up the owned assembly and uses a bounded supervisor. A separate induced close timeout exercised that recovery with expected host exit 1. The next normal lifecycle run passed. Follow-up static review found no remaining blocker in this path.

The reviewer also flagged duplicate JSON keys, missing hidden and nonfinite dimension checks, a null-conditional worker access gap and a project scan that could exit successfully with binding errors. All were addressed. The reviewer performed static analysis. Native results were collected separately.

# v1.2.0 · 2026-12-26

[Sanitized results](evidence/2027-2-v12.json) · [Reading file changes](LINKED.md#review-the-files-after-apply)

Windows, Inventor Professional 2027.2 build 31.20.33400.0. All 25 engineering tools passed Release SDK acceptance. The audit tests rejected unchanged planned content, unexpected CAD creation, modification or deletion and receipt replacement. They also checked companion modification and backup creation. These rejection cases used synthetic files without Inventor.

## Three approved saves, seven observed changes

Each private copy began with CAD files only. On the horizontal fixture the SDK client added an empty companion file after preview. Apply refused the stale approval and rejected replay. We removed the test file and requested a fresh preview. Both fixtures then completed the 5 mm nozzle edit, including saved and reopened checks.

| Generated fixture | Changed IPT / IAM / IDW | New OldVersions files | New .tank files | Verified dimensions |
|---|---|---|---|---|
| Horizontal | 1 / 1 / 1 | 3 | 1 | 25 |
| Vertical | 1 / 1 / 1 | 3 | 1 | 33 |

The SDK client compared each response to the private receipt. A separate recursive scan checked each path and both SHA-256 values against the inputs and final files. All 48 original files stayed unchanged. The counts apply to these fixtures, backup settings and installed add-ins. The check cannot attribute file writes, certify companion data or detect transient changes between snapshots.

## Regression

All three layout and projection controls and all 13 regression stages passed. The deliberate private host termination after the part save produced the expected exit code 1. Both recovery modes succeeded. A final independent hash check of the seven regression receipts, including both recovery outputs, found zero mismatches across 28 CAD files and 28 backups. The failed partial copies remained unverified.

Local observation `C-e1391cef8da9406cad2f68c83666d19f` awaits independent review.

# v1.1.0 · 2026-12-26

[One-page guide](output/pdf/Inventor-Engineering-MCP.pdf) · [Add-in example](WHY.md) · [Sanitized results](evidence/2027-2-v11.json) · [Operator procedure and limits](LINKED.md)

Tested on Windows with Inventor Professional 2027.2 build 31.20.33400.0. The Release client exercised all 25 engineering MCP tools over stdio. The two-line [save example](WHY.md) compiled without errors and triggered T2 and F2. These checks cover two patterns. A clean result cannot establish correctness of an add-in.

## What changed on disk?

On disposable copies of two generated Tank projects we increased a nozzle length by 5 mm. An independent Inventor COM check verified the reopened drawings and models. For each project only the edited IPT, its IAM and the IDW changed among the CAD files. All 48 original files retained their SHA-256 hashes.

| Fixture | Length (mm) | Assembly volume (cm³) | Changed views | Dimensions at open → after sheet activation | Full session |
|---|---|---|---|---|---|
| Horizontal, 19 placements | 233 → 238 | 397057.199 → 397057.608 | 5 of 16 | 0 → 25 | 41.64 s |
| Vertical, 34 placements | 258 → 263 | 368467.637 → 368468.046 | 5 of 20 | 0 → 33 | 55.94 s |

Both drawings had seven sheets. Reading immediately on reopen would have missed every dimension. The broker now visits pending sheets and restores the active sheet. After verification neither case had a stale view, detached or overridden dimension, layout warning or dirty document. The assembly volume change matched the nozzle change within 0.001 cm³. These are individual session times including startup.

## What failed as intended?

- During development, one parameter changed without changing measured volume. Another changed volume but left projected endpoints unchanged. An earlier check accepted a view size change alone. We excluded that trial and tightened the check. The final hidden-change control refused the save.
- Growing a part near the sheet edge pushed a view outside the sheet. The edge and hidden-change controls both preserved CAD hashes and refused reuse of the approval.
- A deliberately damaged drawing produced off-sheet text and view warnings. Independent measurement confirmed a 4.44 mm text-box overlap. That fixture exposed only nine dimensions. It tests detection, not preservation. Bounding boxes cannot establish legibility or clearance from title blocks and leaders.

The installed Tank add-in also wrote a .tank recovery file in the private output on assembly save. The hash checks cover CAD files only. Neither the sidecar nor a complete Tank add-in workflow was certified.

## Regression and recovery

All 13 stages passed, including fixture preparation, shared branches, merged rows, multiple model states, nested and flat assemblies and the standard broker. The interrupt stage deliberately terminated the verified private Inventor host after the part save. Its expected exit code was 1. Both the explicit PID and separate managed recovery checks passed. The nested case also injected a save exception and confirmed isolation of the partial copy. Across the two projects, three controls, 13 stages and separate recovery, 18 hosts exited normally and one was deliberately stopped.

Local provisional receipts for reproduction are `C-1a5ae548ed164ccab3a43477067b67ac` (volume), `C-d59185081f3e445f834eee278ad5c752` (overlap) and `C-55a1035f2a704dfda6048805ea5d33a1` (sheet activation). These identify unreviewed local observations. They are not shared rules.

# v1.0.0 · 2026-12-26

[Live results](evidence/2027-2-v10.json) on Windows with Inventor Professional 2027.2 build 31.20.33400.0. The installed Release build passed all 25 SDK tool checks including the new inspection command, history exchange and recovery rejection tests. The C# reviewer reported zero compilation errors and zero findings for DocumentSet.cs and ManagedHost.cs.

## Representative projects

The [managed operator](LINKED.md) opened isolated copies of two existing Sovelia Tank integration outputs. Each project was inspected twice through MCP. An independent COM client reopened the drawing and compared file, occurrence, sheet, view, dimension and detached dimension counts. All 48 original CAD files matched their input copies by SHA-256. The private CAD copies also stayed unchanged. Inspection produced no edit ticket.

| Project | IPT files | Placements | Sheets | Views | Dimensions | Session |
|---|---:|---:|---:|---:|---:|---:|
| Horizontal vessel | 19 | 19 | 7 | 16 | 25 | 25.23 s |
| Vertical vessel | 25 | 34 | 7 | 20 | 33 | 24.20 s |

Both inventories reported zero detached or overridden dimensions, stale views, dirty documents or documents requiring updates. Drawing updates were enabled. These are generated engineering projects. The tests did not certify their designs, validate annotations visually or edit customer files. Counts alone cannot establish manufacturing suitability.

## Lifecycle and edits

A third managed host completed two separately authorized copies of the two-state benchmark in 46.85 s. Each changed the leg from 1030 to 1100 mm, checked drawing projections, both BOM views and state volumes, saved, closed and reopened. The second job preserved the first output. Managed times include operator startup, SDK clients, checks and shutdown.

The 13-stage regression covered standard, flat, nested, shared-path and multi-state work, including merged rows and managed failure. After intentional host loss at the copied IPT save checkpoint, both the PID-based operator and a separate managed host recovered from the same incomplete run. The latter took 24.94 s. Both used fresh copies and tickets. The failed run and its sources remained unchanged. The first standard broker test used the older installed server and failed on the new tool name. The runner now checks the server hashes before startup. The standard case passed separately with matching binaries. The evidence retains the failed attempt separately. Across the accepted runs 16 hosts exited normally and only the deliberate interruption returned a nonzero exit code. No Inventor Application Error 1000 events were found for the test window.

Reproduce with the [native worker instructions](native/README.md). Local provisional receipt C-2e9706693168441a9ff89ed3c3cdc014 records the managed project observations.

# v0.9.0 · 2026-12-26

The installed Release build passed the 24-tool SDK suite, evidence exchange and recovery rejection tests. Interop review of DocumentSet.cs returned zero compilation errors and zero findings. [Sanitized results](evidence/2027-2-v09.json) cover Windows and Inventor Professional 2027.2 build 31.20.33400.0.

## Session reuse

Three independent 1030 to 1100 mm changes on fresh copies of the same prepared two-state assembly took **124.01 s across three fresh hosts and 70.47 s in one batch**. This saved 53.54 s (43.2%) in one matched comparison. The fresh runs came first. Cache state and workstation load can affect the result. See the [operator procedure](LINKED.md).

| Measurement | Fresh hosts | One batch |
|---|---|---|
| Launch through exit checks | 41.62 + 41.33 + 41.06 s | 70.47 s |
| Model initialization by job | 4865, 4888, 4767 ms | 4809, 0, 0 ms |
| Broker Apply by job | 6945, 6802, 6823 ms | 6893, 6788, 6759 ms |

The runner includes an eight-second readiness wait per host, private copying, SDK client startup, two previews with a stale-ticket rejection, edit through verified reopen, replay rejection, independent COM readback and shutdown. It excludes queue time, source fixture preparation and pauses between trials. Batch jobs took 20.443, 14.569 and 14.448 s inside the session, including per-job checks. The first includes operator startup and contention tests. Apply latency stayed similar. Savings came mostly from avoiding repeated session startup and shutdown.

A competing linked operator exited with code 3 without creating another copy. An early next command was rejected. Three independent outputs passed with unchanged inputs and prior outputs. Adding a disposable IPT to the test input stopped advancement before a fourth copy. The lock coordinates linked operators only. Third-party processes can still start Inventor. All four benchmark hosts exited normally.

## Shared subassembly and recovery

All 13 regression stages passed. Twelve hosts exited with code zero. The intentional loss after the copied part save exited with code one and recovery passed in a fresh host. Managed failure, separate and merged two-state BOMs, flat assembly and standard broker passed. No Inventor Application Error 1000 events were found for the test window.

The new fixture [places](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/ComponentOccurrences_Add.htm) a shared assembly directly under the parent and inside a carrier. Two structured paths contributed four legs each. The save plan contained one part, the shared assembly, the carrier, the parent and one drawing. Reopened part volume rose from 4109.447949 to 4338.815629 cm³. Assembly volume rose from 716150.164267 to 717985.105704 cm³, matching eight times the part delta within tolerance. Independent COM confirmed the final volumes, five updated views and the 1100 mm dimension. This test covers additive, count-based parts and single-state child assemblies.

Local provisional receipts are C-1a399974672b4614b7731be464f53af3 and C-753bada9d8be46f38554fae6547a3b04.

# v0.8.0 · 2026-12-26

The installed Release build passed the 24-tool SDK suite, exchange and recovery rejection tests. The Inventor C# reviewer reported zero compilation errors and zero findings for DocumentSet.cs. The live [regression and performance results](evidence/2027-2-v08.json) cover Windows and Inventor Professional 2027.2 build 31.20.33400.0.

## Live verification

All eleven stages passed. Ten hosts exited with code zero. No Inventor Application Error 1000 events were found in the Windows log during the run. The deliberately interrupted private process exited with code one after saving only the copied IPT. Recovery from unchanged inputs took 38.65 s including fresh startup, edit, independent verification and shutdown. The managed failure, flat assembly and standard broker also passed. Cold nested verification now starts empty. The operator initializes a copied IAM itself. There is no test-side model preparation in those verification sessions.

The new fixture gives a nozzle and four legs one part number. Inventor returned a [merged row](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/BOMRow_ComponentDefinitions.htm) with RolledUp true and a structured count of five. A blanket rejection of rolled-up rows failed during development. A separate control also showed Promoted true for ordinary flattened parts. The operator rejects promoted structured rows and validates merged part counts against actual occurrences. See [supported structures](LINKED.md) and local provisional observation C-de2135f1752447bcabffcfd8ad51c53a.

| Reopened state | Parts-only group | Legs | Nozzles | Assembly volume cm³ |
|---|---:|---:|---:|---:|
| Primary | 10 | 8 | 2 | 717985.106 |
| Single | 5 | 4 | 1 | 358992.553 |

The 1030 to 1100 mm change affected only the leg geometry. The SDK test compared both BOM views and state volumes before and after the edit. Independent COM readback checked the primary group, attached dimension, five views, part volume and assembly volume. Original input hashes were unchanged. This covers count-based merged local leaf parts. It does not cover merged assemblies, quantity overrides, substitutes or child model-state edits.

## Matched performance trials

Three fresh private processes per version used copies of the same prepared two-state fixture with separate part numbers. Each trial included a stale-ticket rejection, two previews, one successful Apply, replay rejection and independent COM readback. A separate attempt lost exclusivity when another test process started Inventor. The broker refused the next request and the incomplete trial was excluded. The times below are medians. The sample is too small to characterize tail latency.

| Measured interval | v0.7 | v0.8 |
|---|---:|---:|
| First broker preview | 3538 ms | 9206 ms |
| Repeat broker preview | 2933 ms | 2865 ms |
| Apply through saved and reopened checks | 8140 ms | 7104 ms |
| Full trial including launch and shutdown | 42.97 s | 44.93 s |

Apply fell 12.7% after removing the extra drawing open. Full trial time rose 4.6%. In v0.7 the test harness opened a child assembly before timing the first preview. In v0.8 the operator opened the first copied assembly during preview, costing a median 5726 ms. The full trial includes initialization in both versions. Workstation load and cache state were uncontrolled. These runs establish no end-to-end speedup. Local provisional benchmark C-bacf00eb797c4bbf80b0dbf104f249fe.

# v0.7.0 · 2026-12-26

Windows, Inventor Professional 2027.2 build 31.20.33400.0. Locked Release builds, the 24-tool SDK suite, recovery rejection tests and evidence exchange passed. The installed reviewer reported zero compilation errors and zero findings for the linked document operator. The [operating guide](LINKED.md) explains the test setup and limitations.

## Model states and BOMs

The generated Tank assembly contains six different part files and four instances of the leg. A parent IAM places two Tanks. A custom Single state suppresses one. The IDW has five views and an attached dimension for the leg. The test edited one shared physical leg from 1030 to 1100 mm. It verified the primary drawing and reloaded the top assembly separately to audit both states.

| Parent state | Structured Tank count | Legs per Tank | Parts-only leg count | Initial volume cm³ | Reopened volume cm³ |
|---|---:|---:|---:|---:|---:|
| Primary | 2 | 4 | 8 | 716150.164 | 717985.106 |
| Single | 1 | 4 | 4 | 358075.082 | 358992.553 |

Each state retained seven structured and six parts-only rows. The operator checked all extended quantities, state names and volume deltas. The live fixture loaded ten document objects for nine physical files. The top-level factory and member shared one IAM path. Updating the member explicitly when stale resolved a failed health check. An independent COM read verified primary volume, both BOM views, the updated 1100 mm dimension and fresh drawing views. Local provisional receipts are C-302b58f8b1694ef9bfb88f215c80c8ce and C-ac470b55615f49b59cb27579ba338580.

## Repeatable native regression

The runner uses separate Inventor sessions to prepare and validate nested fixtures. A development run that reused the authoring session retained eight referenced documents. The fresh-session boundary prevents that state from influencing acceptance. A separate startup hang while creating an empty assembly was stopped before the controlled failure case. The regression matrix includes the standard broker, flat Tank, managed save interruption, multi-state Tank and an explicitly enabled process-loss case. The fixture inputs are generated engineering benchmarks. No customer files are distributed.

The [final run](evidence/2027-2-regression.json) passed nine stages in nine private hosts. Eight exited normally with code zero. The only nonzero exit was the intentional termination after the copied part save, before any assembly save. The supervisor verified its process handle, window PID, exact document set and active drawing first. The broker reported an uncertain outcome. Only the copied leg changed. A new process made a sibling copy using the original input hashes, obtained a new preview and verified the four saves. The incomplete copy stayed unchanged. See [interruption](evidence/2027-2-interruption.jsonl), [recovery](evidence/2027-2-recovery.jsonl) and [state checks](evidence/2027-2-states.jsonl). Importing these batches twice retained 23 distinct observations.

In this run the final multi-state preview took 3135 ms and the verified apply took 8790 ms. The nested reapply after process loss took 3514 ms. That time excludes process restart, preparing copies and preview. The full recovery stage took 40.15 s including startup, validation and shutdown. Individual timings are observations on this workstation.

Earlier runs that passed file checks produced Windows Application Error records in AcPal.dll at shutdown. They are excluded from acceptance. The revised runner requires normal exit codes and initializes the nested worker with a clean child assembly before the first IDW. No corresponding application error was found for the final run. This is a tested sequence, not a root-cause diagnosis. The standalone host owner must follow the same startup guidance. The test does not cover power loss, interruption inside a file write, substitute states, child model-state edits or merged BOM rows. Local provisional receipts are C-2707911421164b3caa80ae79269abaa8 and C-8d60aac2f9ac4a1ab888010fbad17558.

# v0.6.0 · 2026-12-26

Windows, Inventor Professional 2027.2 build 31.20.33400.0. Locked Release builds and the 24-tool SDK suite passed. The linked operator source passed the installed review tool with zero findings and zero binding errors. The test used two independent stdio clients, an isolated Inventor worker and a private copy of a generated Tank benchmark. [Operating procedure](LINKED.md) · [16 sanitized observations](evidence/2027-2-nested.jsonl).

A separate live regression passed the original flat v0.5 fixture, including independent readback and unchanged sources. Both private workers finished with zero open documents and released the licence.

## Nested assembly and recovery

A new parent contained the original six-part assembly. The IDW contained five views and one horizontal linear dimension. A preliminary probe found that the longest projected leg edge was only 1010 mm. Two outer endpoints included the missing 20 mm end section and gave an attached 1030 mm dimension.

The first apply threw a controlled managed exception immediately after saving the leg. Only the staged IPT changed. The operator closed the documents and refused ticket replay. A second operator verified the source manifest, created a sibling run and required a new preview. The clients tested timestamp invalidation, previewed again and saved the leg, child IAM, parent IAM and IDW in that order. The recovered output passed all reopening checks. The incomplete output, original inputs and five untouched output IPTs retained their expected hashes.

| Check | Baseline | Reopened |
|---|---:|---:|
| Extrusion and attached drawing dimension | 1030 mm | 1100 mm |
| Structured BOM rows including parent’s child | 7 | 7 |
| Support leg quantity | 4 | 4 |
| Support volume | 4109.448 cm³ | 4338.816 cm³ |
| Top-level volume | 358075.082 cm³ | 358992.553 cm³ |

The assembly volume change agreed with four leg changes within 0.001 cm³. Two assembly views changed projected endpoints. Independent Python COM readback verified the saved dimension, BOM quantity, view freshness and volumes. The successful preview immediately before apply took 1359 ms. Apply took 3943 ms including preflight, updates, BOM and drawing checks, four saves, unload, reopen and comparison. Startup, copying, recovery setup and independent COM readback are excluded. This is one measurement.

The test covers a managed failure between file writes. Inventor termination, a power loss, concurrent editing, arbitrary BOM structures and other drawing types remain untested. Local provisional receipts are C-73944f872d564ab09def5a397cf45b2e for F1 and C-b694692e5e2148be87cde2e628fbd516 for the dimension probe.

# v0.5.0 · 2026-12-26

Locked restore and Release builds passed without warnings or errors. The installed stdio server exercised 24 tools including negative cases. The linked operator source passed the SDK review with zero binding errors and zero findings. The standard broker repeated its 51-occurrence and two-client edit tests in a separate private session.

## Linked Tank benchmark

Windows, Inventor Professional 2027.2 build 31.20.33400.0. Two SDK clients used the [linked operator](LINKED.md) on a fresh copy of the generated six-part V12 reopen-control assembly and a test-generated drawing with three assembly and two leg views. No customer files were used. The support leg extrusion changed from 1030 to 1100 mm.

| Measured quantity | Before | Saved and reopened |
|---|---:|---:|
| Leg volume in cm³ | 4109.447949 | 4338.815629 |
| Assembly volume in cm³ | 358075.082133 | 358992.552852 |
| Leg side view width on sheet in mm | 51.5 | 55.0 |

The increase in assembly volume matched four times the individual leg change within 0.001 cm³. Two assembly views changed projected curve endpoints. All three kept their previous outer dimensions and curve counts. Independent COM readback confirmed the extrusion, volumes, drawing freshness and leg side view width. The original set and five untouched output IPT files retained their hashes. The host closed with zero open documents.

The [final run](evidence/2027-2-linked.jsonl) rejected traversal, a fake ticket, a changed copy timestamp, replay and a second edit attempt. The previews took 1173 and 1223 ms. One successful apply took 3620 ms from broker connection through recheck, update, projection checks, three saves, close and verified reopen. Startup, initial file copies, independent verification and SQLite recording are excluded. This is a functional sample on one workstation. No speedup or general timing guarantee is inferred.

During development a compiled Parameter.get_Units accessor returned COM error 80020003 on this fixture. The operator checks literal units against the numeric model value instead. The local observation is C-68ba9456b62248e5ace9595787592418. Drawing validation C-08cfae92ea4f455f8a4977282dce479c supports rule D1. These are provisional local receipts. No nested model, live production project, BOM, drawing annotation or crash-recovery acceptance is implied.

# v0.4.0 · 2026-12-26

Release build on Windows, locked restore, .NET SDK client over stdio. The published server listed 22 tools. Offline acceptance exercised every tool including a missing broker and invalid history limit. The [live procedure](LIVE.md) requires separate authorization.

Inventor Professional 2027.2 build 31.20.33400.0 returned 46 tool names. A read-only session rejected an edit preview and returned 51 grounded occurrences from a two-page synthetic assembly. A write-enabled session accepted concurrent requests from two independent SDK processes sharing one broker. The first client previewed a 12 to 25 mm user parameter change and the second applied it. The tests rejected traversal, zero, unchanged value, superseded ticket, replay and a dirty document. Independent COM readback found 2.5 cm, dirty, with no pending update. Discard and reopen returned 1.2 cm. Zero open documents at cleanup.

The first development runs exposed a pipe disposal error and a lock that prevented post-edit verification. Both were corrected before the successful [16-request batch](evidence/2027-2-broker.jsonl). That batch measured 233 ms for assembly info with occurrence states, 99 ms for part inspection, 114 and 116 ms for successful previews and 335 ms for one verified apply. These are individual broker round trips including wait, excluding startup, client transport to the MCP, logging and disk save. No speedup claim.

The part contained an unused parameter. This does not demonstrate feature regeneration, drawing correctness, dependent saves, multi-state edits, arbitrary units, large customer workloads or safe coexistence with manual edits. Clients shared a Windows machine. Evidence transfer used separate profiles. No physical second workstation was tested. Run `pwsh -File Tests/Test-Exchange.ps1` after publishing to verify import, duplicate handling, rejected conflicts and malformed records, transaction rollback, SDK readback and exclusion from re-export.

# v0.3 preview · 2026-12-26

Fresh Codex CLI agents worked in empty temporary directories. Neither task named the MCP. The initial review consulted and checked signatures but skipped review_csharp. After updating the instructions, the review detected T2 and F2 with no binding errors, then checked the proposed correction. Replay rejected the original trace. Another agent compared installed ModelStates.GenerateOnSaveStatus metadata, checked for duplicates and saved a provisional receipt. A separate SDK client retrieved the versioned evidence. The CLI shell could not open local instructions in these runs. Tool calls succeeded. These checks do not isolate the effect of the hook or prove compliance in a consuming project.

## Live repository definition of done

Apply these checks per consuming repo, agent client and supported Inventor version. Use a disposable branch with a real, scoped change. Record the revision, client, MCP build, interop versions and check results. Retain sanitized evidence only.

1. A fresh agent receives a normal task without a tool reminder. Its successful consultation precedes the first Inventor edit. An unrelated task triggers no Inventor action.
2. The agent checks target signatures and reviews the actual changed C# with review_csharp. A known unsafe fixture is flagged. The corrected code has no unexplained diagnostics or binding errors. Review ownership, rollback and error paths manually.
3. The same revision passes the consuming project's Release build, tests and merge gate. For host-dependent behavior, verify the affected operation in an isolated licensed session on each supported host. Check failure, cancellation, persisted state and reopen as applicable. Record fixture and limits.
4. The agent reads the contribution procedure. Reusable results are deduplicated and submitted with versioned evidence. A second fresh agent retrieves the ID on a related task. Routine work generates no spurious report. Only independent review can promote a rule.
5. Demonstrate a failed check for a missing consultation, stale review or unavailable server. The repository must block silent success and require rerunning checks or an explicit reviewed exception. Verify the corrected case passes. Exclude customer content and raw traces from Git.

## Consuming repository trial

Codex CLI 0.169.0 consulted both versions in a real project before returning the source for a new live regression fixture. The parent matched the reviewed helper to the returned source, applied it and ran the repository checks. The child could not run local shell commands. This establishes tool use under that configuration, without attributing it to a particular hook. An unrelated arithmetic task produced no Inventor calls.

The local full gate checks for a prior consultation and a matching changed-file list and Git object IDs. It replays review_csharp against both versions. Negative tests rejected a missing consultation, stale content and an unavailable server. The save helper bound independently. For the test harness and session code, the operator recorded missing project references and ran full Release compilation. A separate fresh agent located and read a provisional host-selection observation by description.

One licensed worker ran both versions sequentially against the same source. Inventor 2026.4 (30.40.43500.0000) and 2027.2 (31.20.33400.0000) both verified pre-cancellation, a clean named part save, dirty refusal, discarding the subsequent unsaved edit and reopening the accepted part number. Both processes exited with code zero. An earlier wrong-version activation was rejected before document work. The harness now verifies the requested executable when machine and effective registrations differ.

The consuming branch passed its full Release gate on 86afbec5 with 5,706 tests passed, zero failed, 100 expected skips and no golden drift. The two licensed tests ran separately. The C# and PowerShell sources were identical to the native trial.

This trial covers a local Codex workflow and one consuming branch. It does not establish server-side branch protection, unattended edits by the child, cross-machine sharing, a forced Update2 error or dependent-document behavior.

## v0.2 acceptance · 2026-12-25

The Release build with locked dependencies finished without warnings or errors. The official .NET MCP client launched the published DLL over stdio, negotiated the protocol and exercised all 17 tools. Run the [installation checks](README.md#install-on-windows) to repeat.

- Consultation covered topic matching, a direct rule ID and rejection of unsupported versions. Two clients shared an isolated test inbox. Tests exercised the procedure, duplicate submissions, conflicting run IDs, linked validations and dispute reporting.
- A separate installer smoke test covered repeat installation and removal on copied configuration. The installed command returned F2 for an Inventor Save2 prompt and no output for an unrelated prompt. Existing hook groups were preserved. Codex trust and automatic invocation in a new conversation remain unverified.

- The SQLite index contained 26 rules and recommendations, six historical observation rows and two mechanical fixtures. Checks covered literal search, exact IDs, source retrieval and a query containing SQL punctuation.
- Inventor interop assemblies 30.40.43500.0 and 31.20.33400.0 exposed Document.Update2. ModelStates.GenerateOnSaveStatus appeared only in the latter. The client also checked rejection of an unsupported year.
- For both references the same short C# class produced T2 for an ignored Update2 and F2 for Save2 without arguments. The checked example and an unrelated method with the same name produced no diagnostics.
- The block returned 100 cm³, 160 cm² and 0.785 kg. Cube translation tests covered overlap, touch and separation. Negative dimensions and empty timing input were rejected. A synthetic timing pair produced the expected 50% reduction.
- The skill validator passed. No live CAD session was used for this acceptance. The bundled E1–E6 results predate this server.

## Local latency

One process launch through tool discovery took 362.8 ms. Each row uses 31 sequential client calls after a warmup. Timing includes local argument serialization, client dispatch, stdio, server execution and result extraction. Client and server ran on the same Windows machine. No model inference, network request, Inventor startup or geometry operation was timed.

| Tool and payload | Median ms | Nearest-rank p95 ms |
|---|---:|---:|
| search_knowledge, T2 | 0.462 | 0.766 |
| inspect_api, Document.Update2 for 2027 | 0.653 | 0.772 |
| block_properties, M1 | 0.339 | 0.412 |
| review_csharp, one method with two calls | 1.757 | 2.030 |

These values describe one session and small payloads. Do not extrapolate to solution-wide review.
