# v0.2 acceptance · 2026-12-25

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
