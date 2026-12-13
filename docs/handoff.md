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

## 2026-12-13 — Yusf (@Yusf-afk), issue #8
- Done: first 100 questions in `data/questions/<theme>.json` (6 themes, 70 choice + 30 number), Arabic and English, each with a Wikipedia source. `node data/check-questions.mjs` checks them against the format.
- Right answers are spread over the 4 positions (17/19/20/14).
- Next: Sadok's PRs #13 (data format) and #14 (scaffold) to review, then #9 (prototype screens).
- For Sadok: the engine can pick the round question from `data/questions/*.json`; `answer` is the option index for choice questions.

## 2026-12-13 — Yusf (@Yusf-afk), issue #7
- Done: `data/governorates.json` with the 24 governorates (Arabic and English names, region, terrain, 50 borders) and `data/check-governorates.mjs`, which checks the file (run `node data/check-governorates.mjs`).
- Borders: 8 governorates checked against French Wikipedia; the other 16 are from memory and still need checking on an official map (list in PR for #7).
- Next: finish checking the borders, then issue #8 (first 100 questions).
- For Sadok: the file follows the governorate format in `docs/data-format.md`; tell us in #1 if the engine needs another field.

## 2026-12-13 — @Yusf-afk
- Done: set up the repo: `CLAUDE.md`, `README.md`, design v0.4 in English, draft data format, decisions log, this file. Opened the first issues for both of us.
- Next: agree together on `docs/data-format.md` and the prototype stack (issues #1 and #2), then each start on our own issues.
- Question for @sadokkk444: please read `CLAUDE.md` and `docs/data-format.md` and comment on issue #1. The repo is public; switch it to private in Settings if you want the design kept private for now.
