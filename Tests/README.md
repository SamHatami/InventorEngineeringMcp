# Quality checks

After a locked Release build and publish, run the [SDK acceptance client](../README.md) and `python -X utf8 Tests/quality.py`. The latter requires both interops and uses isolated local storage. It returns nonzero on any source, diagnostic or binding mismatch. Preserve the JSON with the validation evidence. No Python execution is exposed by MCP.

The [diagnostic scorecard](../evidence/diagnostic-quality.json) covers 35 risky examples and 35 controls per year. The matrix checks direct and null-conditional member access in Task.Run separately, and null-conditional forms of the discarded result and Close checks. It scores whether the named diagnostic is present, whether an extra one is emitted and whether each finding includes an Autodesk link. These are pattern labels. They cannot establish production precision, recall or link authority.

## Without Inventor

`dotnet Tests/bin/Release/net10.0-windows/Tests.dll <server dll> --offline` runs the stdio checks that need no interop, plus the reviewer against a small stub. CI uses this mode. It never replaces full acceptance.

## Autodesk samples

On a trusted workstation supply an extracted Autodesk Inventor SDK directory to `dotnet Tests/bin/Release/net10.0-windows/Tests.dll --sdk-projects <directory>`. The site fixture reads C# samples and binds them against installed Inventor, desktop and framework references. Assembly attributes are skipped. It does not install or activate any sample. Inspect compile errors before interpreting rule counts. Review Visual Basic projects manually.

## Whole-project fixture

The site-specific CLI uses an existing trusted Release build of the 2027 Tank add-in, its win-x64 output and generated global usings. The .NET 10 SDK reference pack and Windows Desktop runtime must match the test runtime. The fixture loads the project's logging 8.0.0 generator and the SDK regex generator. Use only a trusted workstation. This is separate from review_csharp, which accepts text and never loads project assemblies or generators.

Set $project to the local directory of the built add-in. From the standalone MCP repository run

```powershell
dotnet msbuild $project -p:Configuration=Release -getItem:Compile -getProperty:DefineConstants > artifacts/tank.json
dotnet Tests/bin/Release/net10.0-windows/Tests.dll --project artifacts/tank.json $project
```

Compiler errors fail the scan. Verify warnings at the call site and trace through callers. Record the count of binding errors, actionable warnings and warnings explained by ownership. Do not infer recall without independent labels. Keep project paths and full reports out of Git.
