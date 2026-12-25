# v0.1 acceptance · 2026-12-25

The Release build with locked dependencies finished without warnings or errors. The test executable launched the published DLL through the official .NET MCP client using stdio. It negotiated the protocol, listed eight tools and invoked all eight. Run the [installation checks](README.md#install-on-windows) to repeat.

- The SQLite index contained 26 rules and recommendations, six historical observation rows and two mechanical fixtures. Checks covered literal search, exact IDs, source retrieval and a query containing SQL punctuation.
- Inventor interop assemblies 30.40.43500.0 and 31.20.33400.0 exposed Document.Update2. ModelStates.GenerateOnSaveStatus appeared only in the latter. The client also checked rejection of an unsupported year.
- For both references the same short C# class produced T2 for an ignored Update2 and F2 for Save2 without arguments. The checked example and an unrelated method with the same name produced no diagnostics.
- The block returned 100 cm³, 160 cm² and 0.785 kg. Cube translation tests covered overlap, touch and separation. Negative dimensions and empty timing input were rejected. A synthetic timing pair produced the expected 50% reduction.
- The skill validator passed. The separate native fixture compiled for both years. No live CAD session was used for this acceptance. The bundled E1–E6 results predate this server.

## Local latency

One process launch through tool discovery took 358.9 ms. Each row uses 31 sequential client calls after a warmup. Timing includes local argument serialization, client dispatch, stdio, server execution and result extraction. Client and server ran on the same Windows machine. No model inference, network request, Inventor startup or geometry operation was timed.

| Tool and payload | Median ms | Nearest-rank p95 ms |
|---|---:|---:|
| search_knowledge, T2 | 0.399 | 0.463 |
| inspect_api, Document.Update2 for 2027 | 0.490 | 0.524 |
| block_properties, M1 | 0.350 | 0.398 |
| review_csharp, one method with two calls | 1.149 | 1.513 |

These values describe one session and small payloads. Do not extrapolate to solution-wide review.
