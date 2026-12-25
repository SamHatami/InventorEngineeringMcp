# Operator-run native probes

The MCP process never executes this script. It is an optional reproduction fixture for [E1–E6](../knowledge/native-evidence.md). It starts an isolated Inventor instance, saves and overwrites disposable files and leaves them in a new GUID directory. Running a different major release can change the registered COM server. Record registration before and after the test and coordinate the next job.

Use Windows PowerShell 7 in STA mode with matching Inventor interop, an idle licensed workstation, disposable templates and a fresh scratch directory. In shared environments acquire the site licence and queue first. Use the site watchdog with a bounded timeout. Never target a user session. Only close a process verified to belong to the run.

```powershell
pwsh -NoProfile -STA -File native/Test-InventorContracts.ps1 -Year 2026 -Scratch artifacts -CompileOnly
```

The example only compiles. After ownership checks, run without the final switch for native observations. Repeat for 2027 separately. Compare the output against each recorded result including the reopened contents. Exit status alone does not establish a match. Record version, build, template, exact revision and failures. Inspect retained files before cleanup. Restore the shared lease when the verified private process has exited.
