model: haiku
max_turns: 25
# T02 Core models, recipe & settings store
SPEC: S2, S3. Files: `src/MYG.VisionQC.Core/Models/{Recipe.cs,Roi.cs,MeasurementFunction.cs,AppSettings.cs}`, `src/MYG.VisionQC.Core/Storage/JsonStore.cs`, `tests/MYG.VisionQC.Tests/StorageTests.cs`.
- `MeasurementFunction` enum = every Function name in SPEC S4 table, same order.
- Records/classes with defaults exactly as SPEC S3. `Roi.Params` Dictionary<string,string> (never null).
- `JsonStore`: Load<T>(path) (returns new T() if missing), Save<T>(path,obj) (indented, enums as strings, atomic write via temp+move). `RecipeStore`: List(), Load(name), Save(recipe), Copy(from,to) on folder `recipes/`.
- `PasswordHasher.Hash/Verify` (SHA256 hex); default admin password "1234".
- Tests: round-trip recipe with 2 ROIs and params; missing file → defaults.
