# Why use Inventor Engineering MCP for add-ins?

An AI assistant can suggest code that compiles and still saves the wrong files. Inventor Engineering MCP gives the assistant a way to check the installed API, show the source behind a recommendation and test supported changes on disposable copies. Your team can keep the evidence and challenge it later.

## A two-line demonstration

Ask your assistant to review this method for your Inventor year. This intentionally risky example needs no live Inventor session.

```csharp
using Inventor;
class ExportJob {
    public void Save(Document document) {
        document.Update2(true);
        document.Save2();
    }
}
```

On interop 31.20.33400.0 the snippet compiled with zero errors. The reviewer found two issues.

- **T2**. The update result is ignored. If [Update2](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Document_Update2.htm) returns false, the method still saves. Stop and diagnose the failure first.
- **F2**. Calling [Save2](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Document_Save2.htm) without specifying scope can save dirty dependent documents. Decide who owns those changes. Even Save2(false) can save someone else's edits in the current document.

## How much should I trust an answer?

| Question | Evidence to ask for |
|---|---|
| Can my add-in call this method? | Exact signature and installed interop version from inspect_api. Build the actual solution with its dependencies. |
| Why use it this way? | Rule ID, Autodesk source and any relevant [native observation](knowledge/native-evidence.md). Distinguish documented behavior from team policy. |
| Will it work on our assemblies? | A disposable example on the target build. Compare expected values, affected files, drawings and reopened results. Exercise the add-in's own events, undo and failure paths. |
| Is the result ready to release? | Review by the responsible engineer and the project's acceptance tests. The built-in C# checker covers thirty specific checks and cannot certify a whole add-in. |

The ordinary server works offline. An authorized operator controls [live sessions](LINKED.md). Client hooks can miss prompts. Check that the assistant actually consulted the MCP, and keep confidential data out of prompts and logs.

## Look beyond the save list

In [two live vessel tests](ACCEPTANCE.md), we approved three saves each. The report showed seven file changes per project. Three CAD files changed, three backup files appeared and one add-in companion file appeared. A second scan checked each result. That gives the developer a concrete list to review before handing over files. Backup settings and installed add-ins can change the outcome.

Ask the agent to compare the preview with `fileEffects`, identify every additional file and explain which checks still require the add-in owner. Keep local filenames and hashes private.

## What is worth measuring?

On a disposable part with 64 custom numeric properties, the external C# test took a median 29.39 ms to read them individually and 0.46 ms to read them in bulk and match the requested names. Every value was checked. This is a measurement of one operation on one workstation. Measure the complete add-in command before attributing a user-visible improvement to it. See [measurements and limitations](WORKFLOW.md#performance).

## Why contribute?

A failed experiment can prevent a colleague repeating it. For example, on two vessel models a length changed and the update succeeded, yet measured volume stayed unchanged. A different length changed both the part and assembly volume. Recording the test gave us a way to distinguish a changed parameter from the intended engineering result.

Search for similar evidence first. Record the build, smallest reproducible case, expected and actual outcomes and how you checked them. Confirm or challenge an existing claim when appropriate. Keep models, customer details and raw logs private. Keep the receipt.

**Local findings stay private until shared.** Use [the team workflow](team/README.md) to share a sanitized packet and reproducer through Git review. Updated clients automatically retrieve merged evidence with repository access. An independent reviewer can reproduce it and propose a sourced rule. Rebuild and restart clients to distribute reviewed guidance. See the [contribution procedure](knowledge/contributing.md) and [test evidence](ACCEPTANCE.md).
