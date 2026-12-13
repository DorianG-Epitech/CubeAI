# Mode Hunger Games (branche `hunger-games`, en cours)

- Personnages : Ultimate Animated Character Pack (Quaternius, CC0, nov. 2019), 34 modèles dans `Assets/CubeAI/Resources/Q/UACP`.
- Scènes : `HungerGamesArena.unity` (HGGame) et `HungerGamesWinners.unity` (HGWinners), générées par `HGEditor.All` (batchmode).
- Lancement : bouton « Hunger Games (F10) » dans le village, ou en ligne de commande `-hgMode`, `-hgArena <ForetRiviere|DesertAride|ToundraGelee|RuinesJungle|Volcan>`, `-hgSmoke`, `-hgWinnersTest`.
- 24 tributs, 2 par district, 6 archétypes (Carrière, Survivant, Assassin, Soigneur, Stratège, Outsider) et 9 compétences inégales.
- Personnalité OCEAN + MBTI (struct `Personality` de CubeAI) qui pilote l'agressivité, le courage, les alliances et les trahisons.
- Planificateur GOAP A* (HGGoap) : zone, Corne d'abondance, caisses, baies, eau, soins, feu, cachette, pièges, embuscade, attaque.
- Besoins : santé, faim, soif, endurance, froid, saignement, moral. Zone qui rétrécit jusqu'à ce qu'il ne reste qu'un vainqueur.
- HUD en français : compteur X / 24, jour et heure, zone, fil des événements, fiche du tribut, vitesses pause/1x/2x/4x/8x.

## Reste à faire (bloqué : licence Unity indisponible sur la box)
1. `unity.sh HGEditor.All` : import des FBX UACP, contrôleurs d'animation, création des 2 scènes et des Build Settings.
2. Smoke tests Xvfb, captures dans `/workspace/cubeai/smoke/hg/`, build Windows et release v0.3.0.

## v0.3.0 — vérifié dans Unity (6000.3.28f1)

- Import de l'Ultimate Animated Character Pack (34 modèles, rig Generic, 11 clips : Idle, Walk, Walk_Carry, Punch, Shoot_OneHanded, RecieveHit, PickUp, SitDown, StandUp, Defeat, Victory) : contrôleurs générés par `HGEditor.All`.
- Smoke test automatique : `CubeAI.x86_64 -hgSmoke -hgArena <ForetRiviere|DesertAride|ToundraGelee|Volcan|RuinesJungle>` → 32 vérifications par partie (lignes `[HGTEST]` du Player.log), partie complète accélérée jusqu'à la scène des vainqueurs. Résultat : 5 arènes × 32 = 160/160 PASS, 0 erreur console.
- Corrections après les tests : noms des animations UACP (Defeat pour la mort, RecieveHit, SitDown), NullReferenceException en combat quand la cible meurt, HUD sur panneaux sombres lisibles, décor masqué entre la caméra et le tribut suivi, zone matérialisée par des pylônes, 2e et 3e sur le podium, lanceur du village passé sur **F10** (F9 = charger).

## v0.3.1 — tributs plus humains

- **Pourquoi ils semblaient robotiques** : le clip Walk du pack (vitesse naturelle mesurée ≈ 0,93 m/s à l'échelle des tributs) était joué à vitesse 1 pendant qu'ils se déplaçaient à 2,2–4,4 m/s → pieds qui glissent ; demi-tours instantanés, vitesse constante, et 24 Idle parfaitement synchronisés.
- **Retarget UAL tenté puis abandonné** : le squelette UACP (Quaternius 2019) n'a pas les jambes sous `Hips` (`Transform 'Hips' is not an ancestor of 'UpperLeg.L'`), Unity refuse l'avatar Humanoid. On garde les clips UACP (Generic) et on corrige le mouvement.
- **Locomotion** : accélération / freinage, virages progressifs (ralentit dans les virages serrés), cadence de pas = vitesse réelle / vitesse naturelle du clip, posture penchée en course, voûtée et essoufflée quand épuisé, Idle désynchronisés, tête tournée vers la menace, séparation entre tributs.
- **Course + stamina** : marche 1,15–1,5 m/s, course 2,6–4,2 m/s (Agilité, Endurance) quand ils fuient, chassent, ripostent, se ruent sur la Corne ou fuient la zone. La course vide la stamina (9/s × (1,35 − Endurance)), le combat aussi ; marche et repos la rechargent. Sous 8 : épuisé, plus de course jusqu'à 35.
- **Bulles** (touche **B**) : prénom + district, barre de santé, barre de stamina, état en français (Fuit X, Chasse X, Combat X, Touché !, À terre !, Épuisé, Boit, Pille la Corne, Allié de X…), liseré couleur d'alliance, taille/opacité selon la distance, masquées derrière le décor, sans chevauchement.
- **Réactions aux coups** : RecieveHit + recul + sonné 0,3–0,9 s + se tourne vers l'agresseur ; gros coup ou santé basse → chute (SitDown/StandUp) ; puis riposte, fuite (névrosisme / adversaire plus fort), appel aux alliés (extraversion) ou supplication (agréabilité), l'agresseur peut épargner. Mort : effondrement puis chute en arrière jusqu'au sol.
- **Portées de mêlée** (centre à centre) : Poings 0,75 · Dague 0,85 · Hachette 1,05 · Marteau 1,10 · Hache 1,20 · Épée 1,25 · Faux 1,40 · Lance 1,60. Le coup part seulement face à la cible (< 25°) et si elle sera encore à portée ; les dégâts tombent à l'impact (0,24 s) si elle est toujours à portée (+5 cm) et devant (< 50°), sinon coup dans le vide. Esquives visibles (pas de côté).
