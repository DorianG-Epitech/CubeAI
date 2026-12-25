# Guide du Mode Live TikTok 24/7 — CubeAI Hunger Games (v0.7.0)

Ce guide explique comment lancer un **live TikTok automatique en continu (9:16)** dans lequel les spectateurs rejoignent l'arène par commentaire (`!join`), votent pour les événements des Juges (`!vote`) et larguent des parachutes sponsors grâce aux cadeaux TikTok.

---

## 1. Comment fonctionne l'architecture

```
[Live TikTok (@ton_pseudo)]
       │  commentaires, cadeaux, likes, follows, partages
       ▼
[tiktok-bridge/bridge.js]  (Node.js + tiktok-live-connector v2.6.0)
       │  paquets JSON en UDP local sur 127.0.0.1:9876
       ▼
[CubeAI.exe -hgLive]  (Unity 9:16 — 1080×1920)
       │  capture de fenêtre
       ▼
[OBS Studio ou TikTok LIVE Studio] ──▶ Live TikTok 9:16
```

- **Aucun identifiant TikTok requis** dans le pont : il écoute uniquement le flux public de ton live.
- **Tolérant aux coupures (24/7)** : si le pont redémarre ou se reconnecte, le jeu continue sans planter et reprend les événements automatiquement.
- **Simulateur hors-ligne intégré** : tu peux tester tout le mode Live sans lancer de vrai live TikTok (touche `F9` ou argument `-hgLiveSim`).

---

## 2. Prérequis

1. **Windows 10/11** avec **CubeAI v0.7.0** (archive `CubeAI-Windows-v0.7.0.zip`).
2. **Node.js 20+** (pour le pont TikTok) : [nodejs.org](https://nodejs.org/).
3. **OBS Studio** ou **TikTok LIVE Studio** pour capturer la fenêtre du jeu en **1080×1920 (9:16)**.
4. **Accès TikTok LIVE** :
   - Âge minimum : **18 ans** pour lancer un live et recevoir des cadeaux LIVE.
   - Seuil d'abonnés : depuis les mises à jour TikTok de fin 2026, le seuil exact varie selon les régions (le Centre d'aide TikTok n'affiche plus un chiffre fixe unique de 1 000 abonnés ; vérifie l'onglet LIVE dans ton application TikTok).
   - Pour diffuser depuis PC : **TikTok LIVE Studio** (officiel) ou une **clé de flux (Stream Key)** dans OBS si ton compte y est éligible.
   - *Note conditions d'utilisation* : `tiktok-live-connector` est un connecteur communautaire non officiel qui lit le chat public en lecture seule. Évite les requêtes excessives et surveille ton live (modération des pseudos/commentaires).

---

## 3. Lancer le Live étape par étape

### Étape 1 — Lancer le jeu en mode Live 9:16
Dans le dossier décompressé de CubeAI, lance dans PowerShell ou via un raccourci :
```powershell
.\CubeAI.exe -hgLive -screen-width 1080 -screen-height 1920 -screen-fullscreen 0
```
*(Tu peux aussi lancer `CubeAI.exe` normalement puis cliquer sur **▶ Live TikTok (F11)** dans le menu principal.)*

### Étape 2 — Configurer OBS Studio ou TikTok LIVE Studio
- **Résolution du canevas et de sortie** : `1080 × 1920` (vertical 9:16), `30` ou `60 FPS`.
- Ajoute une source **Capture de fenêtre** pointant sur `CubeAI.exe`.
- Ajuste la source pour remplir le cadre 1080×1920 (le bas de l'écran — les 260 derniers pixels — est déjà réservé en *safe zone* pour les commentaires TikTok).
- Active la capture audio de la fenêtre (canons, gong, compte à rebours, impacts, hymne du soir, fanfare de victoire).

### Étape 3 — Démarrer le pont TikTok
1. Lance d'abord ton live sur TikTok (via LIVE Studio ou OBS).
2. Ouvre le dossier `tiktok-bridge` (fourni dans le zip) et lance :
   - **Double-clic** sur `start_bridge.bat` (il installe `tiktok-live-connector` automatiquement au premier lancement et te demande ton `@pseudo`), **ou**
   - En terminal :
     ```powershell
     cd tiktok-bridge
     npm install
     node bridge.js ton_pseudo_tiktok
     ```
3. En haut à droite du jeu, le badge passe en vert **● TIKTOK LIVE**.

---

## 4. Commandes spectateurs & Cadeaux = Sponsors

### Commandes dans le chat
| Commande | Effet |
| --- | --- |
| `!join` | Inscrit le spectateur dans la partie (1 tribut par pseudo ; remplace un bot ; si une partie est en cours, inscrit dans la file d'attente de la suivante) |
| `!join 1..12` | Choisit son District (ex. `!join 12`) |
| `!join carriere / assassin / archer / soigneur / stratege / survivant` | Choisit sa classe / archétype |
| `!vote festin` / `!vote feu` / `!vote brouillard` | Vote pour le prochain événement des Juges quand un vote est ouvert |
| `!stats` | Affiche le record du spectateur (victoires & kills du Hall of Fame) dans le fil |

### Cadeaux TikTok → Parachutes Sponsors
Les paliers sont entièrement configurables dans `tiktok-bridge/live_config.json` (ou `live_config.json` à côté de `CubeAI.exe`) :

| Palier | Diamants (par défaut) | Effet dans l'arène |
| --- | --- | --- |
| **Palier 1 (Petit)** | `1 – 19` diamants (ex. Rose) | Parachute **Vivres + Eau + Soin** |
| **Palier 2 (Moyen)** | `20 – 99` diamants (ex. Donut) | Parachute **Arme + Kit médical + Vivres** |
| **Palier 3 (VIP)** | `100+` diamants (ex. Lion / Galaxie) | **Colis VIP** (meilleure arme, soin complet, munitions) + déclenche un **Festin** des Juges |

**Ciblage du cadeau :**
- Si le donateur a un tribut vivant dans l'arène, le parachute est largué **pour son propre tribut**.
- Sinon, le parachute est envoyé au **tribut spectateur vivant le plus en difficulté** (ou au tribut le plus en difficulté).
- Une bannière géante annonce `[SPONSOR] @pseudo (Cadeau) → contenu pour X`.

### Likes, Follows & Partages
- **Likes** : remplissent une jauge communautaire (par défaut `500` likes) → déclenche un **Parachute communautaire** pour le survivant le plus mal en point.
- **Follows / Partages** : affichés dans le fil d'événements en direct pour remercier les spectateurs.

---

## 5. Raccourcis clavier & Simulateur hors-ligne

Pour tester sans TikTok, lance `CubeAI.exe -hgLive -hgLiveSim` ou appuie sur `F9` en jeu :

| Touche | Action |
| --- | --- |
| `F9` | Active / désactive le simulateur automatique (faux `!join`, cadeaux, likes, follows, votes) |
| `J` | Simule un `!join` spectateur |
| `G` | Simule un cadeau Palier 1 (Rose) |
| `H` | Simule un cadeau Palier 3 (Colis VIP) |
| `L` | Simule +150 likes |
| `V` | Ouvre immédiatement un vote spectateurs |
| `N` | Passe à la phase suivante (Lobby → Partie → Victoire) |
| `M` | Coupe / réactive le son |

Tu peux aussi tester le pont seul sans TikTok : `node tiktok-bridge/bridge.js --test`.

---

## 6. Configuration (`live_config.json`)

Place un fichier `live_config.json` dans le dossier du jeu (un modèle est fourni dans `tiktok-bridge/live_config.json`) :
```json
{
  "udpPort": 9876,
  "lobbySeconds": 65,
  "victorySeconds": 18,
  "likesPerDrop": 500,
  "voteIntervalSeconds": 135,
  "voteDurationSeconds": 25,
  "tier1MinDiamonds": 1,
  "tier2MinDiamonds": 20,
  "tier3MinDiamonds": 100
}
```

Le **Hall of Fame** (victoires, kills, parties jouées par pseudo) est sauvegardé automatiquement sur disque dans `%USERPROFILE%\AppData\LocalLow\DefaultCompany\CubeAI\hg_hall_of_fame.json`.
