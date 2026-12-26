# Linked model changes in v2.0

Use this operator when one feature-driving length must change in a **private copy** of an Inventor project with a single top-level assembly. It checks the part, assembly and projected drawing before saving. For in-memory work on an already open document, use the [standard broker](LIVE.md).

## Build and start

Install the [stdio server and tests](README.md#install-on-windows) first. Use the same revision of the server and operator. The operator requires the 2027 public interop at the standard Program Files location. No Autodesk binary ships in Git.

```powershell
dotnet restore Linked --locked-mode
dotnet build Linked -c Release --no-restore
dotnet publish Linked -c Release --no-build -o artifacts/linked
dotnet Tests/bin/Release/net10.0-windows/Tests.dll artifacts/server/InventorEngineeringMcp.dll --review-linked Linked/DocumentSet.cs
```

Follow the [site worker and licence procedure](native/README.md). Start one isolated, empty, signed-in Inventor Professional 2027.2 session on build 31.20.33400.0. Stop the standard broker first. Disable competing raw Autodesk clients. Use a dedicated test account or exclusive workstation. The current-user pipe trusts clients under the same Windows account. Leave the host untouched while the operator runs.

**Start with an empty private host.** On the first valid preview the operator opens the first copied IAM in case-insensitive path order, checks its current state, the loaded paths and references, closes without saving and verifies zero documents before the IDW. Recovery follows the same sequence on fresh copies. The preview reports this cost as `startupMs` (zero for a repeat preview). A cold drawing-first session previously produced AcPal.dll faults at shutdown on the test workstation. Verify exit codes and application errors even when the file checks pass.

Use only trusted, disposable models with no external automation. Opening a document can run installed add-ins or embedded rules. Reference checks happen after opening. This operator does not sandbox Inventor. Choose a local folder with one IDW, the parent IAM, any nested IAM files and all referenced IPTs together in the same folder. The IDW must reference the IAM. Only top-level assembly and target-part views are supported. Avoid unrelated files, external references, unresolved references, iParts, Content Center parts, substitute states and child files with multiple model states. For a multi-state parent follow the additional requirements below. Use clean files in the current format.

```powershell
$ownedPid = Read-Host 'Verified Inventor PID'
$source = Read-Host 'Dedicated local folder containing the complete set'
dotnet artifacts/linked/Linked.dll --copy-and-save $ownedPid $source
```

Startup creates a fresh run directory inside the supplied folder and copies the CAD files. Wait for Ready. The operator owns the Autodesk adapter. Its C# STA worker attaches to the verified process through COM for the linked operation. The ordinary MCP process only sends requests and stores observations. Production uses no Python or iLogic tool.

## Managed private sessions

For automated startup, leave Inventor closed. Reserve the site licence and exclusive worker first. Use a signed-in workstation and trusted disposable inputs as above. The operator owns the new process. No MCP request can start or terminate Inventor.

```powershell
dotnet artifacts/linked/Linked.dll --managed $source
```

Wait for the private path and Ready PID. The operator checks the installed build, the process handle and executable, the COM window PID, [Ready](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Application_Ready.htm) and zero documents. Use the batch commands below. A stop command, closed stdin or ten minutes waiting for a client ends the managed session. An active COM operation has to finish. Keep the site watchdog. The operator calls [Quit](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Application_Quit.htm) only after confirming its own empty session. Check for the clean exit message and process exit code zero. If ownership or emptiness cannot be verified, inspect the reported PID. Never kill by name. Release the site reservation when safe.

For a pending run use `dotnet artifacts/linked/Linked.dll --managed-recover $incompleteRun`. This checks the source manifest before launching a fresh host. A new preview and authorization are required. The PID-based commands still leave shutdown to the host owner.

### Inspect before editing

Call `inspect_linked_project` with `{}` after live_status and before preview. It reads a private set, checks local reference closure, counts files, occurrences, drawing sheets, views and dimensions, and reports dirty documents, required updates, deferred updates, stale views and detached or overridden dimensions. It checks the copy fingerprint again after closing without saving. These are point-in-time observations. Investigate health flags and review drawing content separately. The tool neither grants an edit ticket nor validates engineering design. The pending marker remains on inspection-only copies. After a preview or consumed write the inspection is refused to protect the active plan.

An installed add-in may write additional files during an explicit CAD save. The Tank add-in was observed creating a .tank recovery file inside the private output directory. Review side effects before using a result. The ordered save list covers the operator's CAD writes. It does not certify external metadata or regenerate the add-in's design inputs.

### Drawing layout checks

Inspection returns `layout`. Linked previews and verified edits include `Layout` in each measurement. Each warning identifies a one-based Sheet and Index. For textOverlap, Other identifies the second dimension. Index means the view number for viewOutside and the drawing dimension number for textOutside or textOverlap. DepthMm is maximum edge overrun or the smaller overlap extent. Compare indices only within one unchanged sheet structure.

The operator measures [view left](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/DrawingView_Left.htm), [top](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/DrawingView_Top.htm), width and height against the sheet. It compares [dimension text range boxes](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/DimensionText_RangeBox.htm) on the same sheet with each other and with the sheet boundary. A penetration above 0.01 mm is reported to 0.01 mm precision. New or deeper warnings block a linked change before the first save. The reopened warnings must match the measured change.

On multi-sheet drawings the operator visits and [updates each sheet](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Sheet_Update.htm) and restores the active one. If the reopened drawing still requires updates and sheets report only [unknown or current status](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/DrawingSheetStatusBits.htm), it activates the sheets again and requires the pending flag to clear without another save. At least one assembly view must have a different projected endpoint signature. A size change alone is insufficient. A real change involving only hidden geometry or closed curves without endpoints can therefore be rejected.

A bounding box can overlap while the glyphs remain legible. Review flagged sheets manually. The check excludes drawing borders, title blocks, leaders, general notes, view-to-view interference and design compliance. A clean result does not certify a drawing.

## Reuse a host for independent variants

Use the same workstation reservation and one empty private PID. The operator command is `dotnet artifacts/linked/Linked.dll --batch $ownedPid $source`. Start with the procedure below. After a successful verified Apply, record the output folder, then type `next` in the operator console. Wait for a new private path and run the entire preview and authorization procedure again. Type `stop` to end the broker. The host owner remains responsible for closing Inventor and releasing the reservation.

Each run starts from the original source manifest, never the previous output. A new copy has its own pending marker and ticket. The process keeps the adapter and Inventor warm while closing documents between requests. No document objects or model measurements are reused across jobs. A repeat job reports zero startupMs. An early advance returns Not verified. Busy means a request is executing. A source change stops advancement. After an uncertain save inspect the pending copy and follow recovery below. No MCP call advances a batch.

A machine-wide named mutex prevents a second linked operator from creating copies while one is running. It does not reserve a licence or prevent unrelated programs from launching Inventor. Coordinate exclusive work with the site queue. The broker checks its PID and host count on each request. Linked work checks again before editing and before each save. These checks cannot prevent a competing launch during an individual COM call. If exclusivity is lost, inspect the run before retrying.

## Agent procedure

1. Call `live_status`. Check `linkedCopies` and `linkedFiles`. The standard in-memory write flag stays false in this mode.
2. For nested models prepare the all-level structured BOM and an attached linear dimension tracking the requested length. Call `preview_linked_change` with the exact IPT leaf name, a driving model parameter name and positive whole millimetres. Example input for the test fixture is `{"file":"SUP-LEGS.ipt","parameter":"d0","mm":1100}`. Never infer the meaning of d0 on another model. The current expression must be a positive numeric mm or cm literal or zero. The requested range is 1 through 100000 mm.
3. Review the baseline measurements, output directory and ordered save list from the target part through each dependent assembly to the drawing. Obtain authorization for that exact change. Any new preview invalidates the previous ticket. Tickets expire after two minutes.
4. Call `apply_linked_change` once with `{"ticket":"<Ticket>"}`. Check the JSON success flag and all three receipts for verification, save and reopen. Keep the output directory from the preview. Only one apply can enter the editing phase per broker. Stop with Ctrl+C, inspect the output, then follow site cleanup. There is no automatic replacement of originals.
5. For failure or lost contact, inspect Inventor and the private output. Never retry a write automatically. Individual saves can succeed before a later step fails. Keep the incomplete directory isolated and follow the recovery procedure below.

## What verification covers

The operator checks file contents and timestamps, resolves loaded documents against the copy set, rechecks baseline measurements and rejects dirty inputs. It checks [Update2](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Document_Update2.htm) results in dependency order. A successful edit must change solid volume in the part and assembly and change an assembly projection. Feature and constraint health must be current. Every drawing view must report [UpToDate](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/DrawingView_UpToDate.htm) and [IsUpdateComplete](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/DrawingView_IsUpdateComplete.htm).

It calls [Save2(false)](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Document_Save2.htm) separately on the copied IPT, each ancestor IAM from child to parent, then the IDW. It closes the drawing, requires zero loaded documents and opens the drawing again. The reopened parameter, volumes, view extents, curve counts and sorted endpoint signatures must match the measured change. Endpoint coordinates and extents are rounded to 0.00001 cm on the sheet. Scalar comparisons allow 1e-7 times the larger of one and the first magnitude in the reported units.

The operator finds one top-level assembly from the reference graph. Every model file must belong to it. For a shared subassembly, count [item quantities](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/BOMRow_ItemQuantity.htm) through every structured path. A single-state change with a structured BOM must propagate the part volume delta multiplied by the sum of those extended quantities. This requires additive solids with count-based quantities. Ancestors are updated and saved once each, ordered by the size of their transitive reference sets. The structured [BOM](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/BOM_StructuredViewFirstLevelOnly.htm) must already be enabled at all levels for nested files. The check compares row paths, filenames, [item quantities](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/BOMRow_ItemQuantity.htm), multiplied quantities through the hierarchy and total quantity text. Merged assemblies, promoted structured rows, unmerged rolled-up structured rows, overridden quantities and structures that omit files are rejected. Flat single-state models use the enabled first-level structured view when available. They can omit structured BOM data. An empty Bom array means it was not checked.

For a merged row the operator enumerates [component definitions](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/BOMRow_ComponentDefinitions.htm) and accepts distinct local IPTs with normal occurrences. Each file gets a line with the same Key, Merged flag, RowQuantity and Total. Count the shared row once. Quantity is per file and Extended includes parent multiplication. The structured view counts unsuppressed occurrences under the immediate parent. Parts-only counts leaf occurrences from the root. Missing contributors or a sum different from the row quantity block the change. These checks cover ordinary count-based parts only.

Apply reports elapsed milliseconds in `timings` for the state audit, drawing preflight, edit and updates, comparisons, save and close, and reopened verification. Multi-state preflight audits the top IAM directly using the preview's assembly path, then remeasures the current drawing before editing. The broker history measures the whole call separately.

Drawing dimensions must be [attached](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/DrawingDimension_Attached.htm), visible in value and free of model-value overrides. For nested edits a linear dimension must track the old and new length. The operator compares sheet, index, dimension type and [model value](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/DrawingDimension_ModelValue.htm) after reopening. Linear values are in cm. Matching by index and value cannot prove feature identity. The check does not evaluate arbitrary display text, GD&T, parts-list layout or manufacturing correctness.

A signature cannot certify every curve or annotation. A valid edit with unchanged volume or no visible assembly change is deliberately rejected. Use separate engineering checks before releasing any design. The [sanitized history](LIVE.md#share-observations) records operation timings and outcomes. Detailed geometry stays in the client response.

## Multi-state parent assemblies

These edits affect a **shared physical part** across all parent configurations. The operator does not author per-state overrides. Review every state in the preview. Require the primary state on top-level drawing views. The parent may have ordinary custom states with suppressed occurrences. Keep the referenced files together and enable the structured BOM at all levels and the [parts-only BOM](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/BOM_PartsOnlyViewEnabled.htm). Use ordinary additive components with integer quantities and no assembly cuts through the edited feature.

Inventor can load a [model-state factory and member](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/ModelStates_Overview.htm) for one parent path. The operator checks both and uses the factory for the save graph. It updates stale members before checking the drawing. It opens the copied parent separately to [activate](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/ModelState_Activate.htm) each state and discards activation changes. This audit runs during preview, preflight and after reopening. It verifies active state names on both BOM views, reconciles parts-only counts against extended hierarchical counts, and compares each state's quantities before and after the edit. The state volume delta must agree with the shared part volume delta times the occurrence count. Unverified copies stay pending if the post-save audit fails.

## Review the files after Apply

The preview ticket covers the private tree, including files below subdirectories. Changes in file names, last write times or content between preview and Apply invalidate the ticket. Inspect the cause before requesting another preview. Reparse points and trees deeper than 32 subdirectories are unsupported.

After the models close and reopen successfully, the operator compares file snapshots and requires a content change for every approved save. Any other created, removed, touched or changed IPT, IAM or IDW outside OldVersions prevents verification. This check occurs after writing. Inspect the pending copy if it fails.

Read `fileEffects` in the Apply response or the matching private `.ie-output.json` array. Each entry gives the relative path, change (created, modified, touched or removed), and before and after SHA-256 values. A missing file has a null digest. Require the verified marker as well as the receipt.

- **cad** covers the approved saves.
- **backup** covers files under OldVersions. Inspect retention and disk use separately.
- **companion** covers other changes. Check whether each file belongs with the edited model before distributing anything. An add-in can create a recovery file even though only CAD files appeared in the preview.

Snapshots show net changes inside the private directory through the final comparison. They exclude the operator's subsequent receipt and marker writes, transient files, empty directories, external writes and later changes. They cannot establish who wrote a file, validate companion contents, or protect against concurrent interference. Keep the workstation exclusive. Keep filenames, hashes and receipts private.

## Recover an interrupted run

Every new run starts with a local `.ie-pending` manifest of the source CAD filenames and SHA-256 digests. Only a successful reopen comparison and unchanged source set allow the operator to rename the marker to `.ie-verified`. This indicates successful validation at that time. It does not certify later changes. Treat missing or pending markers as unverified. Keep manifests private.

Stop the old broker and check for open documents before starting another job. In a verified empty worker use the incomplete run directory as the last argument.

```powershell
dotnet artifacts/linked/Linked.dll --recover $ownedPid $incompleteRun
```

Recovery checks the source folder immediately above the run against its saved manifest. A mismatch or verified run blocks recovery. The operator makes a fresh sibling copy and leaves the failed one untouched. Obtain a new preview and authorization. No prior ticket is reused and no edit is automatically replayed. A partial set is never merged into the originals. This is application-level recovery, with no guarantee against disk failure or concurrent modification.

## Run the regression suite

Build the standard server, tests and linked operator from one revision. Use the site queue, licence lock and watchdog on an idle Windows test workstation. The suite itself starts private Inventor sessions. Do not start Inventor beforehand. Use a generated six-part Tank benchmark directory with the matching V12 reopen-control IAM. Create a separate writable scratch directory.

```powershell
python -u native/regression.py $fixtureSource $scratchDirectory
```

Use `--paired-batch` on a prepared unmerged two-state folder to compare three fresh hosts with three edits in one host. Use `--case branch` on the six-part source for a three-level graph with the same child placed directly and through a carrier. The runner exercises the standard 51-occurrence case, flat Tank, nested Tank with a managed failure, and two-state Tanks with separate and merged part numbers in both BOM views. It uses separate preparation and validation processes for nested and multi-state models, checks fixture hashes and requires exit code zero for every normal session. The local results.json records each case and elapsed seconds including host startup and shutdown. Use `--case merged` for a targeted run or `--benchmark-repeats 3` with an already prepared two-state input folder for repeated isolated trials. Detailed logs can contain private paths. Do not publish raw logs.

Only during an authorized destructive test on an exclusive disposable worker, append `--include-host-loss`. This adds three launches for fixture preparation, interruption and recovery. The interruption case stops at a local test-only checkpoint after the IPT save. The supervisor verifies its own process handle, window PID, exact nine-file document set, active drawing and pending marker before forcibly terminating that private host. The next launch recovers into fresh copies and verifies the reopened result. The MCP tools expose no host termination command. Recovery remains an operator decision outside this test. Never reuse interrupted files as valid inputs.

## Repeat the acceptance case

Use a verified empty private worker and a generated V12 reopen-control benchmark with the matching six IPTs. The project-specific CAD files are excluded from Git. The test harness uses local Python and pywin32 solely for fixture construction and independent checks.

```powershell
python native/test_linked.py $ownedPid $fixtureSource $scratchDirectory
# In a separate empty worker session
python native/test_nested.py $ownedPid $fixtureSource $scratchDirectory
# Offline rejection tests
pwsh -File Tests/Test-Recovery.ps1
```

The test creates a fresh five-view drawing from the supplied model, runs two SDK clients and checks invalid, stale and replayed tickets. It verifies source hashes, untouched part hashes, four-instance volume propagation, projected curve changes and independent COM readback. The worker must handle cleanup and licence release even after a failure.
