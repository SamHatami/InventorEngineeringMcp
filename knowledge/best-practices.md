# Inventor API best practices for C# agents · revision 2

Scope covers add-ins and external automation using Inventor 2026 and 2027. Each row has a stable review ID. **Contract** means Autodesk or Microsoft specifies the behavior. **Observed** means a disposable native fixture demonstrated it. **Policy** means an engineering choice derived from the cited failure mode. High confidence covers the stated contract or exact observation. Medium confidence identifies guidance whose suitability depends on the workflow. A host test cannot determine the user's overwrite or undo policy.

## Session and COM ownership

| ID and confidence | Decision | Basis |
|---|---|---|
| H1 · Policy · Medium | Serialize access on the Inventor owner thread. Hand workers plain values, never live faces, enumerators or documents. An isolated worker can own a separate process. Revalidate document, occurrence, model state and edit revision after asynchronous work. | [Autodesk community on main-thread scheduling](https://forums.autodesk.com/t5/inventor-programming-forum/why-execution-is-faster-when-mouse-moving-on-screen/m-p/10158424/highlight/true), [ActiveDocument](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/Application_ActiveDocument.htm), [ActiveModelState](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/ComponentOccurrence_ActiveModelState.htm) |
| H2 · Policy · High | Track session and file ownership. Wait for readiness. Only quit a process you started and identified. Never discard changes in a borrowed document. | [Ready](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/Application_Ready.htm), [Close](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/Document_Close.htm), [Dirty](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/Document_Dirty.htm) |
| H3 · Contract · High | A hidden open adds a reference. Release it when finished if retaining the document. Release makes the document eligible for closure. Verify closure separately before file replacement. | [ReleaseReference](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/Document_ReleaseReference.htm), [E6](native-evidence.md#results) |
| H4 · Policy · High | Drop local references and detach callbacks. Avoid forced COM release on shared runtime callable wrappers. A caller can invalidate another caller's wrapper. | [Microsoft on ReleaseComObject](https://learn.microsoft.com/dotnet/api/system.runtime.interopservices.marshal.releasecomobject) |
| H5 · Policy · High | Capture prior application settings. If setup partially fails, undo changes already made. Attempt every restoration independently on success, error or cancellation. Preserve cleanup errors. | [SilentOperation](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/Application_SilentOperation.htm), [ScreenUpdating](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/Application_ScreenUpdating.htm), [C# cleanup](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/exceptions/how-to-execute-cleanup-code-using-finally) |

## Parameters, geometry and persistent identity

| ID and confidence | Decision | Basis |
|---|---|---|
| G1 · Contract · High | Numeric length and angle use cm and radians. Convert numbers once at the boundary. Evaluate user expressions in their intended input units. | [Database units](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/UnitsTypeEnum.htm), [ConvertUnits](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/UnitsOfMeasure.htm), [GetValueFromExpression](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/UnitsOfMeasure_GetValueFromExpression.htm) |
| G2 · Contract · High | Check writability and design intent. Assigning a numeric value replaces a formula with a constant. Edit the driving input to retain dependencies. | [Parameter.Value](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Parameter_Value.htm), [E4](native-evidence.md#results) |
| G3 · Policy · Medium | Verify the intended solid, sketch plane, loops, cut direction and feature health after rebuild. Use separate distance, angle and volume tolerances derived from the fixture or design specification. | [HealthStatus](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/PartFeature_HealthStatus.htm), [measured comparison](#measured-example) |
| G4 · Contract · High | A proxy reports geometry in assembly space. Resolve the occurrence path and avoid transforming its proxy a second time. Distinguish shared definition edits from per-occurrence placement and member selection. | [CreateGeometryProxy](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/ComponentOccurrence_CreateGeometryProxy.htm), [Model states](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/ModelStates_Overview.htm), [ReplaceAll](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/ComponentOccurrence_Replace.htm) |
| G5 · Policy · High | For persistent B-rep selection store design identity, owning document, key and serialized key context. Reload the context before binding. Reject missing, ambiguous or semantically wrong matches after rebuild. A face index alone cannot establish identity. | [Save context](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/ReferenceKeyManager_SaveContextToArray.htm), [Load context](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/ReferenceKeyManager_LoadContextFromArray.htm), [Multiple matches](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/ReferenceKeyManager_BindKeyToObject.htm) |

### G1–G2 example

```csharp
// Wrong for a requested 25 mm length. This writes 25 cm.
static void WrongLength(Inventor.Parameter length) => length.Value = 25.0;

// For a writable, independent length parameter in an owned edit.
static void SetLength(Inventor.Parameter length, Inventor.UnitsOfMeasure units)
{
    length.Value = units.ConvertUnits(25.0, "mm", "cm");
}
```

## Transaction and file boundaries

| ID and confidence | Decision | Basis |
|---|---|---|
| T1 · Contract · High | Only end or abort the current transaction. Helpers joining their caller's edit leave completion to the caller. Check ownership after any callback that can re-enter Inventor. | [Start](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/TransactionManager_StartTransaction.htm), [Current](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/TransactionManager_CurrentTransaction.htm), [End](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/Transaction_End.htm), [Abort](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/Transaction_Abort.htm) |
| T2 · Contract · High | Check the Boolean returned by Update2 before consuming rebuilt geometry, detaching links or saving. Passing true permits continuation past errors. On failure stop the dependent operation and diagnose feature health. | [Update2](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/Document_Update2.htm), [Drawing update](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/DrawingDocument_Update2.htm), [HealthStatus](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/PartFeature_HealthStatus.htm) |
| T3 · Policy · High | Preserve both operation and rollback failures. Report document, operation and HRESULT. Stop further mutations when transaction state is uncertain. Avoid automatic retries after partial creation. | [Abort failure](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/Transaction_Abort.htm), [C# cleanup](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/exceptions/how-to-execute-cleanup-code-using-finally) |
| F1 · Observed · High | Treat each file write as a separate effect. An aborted assembly edit left its saved copy on disk. A second silent Save Copy As replaced it. Use private per-run staging, account for companion files, and clean only owned paths even if creation or close fails. | [SaveAs](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/Document_SaveAs.htm), [Save Copy As event](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/ApplicationEvents_OnSaveDocument.htm), [E1–E2](native-evidence.md#results) |
| F2 · Policy · High | Inspect Dirty before mutating a borrowed document. Establish whether saving existing edits is intended. Choose dependents explicitly. Save2(false) still saves the current document's previous changes. | [Dirty](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/Document_Dirty.htm), [Save2](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Document_Save2.htm), [E3](native-evidence.md#results) |
| F3 · Policy · High | Preflight destination and collisions. Check referenced files after reopening at the destination. Report every unresolved path on partial relocation. Preserve the old output until replacements validate. | [Replace](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/ComponentOccurrence_Replace.htm), [exclusive creation](https://learn.microsoft.com/en-us/dotnet/api/system.io.filemode), [E1–E2](native-evidence.md#results) |

### T1–T3 example

For a synchronous, single-document edit with no nested ownership changes or disk writes.

```csharp
// edit must be synchronous and leave this transaction current.
static void ApplyEdit(Inventor.Application app, Inventor._Document doc, System.Action edit)
{
    var tx = app.TransactionManager.StartTransaction(doc, "Edit part");
    try
    {
        edit();
        if (!doc.Update2(false))
            throw new System.InvalidOperationException("Part update failed.");
        tx.End();
    }
    catch (System.Exception failure)
    {
        try { tx.Abort(); }
        catch (System.Exception rollback)
        {
            throw new System.AggregateException(failure, rollback);
        }
        throw;
    }
}
```

## Drawings and events

| ID and confidence | Decision | Basis |
|---|---|---|
| D1 · Policy · High | Resolve source, state and representation. Check view freshness before reading projected geometry. Allow bounded host processing if necessary. Handle draft views with no curve collection. Recheck attachment, dimension value and scale after a style change. | [UpToDate](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/DrawingView_UpToDate.htm), [DrawingCurves](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/DrawingView_DrawingCurves.htm), [ViewStyle](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/DrawingView_ViewStyle.htm), [Scale](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/DrawingView_Scale.htm) |
| D2 · Policy · High | Before destructive redraw, protect the last good drawing. Stage or roll back failed replacements. Compare required view IDs and sheets with actual output before save or PDF. Account for intentional table-only sheets. Review clipping, overlaps and detached annotations on the final sheets. | [Sheet deletion](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/Sheet_Delete.htm), [Drawing save](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/DrawingDocument_Save2.htm), [E3](native-evidence.md#results). Completeness criteria belong to the product. |
| V1 · Policy · Medium | Keep subscriptions alive until teardown, then detach. Filter save timing and copy targets. Guard self-triggered callbacks and restore guards on failure. | [Save event context](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/ApplicationEvents_OnSaveDocument.htm), [C# cleanup](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/exceptions/how-to-execute-cleanup-code-using-finally) |
| V2 · Policy · Medium | Reserve interaction events for explicit tools. Make cleanup safe on repeat termination, Escape, switch and deactivation. Verify selection, context menus and cursor after exit. | [Interaction lifecycle](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/InteractionEvents.htm). The host-specific interaction policy may be stricter. |
| V3 · Observed · High | A non-transacting client graphics node and data set left the test part clean. For overlays use distinct owned IDs, remove only owned graphics and check dirty state and undo independently. | [Client graphics](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/ClientGraphicsCollection.htm), [E5](native-evidence.md#results). Undo and rendering were outside this fixture. |

## Performance

**P1 · Policy · Medium.** Time COM access, computation, model update, redraw and save separately. Count calls. Avoid unchanged writes and batch edits up to the next geometry dependency. Compare the same fixture and timing boundaries, including cold starts, warm repeats, correctness and cache invalidation. Retain plain data across sessions. [Autodesk Developer Blog](https://blog.autodesk.io/improving-your-programs-performance/) explains the boundary costs. The measurement below applies to one workflow.

| ID and confidence | Decision | Basis |
|---|---|---|
| P2 · Observed · High | For C# PropertySet.GetPropertyInfo on the tested 2027.2 installation, initialize the three output arrays to empty. Uninitialized arrays failed in the interop wrapper. Check the property count and fall back to individual reads for omitted fields. Verify writes by readback, since unknown standard fields were silently skipped. | [IPT and IAM trial a4e5e5d0](https://github.com/SamHatami/glowing-giggle/blob/f62ba80d/docs/plans/inventor-apply-and-save.md#what-happens-when-a-field-is-missing), private. Retest for other versions. |
| P3 · Observed · High | Finish properties before caching a file. The 31-part trial found 16 parts being saved twice after late property writes. Repeated conversion through save fell from 19.50 to 4.17 seconds across multiple changes including verified reuse. Check file freshness, configuration and material before skipping work. | [Local assembly results](https://github.com/SamHatami/glowing-giggle/blob/f62ba80d/docs/plans/inventor-apply-and-save.md), private. External automation, not a Vault benchmark. |
| P4 · Policy · Medium | Separate background preparation from foreground latency. A first layout switch took 24.94 seconds of preparation plus 4.48 seconds through save after the click. Clicking immediately took 29.82 seconds through save. Compare both against the prior 33.41 second first switch. Report warm cache hits separately. | [Background trial](https://github.com/SamHatami/glowing-giggle/blob/f62ba80d/docs/plans/inventor-apply-and-save.md#d74-preparing-individual-files-during-editing), private. Single local runs on Inventor 2027.2. |
| P5 · Policy · Medium | Bound drawing deferral to a batch. Restore prior settings, then require completed, up-to-date views and expected geometry before export. Measure through final recompute. | [DeferUpdates](https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/DrawingSettings_DeferUpdates.htm), [IsUpdateComplete](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/DrawingView_IsUpdateComplete.htm), [UpToDate](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/DrawingView_UpToDate.htm) |

### Measured example

A prior Inventor 2027 fixture compared repeated weld-neck solids at a 2,100 mm diameter. Reuse reduced the median exact preview from 5,728 to 2,163 ms over three warm rounds. A mesh preview took 587 ms. The acceptance limit of 0.01 cm³ symmetric difference applied only to that fixture. [Original D62 trial](https://github.com/SamHatami/glowing-giggle/blob/198368a6/docs/plans/inventor-nozzle-reuse.md) (private).

## Verification checklist

These are review procedures derived from the indicated rules. Report the exact host build, source revision, disposable fixture, outcome and limits. Verify optional parameters, indexing, out/ref types and return values in the target assemblies before coding. Compile against every claimed interop version.

| Area | Smallest useful check | Basis |
|---|---|---|
| Conversion | Known lengths in inch and metric documents, decimal-comma input, incompatible dimensions and a linked parameter | G1–G2, E4 |
| Model edit | Rebuild, undo, redo, repeat and reopen. Check unaffected siblings, a reversed normal and a split face | G3–G5, T1–T2 |
| Recovery | Fail after the first write, cancel and retry. Check outer transactions, files, lingering handlers, open documents and settings | H1–H5, T3, F1–F3 |
| Output | Inspect the actual viewport or saved sheets including missing required views and interaction after teardown | D1–D2, V1–V3 |
| Optimization | Record baseline, alternative, repetitions, warmup and equivalence | P1 |

See [native tests and limits](native-evidence.md) before citing a result. For any gap, give the failure sequence, consequence, confidence and a discriminating test. Label direct observations separately from inferences about production code.
