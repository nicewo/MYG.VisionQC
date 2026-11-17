# Plan
Opus wrote SPEC + tasks once (expensive thinking done). Loop: haiku = scaffolding/UI/glue, sonnet = algorithms/camera/engine/view, opus = final review only.
Verification is done by the script (dotnet build + test), not by the model → no tokens spent on checking.
Failure → one repair pass with the next stronger model, fed only the last 60 error lines. Still failing → loop stops.
Order: T01 scaffold → T02-T03 contracts → T04-T08 measurements (tested) → T09 camera → T10 IO → T11 engine (tested) → T12-T15 WPF → T16 demo+README → T17 review.
