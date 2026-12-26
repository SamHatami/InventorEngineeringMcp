# Inventor Engineering live operator

This page covers the standard broker. For the three linked tools use the [separate linked copy operator](LINKED.md).

## Start an authorized session

Use the [build instructions](README.md#install-on-windows). The ordinary MCP process stays available offline. The broker is a separate operator process. This release checks the standard Windows installation of Inventor Professional 2027.2, build 31.20.33400.0. Follow the [site licence and worker rules](native/README.md). Start one isolated, signed-in Inventor session. Verify its PID and open trusted disposable models in one dedicated local directory. Disable competing direct Autodesk MCP registrations in clients for this session. Keep the workstation under exclusive control.

```powershell
$server = 'artifacts/server/InventorEngineeringMcp.dll'
$ownedPid = Read-Host 'Verified Inventor PID'
$folder = Read-Host 'Dedicated folder containing the open models'
dotnet $server --broker $ownedPid $folder
```

Append `--allow-writes` only for an authorized edit session. Wait for Ready on stderr. Use Ctrl+C to stop the broker. It releases its Autodesk adapter and leaves Inventor open. Finish the site's cleanup and licence procedure. After a disconnect check Inventor before restarting. The broker does not retry operations or launch Inventor.

Each client starts its usual stdio server with the same account, elevation and INVENTOR_ENGINEERING_HOME setting. A Windows current-user named pipe serializes requests through a single adapter. A client waits 90 seconds for a reply. On outcome_unknown the edit can still be running and can still save linked copies. live_status returns broker_busy while the broker is occupied and broker_unavailable when none is running. Each preview returns an EditId beside its Ticket. Keep it. Once live_status answers, lastEdit gives the EditId, operation, outcome and completion time of the last edit attempted in this broker session. Only a matching EditId describes your edit. A different ID or null leaves it unconfirmed, because it was refused, is still queued or was followed by another edit. Inspect the document or copies. Refused requests never change lastEdit. The EditId is not a secret and authorizes nothing. Keep the Ticket private. broker_busy needs matching server and operator builds. All processes under that account are trusted peers. The ticket is a one-use capability, not proof of human consent. Avoid concurrent manual edits, external automation, untrusted add-ins, rules and models. The preflight and edit are separate Autodesk calls. There is no atomic rollback.

| MCP tool | Example input | Result |
|---|---|---|
| live_status | `{}` | PID, build, edit permission, last edit outcome, scoped open filenames and discovered Autodesk names |
| inspect_live_document | `{"file":"Test.iam"}` | Document info and occurrence states including subcomponents, up to 100 pages. Incomplete counts fail |
| preview_parameter_change | `{"file":"Test.ipt","parameter":"ProbeLength","mm":25}` | Before and after, Ticket and expiry. A successful preview supersedes the last across clients |
| apply_parameter_change | `{"ticket":"<Ticket>"}` | Recheck, edit, update and verify the nominal model value. Leaves the document dirty and unsaved |
| live_history | `{"limit":20}` | Most recent 1–100 local and imported observations |

Use leaf names for already open IPT, IAM and IDW files. Output can include private reference paths and untrusted model text. Review what the client may send to its model provider. Discovery is informational. Only seven [Autodesk operations](https://help.autodesk.com/cloudhelp/ENU/ADSKMCP-InventorMcp/files/inventormcp_tools.html) are callable internally. The standard broker has no general forwarding, script execution, iLogic management, open, close or save operation.

Edits require a single active writable clean up-to-date standard part without references, iPart membership or additional model states. Use a healthy nominal millimetre user parameter with a literal expression and a simple ASCII identifier. Inputs are positive whole mm through 100000. Review the exact preview and obtain authorization. A matching ticket expires after two minutes and is consumed before rechecking the file timestamp, parameter and document. Check the returned JSON **ok** field. On failure, lost response or missing evidence inspect the document manually before any further work. Never automatically repeat a write. Verification covers the parameter and document update status. Validate geometry and dependent behavior separately before saving.

## Share observations

Each completed live request records elapsed milliseconds including broker wait, outcome, operation, build when known, UTC and a random ID in the local SQLite store. It excludes names, paths, expressions and raw diagnostics. This is diagnostic evidence, not a durable transaction log. Interrupted clients can miss a receipt. No automatic uploads.

```powershell
dotnet $server --export-evidence observations.jsonl
# Review the new file and transfer it through an approved private channel.
# At the receiving workstation
dotnet $server --import-evidence observations.jsonl
```

Export creates a new file containing the latest 10000 local observations. Imported observations are excluded from onward exports. Import accepts canonical records only, validates the fields and commits the batch together. Duplicate IDs with identical data are harmless. Conflicts abort the transaction. The transfer is unsigned. Treat imported data as untrusted. Use live_history for readback. The contribution inbox and rules remain separate. Use the contribution procedure for reusable conclusions.

The reviewed fixture batch in [evidence](evidence/2027-2-broker.jsonl) is available through Git. Import into an isolated test profile to reproduce the acceptance check. No database or CAD files are needed for the transfer.

## Repeat the live test

Only in a verified private worker with a bounded timeout, empty ready Inventor session and site lease, run the following with local Python and pywin32. Python is limited to creating disposable COM fixtures, driving the test clients and independent readback. No Autodesk Python execution tool is used.

```powershell
python native/test_broker.py $ownedPid $folder
```

The test creates a fresh subdirectory and isolated evidence profile. It leaves the host and fixture cleanup to the owning worker. On failure check for open fixture documents and outstanding adapter processes. See [acceptance](ACCEPTANCE.md) for measured coverage.
