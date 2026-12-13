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


## v0.4.0 — vrai GOAP, cachettes, coopération de groupe, relief et nature

### Planificateur
Chaque tribut évalue **tous ses buts** (score d'utilité, hystérésis +0,2 sur le but en cours), puis tente de les planifier du plus utile au moins utile : A* sur 26 faits (bitmask `HGF`), 38 actions avec préconditions symboliques **et procédurales** (une caisse existe ? un rocher à < 45 m ?) et un **coût dynamique** (trajet réel, compétences, personnalité, danger). Plans de 1 à 5 étapes, ex. *Ramasser du bois → Ramasser des pierres → Tailler une lance*, *Gagner un abri → Se cacher → Tendre une embuscade*, *Poser un piège sur un sentier → Attirer dans le piège*.

Faits : Armé, Bien armé, Arc, Vivres, Eau, Rassasié, Hydraté, En forme, Dans la zone, Cible abattue, Caché, À couvert, Piège posé, Kit, Reposé, Au chaud, Bois, Pierres, Terrain repéré, Cible attirée, Cible prise à revers, En sécurité, Allié aidé, Allié nourri, De garde, Avec le groupe.

### Buts (utilité)
| But | Utilité |
|---|---|
| Survivre à la zone | 2,2 si hors zone |
| Fuir X | 0,35 + peur·1,3 (peur = rapport de menace, PV, névrosisme, courage) |
| Riposter / Éliminer X | 0,3 + agressivité·0,55 + courage·0,35 + écart de menace·0,9 (+0,45 fin de partie, +0,45 riposte, +0,35 cible commune) |
| Se mettre à couvert | 0,2 + peur·0,9 + discrétion·0,3 |
| Secourir X (allié appelé à l'aide) | 0,95 + 0,35·agréabilité + 0,3·courage |
| Soigner X (allié < 55 PV) | 0,45 + 0,5·agréabilité + blessure·0,4 |
| Partager avec X | 0,35 + 0,55·agréabilité |
| Monter la garde (sentinelle du groupe) | 0,8 + 0,2·conscience |
| Rejoindre le groupe (> 16 m du camp) | 0,38 + 0,25·extraversion |
| Attaque groupée sur X (cible commune) | 0,5 + 0,3·agressivité + écart de menace·0,6 (+0,2 chasseur) |
| Boire / Manger | (soif)²·1,75 / (faim)²·1,5 |
| Se soigner | (1−PV)^1,4·1,5 + saignement·0,4 |
| Se réchauffer (toundra) | (froid)²·1,5 |
| Récupérer | (1−stamina)²·1,1 |
| Trouver une arme / Mieux s'armer | 0,68 (+0,25 fin) / 0,22 + 0,35·artisanat |
| Faire des provisions / réserves d'eau | 0,28–0,3 + 0,2·conscience (+0,25 cueilleur, +0,2 désert/volcan) |
| Repérer le terrain | 0,12 + 0,35·tactique (+0,3 éclaireur) |
| Piéger un sentier | 0,18 + 0,4·artisanat (+0,3 trappeur) |
| Chasser X | 0,1 + 0,45·agressivité (+0,65 fin, +0,25 chasseur) |
| Se terrer | 0,12 + … |

Près d'un combat (< 15 m, < 2,5 s), seuls les buts de combat / fuite / secours / couvert restent candidats.

### Actions (préconditions, effets, coût)
| Action | Préconditions | Effets | Coût |
|---|---|---|---|
| Rejoindre la zone | — ; pas InZone | +InZone | 1 + trajet |
| Piller la Corne d'abondance | — ; pas WellArmed | +Armed + WellArmed + HasFood + HasKit | Corne ouverte · trajet + 2 + 5(1−courage) − 2·mêlée + 2,5·ennemis proches(1−mêlée) |
| Fouiller une caisse | — ; pas HasKit | +HasKit + HasFood | caisse dans la zone · trajet + 2 + (1−survie) |
| Fouiller un cadavre | — ; pas HasKit | +HasKit + HasFood + HasWater | cadavre non fouillé à < 30 m · trajet + 1,5 + 3·agréabilité |
| Ramasser du bois | — ; pas HasWood | +HasWood | arbre/tronc · trajet + 0,8 |
| Ramasser des pierres | — ; pas HasStone | +HasStone | rocher/galets · trajet + 0,8 |
| Tailler une lance | HasWood + HasStone ; pas WellArmed | +Armed + WellArmed ; −HasWood + HasStone | bois + pierres · 1,2 + 2,5(1−artisanat) + 3 si ennemi proche |
| Fabriquer un arc | HasWood + HasKit ; pas HasBow | +Armed + WellArmed + HasBow ; −HasWood + HasKit | bois + kit (corde) · 3 + 4(1−artisanat) + 4(1−tir) |
| Cueillir des baies | — ; pas HasFood | +HasFood | trajet + 1 + 2(1−survie) |
| Remplir sa gourde | — ; pas HasWater | +HasWater | point d'eau · trajet + 1,5 (+1,5 désert/volcan) + 2(1−survie) |
| Voler des provisions | — ; pas HasFood | +HasFood + HasWater | ennemi occupé avec des vivres à < 25 m · trajet + 3 + 5(1−discrétion) + 4·agréabilité + 2·névrosisme |
| Manger | HasFood | +Fed ; −HasFood | nourriture · 1 (+3 si ennemi proche) |
| Boire | HasWater | +Hydrated ; −HasWater | eau · 1 (+2 si ennemi proche) |
| Se soigner | HasKit | +Healthy ; −HasKit | kit · 2 − survie (+2 si ennemi proche) |
| Panser ses plaies | AtCover | +Healthy | à l'abri · 6 + 4(1−survie) |
| Gagner un abri | — ; pas AtCover | +AtCover | abri libre atteignable dans la zone · trajet + 0,5 + 2(1−dissimulation) |
| Se cacher | AtCover ; pas Hidden | +Hidden | à l'abri · 0,5 + 1,5(1−discrétion)(1−dissimulation) |
| Semer son poursuivant | Hidden | +Safe | caché · 0,5 + 1,5(1−discrétion) |
| Se reposer à l'abri | AtCover | +Rested | à l'abri · 3 (+6 si ennemi proche, −1,5 si un allié monte la garde) |
| Faire un feu | HasWood | +Warm ; −HasWood | bois · 2 + (1−survie) (+5 si ennemi proche : la fumée trahit) |
| Repérer depuis les hauteurs | — ; pas Scouted | +Scouted | point haut à < 45 m · trajet + 1 + 2(1−tactique) |
| Poser un piège sur un sentier | HasKit ; pas TrapSet | +TrapSet ; −HasKit | kit · près d'un point d'eau / passage · trajet + 1 + 4(1−artisanat) |
| Attirer dans le piège | TrapSet | +TargetLured | piège posé + cible connue · 2 + 3(1−agilité) + 2(1−tactique) + 2(1−courage) |
| Attaque surprise | TargetLured | +TargetDown | cible attirée · 1 |
| Tendre une embuscade | Hidden + Armed | +TargetDown | caché + armé · 0,5 + 2(1−discrétion) + 0,3·trajet |
| Prendre à revers | Armed ; pas Flanked | +Flanked | armé + un allié engage déjà la cible · 1 + 2(1−tactique) + trajet |
| Attaque coordonnée | Armed + Flanked | +TargetDown | armé + en position de revers · 0,8 + 2(1−mêlée) |
| Tirer à l'arc | HasBow | +TargetDown | arc · 1,5 + 4(1−tir) + trajet×0,3 |
| Attaquer | Armed | +TargetDown | armé · trajet + 4,5 + 4(1−agressivité) + 3(1−mêlée) + 3·max(0, menace cible − la sienne) (+2 si cible à > 10 m) |
| Attaquer à mains nues | — ; pas Armed | +TargetDown | non armé · trajet + 9 − 3·agressivité + 6·max(0, écart de menace) (+4 si la cible est armée, −6 quand ≤ 4 survivants) |
| Fuir | — ; pas Safe | +Safe | menace connue · 3,5 + 2,5·courage (+3 si épuisé, −2 si menace à < 4 m) |
| Appeler à l'aide | — ; pas Safe | +Safe | menace connue, allié à < 30 m, dernier appel > 12 s · 1 + 2(1−extraversion) |
| Partager des vivres | HasFood | +AllyFed ; −HasFood | nourriture + allié affamé · trajet + 1 + 3(1−agréabilité) |
| Soigner un allié | HasKit | +AllyHelped ; −HasKit | kit + allié blessé · trajet + 1 + 2(1−agréabilité) |
| Secourir un allié | Armed | +AllyHelped | armé + appel à l'aide · trajet + 1 + 2(1−courage) |
| Secourir à mains nues | — ; pas Armed | +AllyHelped | non armé + appel à l'aide · trajet + 4 + 2(1−courage) |
| Monter la garde | — ; pas Guarding | +Guarding | en alliance · trajet jusqu'au camp + 1 + 2(1−conscienciosité) |
| Rejoindre le groupe | — ; pas WithGroup | +WithGroup | en alliance · trajet jusqu'au camp + 0,5 |

« trajet » = distance / 8 × (1,25 − 0,35·agilité) + montée × 0,15.

### Cachettes et détection
Buisson 0,65 · bosquet 0,55 (3 places) · rocher 0,55 · hautes herbes 0,45 (2) · tronc couché 0,4 · ruine 0,6 (2) · abri rocheux sous surplomb 0,9 (3). Détection = distance ÷ (1 − dissimulation × (0,55 + 0,45·discrétion)) × (1,2 − 0,4·tactique), portée de vue 22 + 14·tactique (+10 après repérage) + 1,5 × hauteur au-dessus de la cible, et **ligne de vue** (relief et obstacles bloquent).

### Jamais spectateur d'un combat
Causes trouvées (journal `[HGIDLE]` du smoke test : action, plan, chemin, vitesse, cible) et corrections :
1. **Chemin terminé sans être arrivé** : `GoTo` réutilisait un chemin déjà parcouru ⇒ tribut planté. Le chemin est recalculé.
2. **Recalcul de chemin à chaque image** vers une cible mobile : le 1er point (la cellule actuelle) faisait freiner à 0. Points trop proches sautés, tolérance de 2,5 m pour les cibles lointaines.
3. **Pas d'approche trop court en mêlée** : le point d'approche tombait à moins de 0,4 m et était « atteint » sans bouger. Approche à 0,5 × portée, seuil d'arrivée final 0,2 m.
4. **Adversaire à portée mais plan non combat** (appel à l'aide, abri, gourde) : le tribut regardait. Il frappe désormais (jeu de jambes de combat).
5. **Recharge entre deux coups** : il tourne autour de la cible au lieu de rester statique.
6. **Replanning toutes les 1,1–1,7 s** qui remettait à zéro boire / remplir sa gourde / cueillir : ces actions ne finissaient jamais (morts de soif). Un travail en cours n'est plus interrompu, sauf combat à moins de 8 m.
7. **Boire / manger / se soigner à côté d'un combat** : on s'écarte d'abord de 6 m.
8. **Appel à l'aide en boucle** : précondition « menace connue + dernier appel > 12 s + pas déjà secouru ».
9. **Signal de combat trop large** : seul un vrai contact (à portée, coup porté) déclare un combat.
10. Filet de sécurité : immobile > 0,15 s à moins de 15 m d'un combat ⇒ « Se repositionner ».

Équilibrage : soif/faim/froid ralentis (les morts viennent surtout des combats et du champ de force), dégâts ×2,4 en mêlée et ×1,8 à l'arc, champ de force final à 6 m et moins brutal, chasse renforcée quand la zone se resserre.

### Groupe (tableau noir partagé)
Rôles par compétences (chasseur, éclaireur, cueilleur, trappeur, soutien), cible commune (tirs concentrés), prise à revers coordonnée, appels à l'aide → secours, sentinelle quand un membre mange/boit/dort, partage de vivres, soins d'un allié, camp choisi sur la meilleure cachette proche. Les trahisons restent possibles (désespoir, fin de partie, allié vulnérable).

### Arène
Relief analytique par biome : collines Perlin, dunes (désert), terrasses (ruines, toundra), cône et cratère (volcan), ravin avec rivière (forêt, ruines, toundra), mares/oasis/lave creusées, cuvette au bord. Pente : vitesse × clamp(1 − pente·0,9 ; 0,55 ; 1,15) et stamina en montée ; pentes > ~44° non praticables. ~400–600 éléments de nature (bosquets, arbres, buissons à baies, rochers, hautes herbes, fleurs, fougères, galets, troncs, abris rocheux, ruines), sans ombre pour les petites plantes et matériaux teintés partagés.
