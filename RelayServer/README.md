# IronSight FPS — Room-Code Relay Server

Zero-dependency Node.js **TCP + WebSocket** relay allowing players behind **Symmetric NAT / CGNAT** (mobile hotspots, LTE/5G, strict routers) to host & join using a simple **6-character Room Code** without port forwarding or VPN.

## Quick Run (Local + Free Cloudflare Tunnel = Works Everywhere Over HTTPS/WSS!)

```bash
cd RelayServer
node server.js
```

Then expose it globally over encrypted WebSocket (`wss://`) in one command (no account needed):
```bash
cloudflared tunnel --url http://127.0.0.1:7778
```
Paste the printed `https://xxxx.trycloudflare.com` (or `wss://...`) URL into **RELAY (OPTIONAL)** when hosting and **RELAY URL** when joining with **RELAY ROOM CODE**!

Or deploy `RelayServer/` to **Render / Railway / Fly.io** (`Dockerfile` / `node server.js`) and use `wss://your-app.onrender.com` — also supports direct TCP `host:7778`.
