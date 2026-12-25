#!/usr/bin/env node
// Pont TikTok LIVE → CubeAI Hunger Games (UDP JSON sur 127.0.0.1:9876)
// Usage : node bridge.js @ton_pseudo [port]
// Mode test sans TikTok : node bridge.js --test [port]

import dgram from "node:dgram";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const cfgPath = path.join(__dirname, "live_config.json");
let cfg = { udpPort: 9876 };
try { cfg = { ...cfg, ...JSON.parse(fs.readFileSync(cfgPath, "utf8")) }; } catch {}

const args = process.argv.slice(2);
const testMode = args.includes("--test");
const usernameArg = args.find(a => !a.startsWith("--") && !/^\d+$/.test(a)) || process.env.TIKTOK_USERNAME || "";
const portArg = args.find(a => /^\d+$/.test(a));
const UDP_PORT = portArg ? Number(portArg) : (cfg.udpPort || 9876);
const UDP_HOST = "127.0.0.1";

const sock = dgram.createSocket("udp4");

function send(obj) {
  const buf = Buffer.from(JSON.stringify(obj), "utf8");
  sock.send(buf, UDP_PORT, UDP_HOST, err => {
    if (err) console.error("[UDP] erreur:", err.message);
  });
}

// Heartbeat toutes les 10 s pour que CubeAI affiche le voyant vert "TIKTOK LIVE"
setInterval(() => send({ type: "status", user: usernameArg || "bridge", comment: "alive" }), 10000).unref();

if (testMode) {
  console.log(`[Bridge] Mode TEST UDP vers ${UDP_HOST}:${UDP_PORT} (Ctrl+C pour arrêter)`);
  const users = ["lucas_94", "ines_tv", "enzo_gg", "chloe_bzh", "maya_off", "hugo_fps"];
  let i = 0;
  setInterval(() => {
    const u = users[i++ % users.length];
    if (i % 5 === 0) {
      console.log(`[TEST] Gift Galaxy de @${u}`);
      send({ type: "gift", user: u, giftName: "Galaxy", diamonds: 120, count: 1 });
    } else if (i % 3 === 0) {
      console.log(`[TEST] Gift Rose de @${u}`);
      send({ type: "gift", user: u, giftName: "Rose", diamonds: 5, count: 1 });
    } else if (i % 2 === 0) {
      console.log(`[TEST] !join de @${u}`);
      send({ type: "chat", user: u, comment: "!join" });
    } else {
      console.log(`[TEST] Likes x100 de @${u}`);
      send({ type: "like", user: u, count: 100 });
    }
  }, 2500);
} else {
  const uniqueId = usernameArg.replace(/^@/, "").trim();
  if (!uniqueId) {
    console.error("Usage : node bridge.js @ton_pseudo_tiktok [port]");
    console.error("   ou : node bridge.js --test [port]");
    process.exit(1);
  }

  const { TikTokLiveConnection, WebcastEvent, ControlEvent } = await import("tiktok-live-connector");
  const options = {};
  if (process.env.EULER_API_KEY) options.apiKey = process.env.EULER_API_KEY;

  let backoffMs = 3000;

  async function connectLoop() {
    const conn = new TikTokLiveConnection(uniqueId, options);

    conn.on(WebcastEvent.CHAT, data => {
      const user = data?.user?.uniqueId || data?.uniqueId || "spectateur";
      const comment = data?.comment || "";
      if (!comment) return;
      if (comment.trim().startsWith("!")) console.log(`[CHAT] @${user}: ${comment}`);
      send({ type: "chat", user, comment });
    });

    conn.on(WebcastEvent.GIFT, data => {
      // Pour les cadeaux en combo (streakable), on attend repeatEnd pour ne pas compter deux fois
      if (data?.giftType === 1 && !data?.repeatEnd) return;
      const user = data?.user?.uniqueId || data?.uniqueId || "spectateur";
      const giftName = data?.giftName || data?.extendedGiftInfo?.name || "Cadeau";
      const diamonds = Number(data?.diamondCount || data?.extendedGiftInfo?.diamond_count || 1);
      const count = Number(data?.repeatCount || 1);
      console.log(`[GIFT] @${user} -> ${giftName} x${count} (${diamonds * count} diamants)`);
      send({ type: "gift", user, giftName, diamonds, count });
    });

    conn.on(WebcastEvent.LIKE, data => {
      const user = data?.user?.uniqueId || data?.uniqueId || "spectateur";
      const count = Number(data?.likeCount || 1);
      send({ type: "like", user, count });
    });

    conn.on(WebcastEvent.FOLLOW, data => {
      const user = data?.user?.uniqueId || data?.uniqueId || "spectateur";
      console.log(`[FOLLOW] @${user}`);
      send({ type: "follow", user });
    });

    conn.on(WebcastEvent.SHARE, data => {
      const user = data?.user?.uniqueId || data?.uniqueId || "spectateur";
      send({ type: "share", user });
    });

    conn.on(ControlEvent.DISCONNECTED, () => {
      console.warn(`[Bridge] Déconnecté de @${uniqueId}. Reconnexion dans ${backoffMs / 1000} s...`);
      setTimeout(connectLoop, backoffMs);
      backoffMs = Math.min(60000, backoffMs * 2);
    });

    try {
      const state = await conn.connect();
      backoffMs = 3000;
      console.log(`[Bridge] Connecté au live de @${uniqueId} (roomId=${state?.roomId}) -> UDP ${UDP_HOST}:${UDP_PORT}`);
      send({ type: "status", user: uniqueId, comment: "connected" });
    } catch (err) {
      console.warn(`[Bridge] Connexion impossible à @${uniqueId} (${err?.message || err}). Nouvel essai dans ${backoffMs / 1000} s...`);
      setTimeout(connectLoop, backoffMs);
      backoffMs = Math.min(60000, backoffMs * 2);
    }
  }

  connectLoop();
}
