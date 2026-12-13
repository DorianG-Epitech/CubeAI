# Mode Hunger Games (branche `hunger-games`, en cours)

- Personnages : Ultimate Animated Character Pack (Quaternius, CC0, nov. 2019), 34 modèles dans `Assets/CubeAI/Resources/Q/UACP`.
- Scènes : `HungerGamesArena.unity` (HGGame) et `HungerGamesWinners.unity` (HGWinners), générées par `HGEditor.All` (batchmode).
- Lancement : bouton « Hunger Games (F9) » dans le village, ou en ligne de commande `-hgMode`, `-hgArena <ForetRiviere|DesertAride|ToundraGelee|RuinesJungle|Volcan>`, `-hgSmoke`, `-hgWinnersTest`.
- 24 tributs, 2 par district, 6 archétypes (Carrière, Survivant, Assassin, Soigneur, Stratège, Outsider) et 9 compétences inégales.
- Personnalité OCEAN + MBTI (struct `Personality` de CubeAI) qui pilote l'agressivité, le courage, les alliances et les trahisons.
- Planificateur GOAP A* (HGGoap) : zone, Corne d'abondance, caisses, baies, eau, soins, feu, cachette, pièges, embuscade, attaque.
- Besoins : santé, faim, soif, endurance, froid, saignement, moral. Zone qui rétrécit jusqu'à ce qu'il ne reste qu'un vainqueur.
- HUD en français : compteur X / 24, jour et heure, zone, fil des événements, fiche du tribut, vitesses pause/1x/2x/4x/8x.

## Reste à faire (bloqué : licence Unity indisponible sur la box)
1. `unity.sh HGEditor.All` : import des FBX UACP, contrôleurs d'animation, création des 2 scènes et des Build Settings.
2. Smoke tests Xvfb, captures dans `/workspace/cubeai/smoke/hg/`, build Windows et release v0.3.0.
