---
name: inventor-engineering
description: Use the inventor-engineering MCP for Autodesk Inventor C# API inspection, evidence-backed review, CAD reference calculations and performance comparisons on Windows.
---

# Inventor engineering

1. Check inventor_versions. This checks installed references only. For a version comparison call inspect_api for both years and retain the exact assembly versions.
2. Use search_knowledge by keyword or ID. Resolve E references with native_evidence. Label documented behavior, engineering recommendations and observed results separately.
3. For review_csharp send only the relevant C# compilation unit with using directives and containing type. Inspect compiler errors before interpreting zero findings. Trace ownership, callbacks, rollback and save behavior manually.
4. Use block_properties and cube_interference as analytical controls for the specific geometries described. Check coordinate frame, material, units and overrides in actual CAD before comparing.
5. For compare_timings supply measurements from equivalent fixtures in milliseconds. Separate preparation, click-to-return, final save and end-to-end latency. State repeat count and verify output equivalence.
6. If a live test is required, follow the site's worker rules. The read-only tools never start Inventor. Report unsupported scenarios rather than extrapolating from installed metadata.
