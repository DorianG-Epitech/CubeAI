# Audit complet CubeAI Hunger Games (base v0.6.0 → v0.7.0)

## 1. Gameplay & IA
- **Engagements défavorables résiduels (v0.6.0)** : 4,8 % d'engagements hors nécessité subsistaient, avec 2/10 parties au-dessus de 8 %. Cause : `Chasser` choisissait `NearestEnemy` sans filtrer par chances de victoire, et `Secourir un allié` n'intégrait pas `OddsMod`.
  - *Action v0.7.0* : sélection de proie filtrée par chances estimées (`BestPrey`), et prise en compte de `OddsMod` dans `Secourir`.
- **Morts hors combat trop rares (v0.6.0 : 99,6 % combat)** : la faim, la soif et l'hypothermie ne tuaient plus sous 25 PV avant le jour 8,5, ce qui nuisait au réalisme des Hunger Games.
  - *Action v0.7.0* : faim et soif redeviennent mortelles à partir du jour 4 (dégâts doux), ainsi que l'hypothermie la nuit en Toundra, tout en gardant les sponsors ciblés sur les tributs en détresse. Objectif : 80–93 % de morts au combat, 7–20 % de survie/environnement.
- **Bain de sang** : reste modéré (0–5 morts) mais cohérent avec la prudence réaliste des tributs faibles.

## 2. Rythme & Durée (Live 24/7)
- En v0.6.0, la partie se terminait sur la scène `HungerGamesWinners` et s'arrêtait. Pas de boucle automatique, pas de lobby.
  - *Action v0.7.0* : boucle continue `Lobby → Partie → Victoire / Hall of Fame → Lobby` en changeant d'arène, durée cible 8–12 min en live (vitesse de simulation configurable).

## 3. Caméra & Lisibilité sur téléphone (9:16)
- En v0.6.0, le HUD était conçu pour du 16:9 desktop (fiche détaillée à gauche, fil en haut à droite, petites bulles) et la caméra était manuelle.
  - *Action v0.7.0* : mode Live 9:16 (1080×1920) dédié avec réalisateur caméra automatique (coupe vers les combats, les parachutes, les événements des Juges, le duel final, les spectateurs), gros noms lisibles, bandeau d'événements en haut, classement compact des survivants, jauge de likes / votes, fiche du tribut suivi au-dessus de la zone de chat TikTok.

## 4. Visuels & Effets
- En v0.6.0, les parachutes sponsors étaient de simples boîtes rouges statiques au sol, les coups n'avaient aucun retour visuel (pas d'étincelles ni de dégâts flottants), et les morts n'avaient pas de marqueur dans le ciel.
  - *Action v0.7.0* : `HGVfx.cs` — vrai parachute argenté qui descend du ciel avec traînée lumineuse, étincelles d'impact, nombres de dégâts flottants, faisceau lumineux au coup de canon, couronne/halo doré pour le meilleur tueur, anneau lumineux sous les tributs spectateurs.

## 5. Audio
- Aucun son ni musique en v0.6.0.
  - *Action v0.7.0* : `HGAudio.cs` — synthèse procédurale sans dépendance externe : coup de canon grave, gong de départ + bips du compte à rebours, impacts d'arme/flèche, carillon de parachute sponsor, corne des Juges, motif de l'hymne du soir, fanfare de victoire, nappe d'ambiance discrète (touche M pour couper).

## 6. Performance & Robustesse 24/7
- **Fuite mémoire détectée dans `HGGame.NewMatch`** : `tintCache` clonait des `Material` à chaque partie puis appelait `tintCache.Clear()` sans détruire les matériaux créés ! En live 24/7, cela aurait fait exploser la RAM au bout de quelques dizaines de parties.
  - *Action v0.7.0* : destruction explicite des matériaux clonés + `Resources.UnloadUnusedAssets()` entre chaque partie, test smoke sur plusieurs parties consécutives avec suivi mémoire/FPS.
- **Pont TikTok** : déconnexion/reconnexion automatique avec backoff exponentiel côté Node.js, réception UDP non bloquante côté Unity, simulateur hors-ligne intégré.
