model: opus
max_turns: 30
# T17 Final spec compliance review
Read `docs/SPEC.md` fully, then check implementation file by file against it (use Grep, don't read whole files unless needed). Fix concrete deviations only (wrong state texts, missing output sequence steps, wrong defaults, measurement formula errors, brand-name leaks). Do not restyle. Append a short `docs/REVIEW.md`: list of fixes + remaining TODOs needing real hardware.
