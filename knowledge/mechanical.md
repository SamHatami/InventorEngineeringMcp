# Analytical references

These geometric checks use exact solids and an explicitly supplied density. They do not validate suitability for a mechanical load or certify a fabrication standard.

| ID | Fixture and derivation | Comparison with Inventor |
|---|---|---|
| M1 | Multiply three edge lengths in mm and divide by 1000 for cm³. Multiply cm³ by density in kg/m³ and divide by 1,000,000 for kg. A 100 × 50 × 20 mm block at 7850 kg/m³ gives 100 cm³, 160 cm² and 0.785 kg. | Compare [Volume](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/MassProperties_Volume.htm) and [Mass](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/MassProperties_Mass.htm) in [database units](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/UnitsTypeEnum.htm). Check density and overrides first. |
| M2 | Multiply the three nonnegative shared lengths. Two aligned 50 mm cubes translated by 40 mm on X share 10 × 50 × 50 mm³ or 25 cm³. A 50 mm translation gives contact, 52 mm gives clearance. | Compare [AnalyzeInterference](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/AssemblyComponentDefinition_AnalyzeInterference.htm) and [interference volume](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-API/files/InterferenceResult_Volume.htm). This analytical test does not predict contact classification near CAD tolerance. |
