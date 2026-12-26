# Working with Inventor Engineering MCP

The server runs locally. Autodesk product years and build numbers below identify the test environment.

## Adoption

1. Ask the agent to consult on a specific task and retain the consultationId. A hook suggestion by itself does not count as a consultation.
2. Check inspect_api for exact runtime signatures. Use api_reference to check a type and member on a named year, for example `{"year":2027,"type":"SheetMetalComponentDefinition","member":"HasFlatPattern"}`. Use search_api_constraints to search across types, for example `{"year":2027,"query":"flat pattern"}`. Both return at most 20 entries per page. Increase offset to page. XML summaries and text matches are separate from [engineering policy](knowledge/api-practices.md). A missing match does not establish that a feature is unsupported.
3. Pass the consultationId to review_csharp. Use the same year. Retain the reviewId and the order of the displayed diagnostics. An isolated snippet can lack bindings from the complete project.
4. Only after a human has classified a finding, use record_review_outcome with reviewId, the one-based finding ordinal and one outcome. Use accepted for a confirmed problem, prevented for a confirmed mistake caught before use, false_positive when context explains it, or deferred when action is postponed. Retries are idempotent. Conflicting decisions are refused. For changed evidence, re-review and record the reason separately through the [contribution workflow](knowledge/contributing.md).
5. Use adoption_report with an optional year. Supply a consultationId to retrieve only its recorded review IDs, years and binding status. This can verify a local receipt without retaining code. Consultations and reviews are call counts, linked counts reviews associated with a matching consultation, and bound counts reviews with no binding errors. A yearless consultation appears only in the all-years total. A linked call cannot prove that the agent followed the advice or that an edit happened later. No tool can count tasks that never contact this server.

The local SQLite usage tables retain random IDs, target year, call kind, parent consultation, binding success, rule IDs, ordinals and dispositions. They do not retain prompts, code, paths or user names. They persist under the current Windows user's evidence directory and do not enter contribution packets. Use an isolated INVENTOR_ENGINEERING_HOME for tests. The client can separately keep its own logs.

## Performance

Use performance_evidence with an operation substring and optional exact measured size, for example `{"query":"custom properties","size":64}`. Local unreviewed benchmark matches are separate from the measured matrix. Review their fixture, year and boundaries individually. Missing measurements require a new experiment.

The [raw matrix](knowledge/measurements.json) covers five workloads at 1, 2, 4, 8, 12, 16, 24, 32, 48 and 64 items. One Windows workstation ran an external C# STA client against Inventor Professional 2027.2, build 31.20.33400.0. Each size used a new blank part. Each comparison used one warm-up pair and five timed pairs with alternating order. All ordered values were checked against independent expectations. Startup, fixture creation, geometry generation and saving are excluded. Each row below gives medians in milliseconds for 64 items.

| Workload | Baseline ms | Candidate ms |
|---|---:|---:|
| parameter collection | 75.826 | 22.912 |
| parameter lookup | 23.990 | 23.678 |
| numeric units | 14.559 | 14.115 |
| custom properties | 29.394 | 0.465 |
| independent parameter updates | 756.488 | 428.346 |

- **Parameter collection** compares reacquiring the user parameter collection for every lookup with retaining it for a single operation. Refresh after document or state changes.
- **Parameter lookup** compares names with indices on a known insertion order. Do not rely on that order in another project.
- **Numeric units** compares expression parsing with direct conversion for numeric millimetres. Equations still need parsing.
- **Custom properties** compares individual named reads with GetPropertyInfo and mapping results back into requested order. Check for missing fields and fall back when necessary.
- **Independent parameter updates** compares updating after every write with updating once. Both timings include starting a transaction, checking all new values, aborting and reading back the originals. Do not defer across dependent operations.

For verified model edits, search for linked. The [linked fixture](evidence/linked-validation.json) measures three separate two-state edits. Three fresh sessions took 123.52 s total versus 70.17 s for one reused session. Median Apply was 6.948 versus 6.680 s. The full timings include the eight-second readiness wait per host. One matched pair cannot predict production performance.

## Review quality

Read [validation results](ACCEPTANCE.md) and [fixture instructions](Tests/README.md). Treat the controlled examples, the add-in review and the benchmarks as different evidence. Evaluate false positives against the actual call chain. Record real findings without customer details.
