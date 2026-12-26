# Semantic review checks

These advisory rules match calls bound to the Inventor interop. R1 through R18 target discarded results. R19 and R20 target discarded hidden opens. The remaining rules target broad operations on supplied parameters. A diagnostic needs review in context. A control snippet tests the match boundary and does not establish safety.

| ID | Policy | Source |
|---|---|---|
| R1 · Policy · Medium | Stop dependent work on a failed rebuild. | [Document.Rebuild2](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Document_Rebuild2.htm) |
| R2 · Policy · Medium | Reject incompatible dimensions before converting. | [UnitsOfMeasure.CompatibleUnits](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/UnitsOfMeasure_CompatibleUnits.htm) |
| R3 · Policy · Medium | Handle an invalid expression before assignment. | [UnitsOfMeasure.IsExpressionValid](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/UnitsOfMeasure_IsExpressionValid.htm) |
| R4 · Policy · Medium | Use the converted scalar. The input variable has not been converted in place. | [UnitsOfMeasure.ConvertUnits](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/UnitsOfMeasure_ConvertUnits.htm) |
| R5 · Policy · Medium | Use the parsed database value. Check the requested unit family. | [UnitsOfMeasure.GetValueFromExpression](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/UnitsOfMeasure_GetValueFromExpression.htm) |
| R6 · Policy · Medium | Use the returned localized expression rather than resubmitting the input. | [UnitsOfMeasure.GetLocaleCorrectedExpression](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/UnitsOfMeasure_GetLocaleCorrectedExpression.htm) |
| R7 · Policy · Medium | Retain the context handle and pair it with ReleaseKeyContext. | [ReferenceKeyManager.CreateKeyContext](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/ReferenceKeyManager_CreateKeyContext.htm) |
| R8 · Policy · Medium | Keep the returned copy for later mutations and preserve the original. | [TransientBRep.Copy](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/TransientBRep_Copy.htm) |
| R9 · Policy · Medium | Inspect the section result, including empty intersections. | [TransientBRep.CreateIntersectionWithPlane](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/TransientBRep_CreateIntersectionWithPlane.htm) |
| R10 · Policy · Medium | Inspect interference results before approving placement. | [AssemblyComponentDefinition.AnalyzeInterference](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/AssemblyComponentDefinition_AnalyzeInterference.htm) |
| R11 · Policy · Medium | Act on the comparison before reusing a placement. | [Matrix.IsEqualTo](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Matrix_IsEqualTo.htm) |
| R12 · Policy · Medium | Use the measured distance in the tolerance check. | [Point.DistanceTo](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Point_DistanceTo.htm) |
| R13 · Policy · Medium | Check the measured loop length in the required units. | [MeasureTools.GetLoopLength](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/MeasureTools_GetLoopLength.htm) |
| R14 · Policy · Medium | Resolve the intended member explicitly. Reading the last state does not activate it. | [FileManager.GetLastActiveModelState](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/FileManager_GetLastActiveModelState.htm) |
| R15 · Policy · Medium | Check the returned members before selecting a state. | [FileManager.GetModelStates](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/FileManager_GetModelStates.htm) |
| R16 · Policy · Medium | Use a retained matrix copy before transforming it. | [Matrix.Copy](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Matrix_Copy.htm) |
| R17 · Policy · Medium | Use the returned vector and check its direction before normalization. | [Point.VectorTo](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Point_VectorTo.htm) |
| R18 · Policy · Medium | Keep the transient body. Creation alone does not insert a part feature. | [TransientBRep.CreateSolidBlock](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/TransientBRep_CreateSolidBlock.htm) |
| R19 · Policy · Medium | Retain the hidden document to manage its reference and check ownership. | [Documents.Open](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Documents_Open.htm) |
| R20 · Policy · Medium | Retain the hidden document and verify the actual member opened. | [Documents.OpenWithOptions](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Documents_OpenWithOptions.htm) |
| R21 · Policy · Medium | Confirm all replacements are intended, including other instances. | [ComponentOccurrence.Replace](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/ComponentOccurrence_Replace.htm) |
| R22 · Policy · Medium | Confirm ownership of every document in the supplied collection before closing all. | [Documents.CloseAll](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Documents_CloseAll.htm) |
| R23 · Policy · Medium | Verify process ownership before quitting a supplied application. | [Application.Quit](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/Application_Quit.htm) |
| R24 · Policy · Medium | Verify placement again after constraint solving before using the transform. | [ComponentOccurrence.SetTransformWithoutConstraints](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/ComponentOccurrence_SetTransformWithoutConstraints.htm) |
