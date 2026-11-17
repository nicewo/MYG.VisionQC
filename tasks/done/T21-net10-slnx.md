model: sonnet
max_turns: 30
# T21 Upgrade to .NET 10 LTS + .slnx (VS 2026)
.NET 8 support ended 10 Nov 2026; target .NET 10 LTS. Files: `Directory.Build.props`, every `*.csproj` under src/ tests/ tools/, `MYG.VisionQC.sln` → `MYG.VisionQC.slnx`, `README.md` (requirements line only), `global.json` (new).
1. `dotnet --list-sdks`; if no 10.x SDK, STOP and write "NEED .NET 10 SDK" to `docs/REVIEW.md` end.
2. `global.json`: sdk version = installed 10.0.x, rollForward latestFeature.
3. TFMs: net8.0 → net10.0, net8.0-windows → net10.0-windows. Remove `<LangVersion>` everywhere (use SDK default).
4. Packages: for each PackageReference run `dotnet add <proj> package <id>` (no version → latest stable). Microsoft.* / System.* must end up 10.0.x. Test project: also update Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, coverlet.collector.
5. `dotnet sln MYG.VisionQC.sln migrate` → creates `MYG.VisionQC.slnx`; verify it contains the 5 projects (not tools/SampleGen); delete `MYG.VisionQC.sln`.
6. `.gitattributes`: add `*.slnx text eol=crlf` (keep the rest).
7. README: "Requirements: .NET 10 SDK, Windows 10/11, Visual Studio 2026 (or `dotnet` CLI)."
8. `dotnet build MYG.VisionQC.slnx` and `dotnet test` → fix new warnings-as-errors/obsolete API errors only.
