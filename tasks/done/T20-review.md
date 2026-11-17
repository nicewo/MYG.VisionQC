model: opus
max_turns: 60
# T20 Spec compliance review (T17 retry, narrower)
Work in this order and write findings as you go so nothing is lost if interrupted:
1. Create `docs/REVIEW.md` immediately with a checklist of SPEC sections S1 steps 1-8, S3 defaults, S4 each row, S5 screens.
2. For each item: Grep the implementation (do not read whole files unless the item needs it), tick ✅ / ❌ with one line note. Update REVIEW.md after every ~5 items.
3. Fix only ❌ items that are small and certain (wrong text, wrong default, wrong formula, missing output step). Leave big ones as TODO in REVIEW.md.
4. Grep the whole repo for Realtekno|Audi|Sermak|Tank Blocker (case-insensitive) and remove any hit.
5. `dotnet build` + `dotnet test`. Stop.
