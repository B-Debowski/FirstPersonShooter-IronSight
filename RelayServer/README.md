# IronSight FPS — Room-Code Relay Server

Zero-dependency Node.js TCP relay allowing players behind **Symmetric NAT / CGNAT** (mobile hotspots, LTE/5G, university/apartment routers) to connect using a simple **6-character Room Code** without port forwarding.

## Quick Run (Local / VPS / Free Cloud)

```bash
cd RelayServer
PORT=7778 node server.js
```

Deployable in 1 minute to:
- **VPS / Home PC with open TCP port 7778**: run `node server.js`
- **Playit.gg**: forward local TCP `7778` via free Playit TCP tunnel -> paste the Playit `domain:port` into IronSight!
- **Railway / Render / Fly.io**: deploy this folder using `Dockerfile` or `npm start` -> share the public TCP address `host:port`!
