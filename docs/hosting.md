# Hosting the game server

The server (`server/`, #76) runs on **Render**, in its Frankfurt region. Why Render: see `docs/decisions.md` (2026-12-15).

## Address

- Phones connect to **`wss://game-server-6fdd.onrender.com`**.
- `https://game-server-6fdd.onrender.com/health` answers `{"ok":true,"rooms":N}` when the server is up.
- On a computer, `npm run server` starts the same server at `ws://localhost:8080`.

## How it is set up (2026-12-15)

- Sadok's Render account, service `game-server`, Frankfurt, free plan, Node 24 (`NODE_VERSION=24`), build `npm ci`, start `npm run server`, health check `/health`. The same settings are in `render.yaml`.
- It was created as a plain web service from the **public repo URL**, without connecting GitHub to Render. So it **does not deploy by itself**: after a change, press **Manual Deploy** on the Render dashboard.
- It deploys the **`main`** branch. **Press Manual Deploy → Deploy latest commit after every merge that changes `server/`, `prototype/engine/` or `data/`**: until 2026-12-24 the live server still played the old map of Tunisia, with which the Unity app cannot work. To check, start a match against bots: it must have 30 lands.
- To get deploys on every merge instead, connect GitHub to Render and recreate it as a **Blueprint** from `render.yaml`.

## Things to know

- **Free plan sleeps** after 15 minutes without traffic. The first phone to connect wakes it, which takes about a minute. Before a test with friends, open `/health` a minute early. If it still sleeps during tests, switch the plan to **Starter** ($7/month) in the dashboard or in `render.yaml`; nothing else changes.
- **Rooms live in the server's memory.** A new deploy or a restart ends every match in progress. Don't merge to `main` during a test match.
- **Only one copy** of the server may run (rooms aren't shared between copies). Keep the instance count at 1.
- Logs are on the Render dashboard (**Logs** tab).
