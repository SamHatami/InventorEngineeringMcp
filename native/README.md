# Operator-run native probes

The MCP process never executes this script. It is an optional reproduction fixture for [E1–E6](../knowledge/native-evidence.md). It starts an isolated Inventor instance, saves and overwrites disposable files and leaves them in a new GUID directory. Running a different major release can change the registered COM server. Record registration before and after the test and coordinate the next job.

Use Windows PowerShell 7 in STA mode with matching Inventor interop, an idle licensed workstation, disposable templates and a fresh scratch directory. In shared environments acquire the site licence and queue first. Use the site watchdog with a bounded timeout. Never target a user session. Only close a process verified to belong to the run.

```powershell
pwsh -NoProfile -STA -File native/Test-InventorContracts.ps1 -Year 2026 -Scratch artifacts -CompileOnly
```

The example only compiles. After ownership checks, run without the final switch for native observations. Repeat for 2027 separately. Compare the output against each recorded result including the reopened contents. Exit status alone does not establish a match. Record version, build, template, exact revision and failures. Inspect retained files before cleanup. Restore the shared lease when the verified private process has exited.

## Managed operator acceptance

Prepare a dedicated local scratch directory with three subfolders. M9-HX-201 and M9-PX-101 contain the flat CAD file sets from the generated horizontal and vertical Tank examples. Each must contain exactly one IAM, one IDW and all local IPTs. The benchmark subfolder contains the unmerged two-state input prepared by the multi case in regression.py. Copy only top-level CAD files. Never distribute models or raw logs.

Within a reserved exclusive Windows worker run `python -X utf8 -u native/managed.py <scratch>` with pywin32 and assertions enabled. Start without Inventor running. The linked operator starts a fresh process for each project and one for the two edits. Require three PASS lines, clean shutdown messages and successful exit. Only the test harness uses Python. To check managed recovery, run the full [linked regression](../LINKED.md) with the explicit host-loss option under the same safeguards in a separate worker run. Its managed recovery record lives below host-loss in a separate results.json. The 13 entries in the outer results file exclude that extra process.

For v1.1 run `python -X utf8 -u native/managed.py <scratch> --vessels` and `python -X utf8 -u native/managed.py <scratch> --layout-control` under the same reservation rules. The first requires the matching generated vessel revisions. It changes NOZ-N1.ipt d1 by 5 mm from 233 or 258 mm in independent private copies. Expected reopened volumes come from independent in-memory measurements on those exact fixtures. Parameter names are fixture-specific. Never apply these assumptions to a different design.

For v1.2 the same vessel command also checks the file audit. The horizontal case creates an empty temporary companion after preview, requires stale and replay rejection, removes only that test file, and requests a fresh preview. Both cases compare the Apply response to the private receipt, then independently enumerate the run tree and verify relative paths and before/after hashes. The comparison excludes the operator's own markers and receipt. Preserve only counts in shared evidence. These fixtures assume a clean copy before preview.

The control run deliberately moves dimension text and a view in one clone. A separate clone starts with a view 0.2 mm inside the sheet edge. Growing the leg must fail the layout check before any save. The final control changes a nozzle length with no projected endpoint change and expects rejection. Preserve the log and results locally. Do not treat any control outputs as production models.
