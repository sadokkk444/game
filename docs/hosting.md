# Hosting the game server

The server (`server/`, #76) runs on **Render**, in its Frankfurt region. Why Render: see `docs/decisions.md` (2026-12-15).

## Address

- Phones connect to `wss://<service-name>.onrender.com` (the exact address is shown on the Render dashboard once the service exists).
- `https://<service-name>.onrender.com/health` answers `{"ok":true,"rooms":N}` when the server is up.
- On a computer, `npm run server` starts the same server at `ws://localhost:8080`.

## Setting it up (once, by Sadok)

1. Create a Render account at render.com and connect it to GitHub (allow access to `sadokkk444/game`).
2. In the dashboard: **New → Blueprint**, pick the repo. Render reads `render.yaml` and creates the `game-server` web service (Frankfurt, free plan, Node 24).
3. Wait for the first deploy, then open `/health` to check it.
4. Post the address on #76 for Yusf.

After that, every merge to `main` deploys again by itself.

## Things to know

- **Free plan sleeps** after 15 minutes without traffic. The first phone to connect wakes it, which takes about a minute. Before a test with friends, open `/health` a minute early. If it still sleeps during tests, switch the plan to **Starter** ($7/month) in the dashboard or in `render.yaml`; nothing else changes.
- **Rooms live in the server's memory.** A new deploy or a restart ends every match in progress. Don't merge to `main` during a test match.
- **Only one copy** of the server may run (rooms aren't shared between copies). Keep the instance count at 1.
- Logs are on the Render dashboard (**Logs** tab).
