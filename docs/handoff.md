# Handoff notes

Newest entry at the top. Each Claude session ends by adding an entry here, so the next session (yours or the other person's) knows where things stand.

Format:

```
## YYYY-MM-DD — <name>
- Done: ...
- Next: ...
- Blocked / question for <other person>: ...
```

---

## 2026-12-13 — Yusf (@Yusf-afk), issue #7 finished
- Done: borders and terrain checked on the French Wikipedia page of all 24 governorates. Added Jendouba–Siliana and Siliana–Sidi Bouzid; now 52 borders. Terrain unchanged.
- Kept 3 borders that only one of the two pages names: Kairouan–Kasserine, Sfax–Gafsa, Sidi Bouzid–Gabès (worth a glance on a map).
- Next: issue #8, first 100 questions.

## 2026-12-13 — Yusf (@Yusf-afk), issue #7
- Done: `data/governorates.json` with the 24 governorates (Arabic and English names, region, terrain, 50 borders) and `data/check-governorates.mjs`, which checks the file (run `node data/check-governorates.mjs`).
- Borders: 8 governorates checked against French Wikipedia; the other 16 are from memory and still need checking on an official map (list in PR for #7).
- Next: finish checking the borders, then issue #8 (first 100 questions).
- For Sadok: the file follows the governorate format in `docs/data-format.md`; tell us in #1 if the engine needs another field.

## 2026-12-13 — @Yusf-afk
- Done: set up the repo: `CLAUDE.md`, `README.md`, design v0.4 in English, draft data format, decisions log, this file. Opened the first issues for both of us.
- Next: agree together on `docs/data-format.md` and the prototype stack (issues #1 and #2), then each start on our own issues.
- Question for @sadokkk444: please read `CLAUDE.md` and `docs/data-format.md` and comment on issue #1. The repo is public; switch it to private in Settings if you want the design kept private for now.
