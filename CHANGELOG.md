# v0.2.5 — standalone edition (Meitou 0.53.0)

- Removed the unnecessary native FCS/Workshop dependency. Original FCS contained zero records; the independently written C# implementation needs no original data or asset. No original mod files included and no original loaded in the verification fixture.
- Same tested 0.2.4 DLL, save key and implementation; only native header/manifest/verification/docs changed. Existing standalone saved medical state remains compatible.
- 34/34 CPU fixture checks in each of EN/FR pass with official Meitou 0.53 loader, with the original entirely absent and no loader notices. Full game pending.
# v0.2.4 — scope and cancellation integrity (Meitou 0.53.0)

- Splint-only treatment no longer triggers automatic first aid from the patient. The native kneeling predicate alone also included splints.
- Clear repair-only intent on the engine's shared LetGo transition, not just normal treatment completion. Rejected pending orders are cleared when the external treatment stops; active self-treatment keeps its scope until the engine ends it.
- Recheck the currently owned eligible kit before narrowing the wound view for robot self-aid. Newly acquired applicable organic kits restore native organic wound processing; no effect on other characters or ordinary orders. Existing saved bool key and retry limits unchanged.
- All four regressions reproduced on the official 0.53 engine with the old/previous candidate. 34/34 CPU checks in each of EN/FR now pass, including original native loader, ordinary and robotic integration, retry limits, saved intent, cancellation and pending scope. Full game session still pending.
- Original is required as the declared FCS/Workshop dependency and attribution source; the original .mod has zero data records. No original DLL, assets or native code are included in this independent rewrite. No additional code-mod dependency is declared because the original has no Meitou manifest.