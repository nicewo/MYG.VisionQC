model: haiku
max_turns: 25
# T01 Scaffold solution
Create (dotnet CLI): `MYG.VisionQC.sln`; projects per CLAUDE.md "Stack" (exact names/TFMs); add all to sln; references: App→Core,Camera,Io; Camera→Core; Io→Core; Tests→Core,Io.
NuGet: Core: ZXing.Net. Camera: OpenCvSharp4.Windows. Io: Sharp7, System.IO.Ports. App: CommunityToolkit.Mvvm, Microsoft.Extensions.Hosting. Tests: default xunit template.
Add `Directory.Build.props` (Nullable enable, ImplicitUsings enable, LangVersion 12, TreatWarningsAsErrors false), `.gitignore` (dotnet: bin/ obj/ .vs/ *.user logs/ nok/ results.db), `.editorconfig` (4 spaces, file-scoped namespaces).
Delete template Class1.cs / UnitTest1.cs content placeholders (keep one empty passing test). Build must pass.
