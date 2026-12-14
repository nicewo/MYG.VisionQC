model: sonnet
max_turns: 30
# T25 UI compliance check
Read `docs/UI.md` fully. Grep/inspect `src/MYG.VisionQC.App/**/*.xaml` and ViewModels against it. Append "## UI review (T25)" to `docs/REVIEW.md` with ✅/❌ per U1 row, U2 tab, U4. Fix small ❌ (wrong text, order, colour, missing label). Ensure Loc has TR+EN for every new key (grep for keys used in XAML/C# missing from Loc). Build + test.
- Also verify the "Must keep" list in T23/T24 survived: Program.cs Velopack entry, UpdateService check in App.xaml.cs, TryLoadAppIcon on both windows, F2 → OpenSettings with try/catch. Add a ✅/❌ line for it in the review.
