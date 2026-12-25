# Native observations · 25 December 2026

A single workstation ran separate external STA processes against disposable Standard.iam, Standard.idw and Standard.ipt templates. The test identified Inventor by its new process ID, hid that instance and enabled SilentOperation. The source baseline was `198368a6` plus the [probe](../native/Test-InventorContracts.ps1). Both jobs exited 0, finished every step and released the shared licence.

| Host | SoftwareVersion.BuildIdentifier | Job |
|---|---|---|
| 2026.4 | 304435030 | m15-2026-27bb02 |
| 2027.2 | 312334000 | m15-2027-25e23e |

## Results

The following six observations matched in both runs. Confidence is high for these exact fixtures. Each is a single final run per host. None exercises the full Tank command.

| ID | Operation and observed result | Limit |
|---|---|---|
| E1 | Add a user parameter to an empty assembly in a transaction, save a copy, then abort. Count returned to zero. The copy still existed. | File existence only before the next write. |
| E2 | Add OverwriteProbe and save another copy at that same path. Reopen found OverwriteProbe. | Both files belonged to the test. Prompted mode, read-only files, open targets and unrelated IAM identities were not tested. |
| E3 | Rename sheet 1 manually, rename again inside an aborted transaction. The first name and dirty flag survived. Add sheet 2 outside the transaction, Save2(false), close and reopen. Both names persisted. | Demonstrates whole-document persistence. No renderer or view failure was injected. |
| E4 | Double a 25 mm input. Result was 5 cm. Setting Value to 7.5 replaced the dependency with a 75 mm constant. | Numeric user parameter only. |
| E5 | Add non-transacting client graphics, a node and data set to a clean saved part, then delete them. Dirty stayed false. | No primitives, undo-stack count or viewport interaction tested. |
| E6 | Close the part, reopen hidden and call ReleaseReference. Documents.Count stayed at one immediately afterward. | Does not establish later closure or OS lock lifetime. |

### Common output

The two logs matched line by line after removing the unique fixture paths and host headers. The workstation used a decimal comma.

```text
start assembly
assembly created
abort.before=0 after=0 copyExists=True
copy.second=accepted
copy.persisted=OverwriteProbe
start drawing
drawing created
drawing.manualDirty=True rollback=ManualProbe:1 dirtyAfterAbort=True
drawing.reopened=ManualProbe:1,PartialProbe:2
start part
part created
formula=WidthProbe * 2 ul database=5
assigned=75,00000000 mm database=7,5
overlay.before=False added=False
overlay.deleted=False
release.before=1 after=1
observations complete
```

## Reproduction

See the [native checklist](../native/README.md). Historical results were imported from the original test workspace. The probes did not test this server. Each host was started in a separate process. On that machine the registered COM version followed the last host launched. Coordinate version changes and check registration before and after the run.
