# Progression CubeAI v0.7.0 (Live TikTok + Audit)

Branche : `v070-wip` (base `main` e517158)

## Étapes
- [x] Inspection dépôt, outils (Unity 6000.3.28f1, Node v24, Python 3.13), recherche `tiktok-live-connector` v2.6.0 et conditions TikTok LIVE (déc. 2026)
- [ ] Étape 1 : Audit complet (`docs/v070_audit.md`) + corrections cœur (AI Chasser/Secourir, létalité survie, fuite matériaux, `HGAudio.cs`, `HGVfx.cs`)
- [ ] Étape 2 : Mode Live TikTok 9:16 (`HGLive.cs`, `HGLiveDirector.cs`, `HGLiveUI.cs`, `HGLiveBridge.cs`, `HGLiveHallOfFame.cs`) + intégration `HGGame.cs` / `Bootstrap.cs` / `Hud.cs`
- [ ] Étape 3 : Pont Node.js `tiktok-bridge/` (`package.json`, `bridge.js`, `live_config.json`, `start_bridge.bat`) + test du pont
- [ ] Étape 4 : Build Linux + tests smoke :
  - Live smoke (3+ parties consécutives en 9:16, joins, gifts, mémoire/FPS, 4+ captures dans `/workspace/cubeai/smoke/hg/v070/`)
  - HG smoke classique (2 parties × 5 biomes) + contrôle village
- [ ] Étape 5 : Docs (`docs/hunger_games.md`, `docs/live_tiktok.md`, `README.md`), merge `main`, build Windows, `CubeAI-Windows-v0.7.0.zip` (avec `tiktok-bridge/`), release GitHub `v0.7.0`.
