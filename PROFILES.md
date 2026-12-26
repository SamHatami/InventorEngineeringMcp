# Independent validation profiles

A team can version its expectations alongside its add-in. The server evaluates data in memory. It never loads an add-in, runs a command, or authorizes an edit on the strength of a profile.

## A custom command

For a team's export command, pass these two documents as JSON strings in the profile and evidence arguments of evaluate_profile. The example uses synthetic observations. Supply evidence from a trusted runner on the actual test host.

```json
{"schema":1,"name":"part-export","kind":"command","build":"31.20.33400.0",
 "equals":{"command":"Export","filesWritten":1,"undoRestored":true,"openDocuments":0},
 "maximum":{"elapsedMs":5000}}
```

```json
{"build":"31.20.33400.0","value":{"command":"Export","filesWritten":1,"undoRestored":true,"openDocuments":0,"elapsedMs":4200}}
```

Inspect passed and failures. Missing required fields fail. An invalid profile raises a tool error. Use exact JSON equality for selected top-level values, including ordered arrays. Numeric ceilings are inclusive. Extra evidence fields are ignored. Define checks for the properties your team needs. The tool cannot infer unlisted requirements or establish who collected the evidence.

## Drawings

1. Call validation_profiles with no arguments to list templates. The two drawing examples use generated vessel projects. The command example combines Tank close behaviour and a separate native part transaction exercise.
2. Agree on the expected drawing revision, quantities, build and sheet order. Derive a baseline independently and review it in Git. Never generate the passing limits from the same observation being scored.
3. On an authorized private host, call inspect_linked_project. Pass its successful response including build and value to evaluate_profile. Supply a single profile object serialized as a string. For compare_drawings use only the serialized value plus integer arrays dimensions and views.
4. Check every deviation, including extra sheets. Drawing profiles require clean, current inputs with no layout issues, stale views, invalid view references, hidden, detached, overridden or nonfinite dimension values. Unresolved document references can block inspection before a profile runs.
5. Equal counts cannot detect all replacements. A clear bounding box report does not verify title blocks, leader placement, tolerance notation or legibility. Review the drawing itself.

For edits continue through the [linked operator](LINKED.md) with a fresh preview and exact authorization. Compare reopened values and fileEffects independently. A passing profile grants no permissions.

## Review and performance

Review C# with its target interop. T2 and F2 report direct patterns for discarded update results and implicit dependent saves. T1, H1, H2 and V1 flag discarded transaction handles, direct member access in Task.Run lambdas, Close(true) on document parameters and inline event subscriptions. These four are prompts to check context. The [additional checks](knowledge/diagnostics.md) cover discarded results, hidden opens and operations affecting multiple documents or occurrences. They cannot establish ownership, lifetime or thread affinity across methods. Unresolved bindings, dynamic calls and complex delegate indirection can hide defects.

Search performance_evidence for linked, batch or apply. Distinguish the launch-to-exit boundary from the broker operation. Local benchmark records are untrusted and may describe different builds. Measure the actual project before making performance commitments.
