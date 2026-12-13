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
- Done: borders compared with the OpenStreetMap governorate boundaries: our list now matches the map exactly (50 borders). Added Jendouba–Siliana and Siliana–Sidi Bouzid; removed Kairouan–Kasserine and Sfax–Gafsa, which don't touch. Terrain checked on Wikipedia, unchanged.
- Next: issue #8, first 100 questions (PR #17).

## 2026-12-13 — Yusf (@Yusf-afk), issue #7
- Done: `data/governorates.json` with the 24 governorates (Arabic and English names, region, terrain, 50 borders) and `data/check-governorates.mjs`, which checks the file (run `node data/check-governorates.mjs`).
- Borders: 8 governorates checked against French Wikipedia; the other 16 are from memory and still need checking on an official map (list in PR for #7).
- Next: finish checking the borders, then issue #8 (first 100 questions).
- For Sadok: the file follows the governorate format in `docs/data-format.md`; tell us in #1 if the engine needs another field.

## 2026-12-13 — @Yusf-afk
- Done: set up the repo: `CLAUDE.md`, `README.md`, design v0.4 in English, draft data format, decisions log, this file. Opened the first issues for both of us.
- Next: agree together on `docs/data-format.md` and the prototype stack (issues #1 and #2), then each start on our own issues.
- Question for @sadokkk444: please read `CLAUDE.md` and `docs/data-format.md` and comment on issue #1. The repo is public; switch it to private in Settings if you want the design kept private for now.
