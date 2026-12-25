# CubeAI – GOAP + MBT façon Kingdom Come: Deliverance II

Projet Unity autonome qui implémente le système d'IA présenté par Warhorse Studios
(« GOAP et Modular Behavior Trees dans KCD2 ») dans un petit village médiéval peuplé de
PNJ-cubes (avec des yeux), et un **contrôleur joueur à la première personne** qui peut
parler, ramasser, porter, lancer, donner des objets et attaquer.

> Statut de chaque concept de la présentation : voir [`docs/spec_checklist.md`](docs/spec_checklist.md).

**v0.2 – « la vie du village »** : les cubes deviennent des **personnages Quaternius animés** (touche **K**
pour revenir aux cubes), le village est reconstruit avec le *Medieval Village MegaKit*, et chaque PNJ a une
**personnalité OCEAN / MBTI**, une **famille**, des **besoins**, des **émotions**, des **relations**, un **métier**
et un **emploi du temps**. Tout reste piloté par le même GOAP + MBT + recherche d'état.

| | |
|---|---|
| ![Village](docs/screenshots/v2/v2_01_village_quaternius.png) | ![Fiche PNJ](docs/screenshots/v2/v2_28_fiche_pnj.png) |
| ![Messe](docs/screenshots/v2/v2_23_messe.png) | ![Repas en famille](docs/screenshots/v2/v2_22_repas_famille.png) |
| ![Lavoir](docs/screenshots/v2/v2_13_lavoir.png) | ![Taverne](docs/screenshots/v2/v2_30_soiree_taverne.png) |

## Aperçu

| | |
|---|---|
| ![MBT + collecteur](docs/screenshots/10_jan_mange_cuillere_mbt.png) | ![Slide 38](docs/screenshots/17_slide38_hana_plan.png) |
| ![KCD1 vs KCD2](docs/screenshots/16_kcd1_nettoyage_vs_kcd2_combat.png) | ![Nuit, torche](docs/screenshots/18_nuit_torche_garde.png) |

Résultat du dernier test automatique : **105 PASS / 0 FAIL** (61 de la v0.1 + 44 de la v0.2) ([`docs/smoke_results.txt`](docs/smoke_results.txt)).

## Lancer

- **Windows** : télécharger le zip de la Release, dézipper, lancer `CubeAI.exe`.
- **Linux** : `Builds/Linux/CubeAI.x86_64` après un build.
- **Éditeur** : Unity **6000.3.28f1**, ouvrir le dossier, scène `Assets/CubeAI/Scenes/Main.unity`, Play.
  Toute la scène est construite au démarrage par `Bootstrap` (aucun prefab à configurer).
- **Build en ligne de commande** :
  `Unity -batchmode -quit -projectPath . -executeMethod CubeBuild.BuildWindows` (ou `BuildLinux`, `Setup`).
- **Test automatique** : `CubeAI.x86_64 -smoke <dossier>` → joue tous les scénarios, prend des captures
  et écrit `<dossier>/results.txt` (PASS/FAIL), puis quitte. Sous Linux sans écran : `xvfb-run -a …`.

## Commandes

| Touche | Action |
|---|---|
| ZQSD / WASD | Se déplacer |
| Souris | Regarder |
| Maj | Courir |
| Espace | Sauter |
| C / Ctrl | S'accroupir (les PNJ vous voient deux fois moins loin) |
| E | Parler à un PNJ / ramasser un objet / prendre dans un coffre |
| F | Donner l'objet tenu au PNJ visé |
| Clic gauche | Attaquer (poing, épée, gourdin ; l'arc tire une flèche) |
| Clic droit | Lancer l'objet tenu |
| G | Lâcher l'objet tenu |
| H | Crier (réveille et alerte les PNJ proches) |
| 1-6 / molette | Barre rapide (dans un dialogue : 1-9 = choix) |
| Échap | Fermer le dialogue |
| F1 | Aide |
| M | Menu des scénarios (slide 38, KCD1 vs KCD2, faim, bandits, sauvegarde…) |
| N | Jour / nuit |
| T | Vitesse du temps |
| F5 / F9 | Sauvegarder / charger (chargement = recherche d'état avec actions Instant, slide 64) |
| P | Priorité des actions dans l'A* ON/OFF (slide 38) |
| O | Sélection d'actions ON/OFF (slide 53) |
| Tab | Overlay de debug IA |
| F2 / F3 / F4 | Cônes de perception / chemins / étiquettes |
| F6 | Page suivante du panneau (état & plan / MBT & collecteur / GOAP, utilité, perception, mémoire) |
| V | Sélectionner le PNJ visé · `[` `]` PNJ précédent / suivant |
| I | **Fiche du PNJ** (personnalité OCEAN/MBTI, besoins, émotions, famille, relations, souvenirs, plan) |
| K | Personnages Quaternius ↔ cubes |
| F7 | Toits visibles / masqués (voir l'intérieur des maisons) |
| J | Tenue paysanne / noble (les PNJ réagissent) |

## Correspondance systèmes ↔ slides

| Système | Fichiers | Slides |
|---|---|---|
| Modular Behavior Trees : séquences, sélecteurs, boucles, variables typées (dont un struct `FoodOrder`), messages, sous-arbres, debug visuel | `Scripts/MBT/Mbt.cs`, `Trees.cs`, `UI/DebugOverlay.cs` | 5-12, 66-71 |
| Inconvénients KCD1 (état dans l'arbre, In/Loop/Out, pas de transition) – banc KCD1 vs banc KCD2 | `Trees.cs` (`Assis (KCD1)`, `Nettoyage KCD1 (Out)`, `Assis (KCD2)`) | 13, 69-71 |
| GOAP faim : Manger / Cuisiner / Commander / Acheter / Travailler, A*, alternatives | `Scripts/Core/Goap.cs`, `GoapHungerNode` | 23-24 |
| État du PNJ en éléments (mains, posture, unstance, équipement, mini-jeu, objet mis de côté, cheval, objets à rendre, combat) | `Scripts/Core/Elements.cs` | 25-33 |
| Actions (préconditions/effets, XML, urgences, priorités, multi-éléments, générées depuis les unstances, combinées) | `Scripts/Core/Actions.cs`, `ActionDb.cs`, `Resources/NpcActions.xml`, `Resources/Unstances.xml` | 34-35, 55-60, 62 |
| Recherche d'état A* (coût 1, priorité, sélection d'actions, statistiques) | `Scripts/Core/StateSearch.cs` | 37-38, 53-54 |
| Décorateurs d'éléments + nœud d'action + collecteur d'état requis | `Mbt.cs` (`ElementDecoratorNode`, `AnimActionNode`, `RequiredStateCollector`) | 39-52 |
| Exécution du plan (marche, durée selon urgence, effets dans le monde, revalidation) et augmentation de l'état requis (obligations, torche la nuit) | `Scripts/AI/Npc.cs` | 31-33, 62, 72 |
| Sauvegarde / chargement par recherche Instant | `Scripts/Game/SaveLoad.cs` | 64 |
| Perception, mémoire, réactions au joueur, automate de combat, dialogue | `Scripts/AI/NpcBrain.cs`, `NpcDialogue.cs` | 33 + gameplay |
| Joueur FPS | `Scripts/Player/PlayerCtl.cs`, `UI/Hud.cs` | – |

## v0.2 : la vie du village

### Personnages, animaux et décor (Quaternius, CC0)
- 25 villageois humanoïdes (*Ultimate Modular Men / Women*, rig Humanoid) animés par la
  *Universal Animation Library* : marche, course, assis, couché, agenouillé, prière, travail, danse, combat…
  Les objets tenus sont de vrais modèles (hache, balai, seau, louche, livre, chope, épée…) accrochés aux mains (IK).
- Les enfants sont plus petits (taille selon l'âge) ; tout le monde vieillit (1 an tous les 12 jours).
- Animaux : 2 vaches, cochon, 2 moutons, âne, chien (Brok suit son maître), chevaux montables, poules.
  Ils broutent dans l'enclos et fuient si vous courez arme à la main.
- Village reconstruit : murs modulaires avec portes et fenêtres, toits en tuiles, cheminées, planchers,
  église (bancs, autel, lutrin), cimetière, cabane de la guérisseuse, four à pain, lavoir et étang de pêche,
  champs (cultures selon la saison), enclos, forêts, buissons, fleurs, rochers.

### Personnalité (comme les Gloubs)
- Chaque PNJ a 5 traits **OCEAN** ; le type **MBTI** en est dérivé (ex. `ENFJ-T`, « le protagoniste »).
- Traits dérivés : courage, agressivité, commérage, ardeur au travail, piété, sociabilité, curiosité.
- Ils modifient les coûts et les choix (travail, prière, taverne, bavardage), le **ton** des répliques,
  les réactions (peur ou colère face à une arme), la propension à dénoncer un voleur, etc.

### Familles et société
- 7 familles avec foyer, table familiale et chaises : conjoints, enfants, grands-parents, frères et sœurs.
- Relations PNJ ↔ PNJ (amitié, romance, rancune, liens de parenté) qui évoluent en discutant.
- **Conversations PNJ ↔ PNJ** à tour de rôle, **rumeurs** qui se propagent (vos actes aussi) → **réputation**.
- Souvenirs datés, deuil, **héritage** au conjoint ou aux enfants, tombe au cimetière, veuvage,
  grossesse et naissance (berceau, personnalité mélangée des parents).

### Besoins, émotions, santé
- Faim (GOAP), soif, fatigue, saleté, solitude, ennui → boire au puits, se laver, dormir, bavarder, taverne…
- Joie, tristesse, colère, peur → humeur affichée dans la fiche et dans le dialogue.
- Maladies contagieuses soignées (payant) par la guérisseuse, blessures, ivresse, vêtements trempés.

### Emplois du temps, économie, loi
- Métiers : curé, guérisseuse, marchand, boulangère, bûcheron, serveuse, mère au foyer, mendiant, enfants…
  Salaire à 18h, repas en famille, messe le dimanche, soirée à la taverne (danse, dés, toasts), coucher des enfants.
- Le joueur a une bourse : acheter (pain, bière, saucisse, remède, articles de l'étal), donner l'aumône.
- **Vol** : un témoin = amende, colère, rumeur ; le garde vient vous arrêter (payer, négocier ou refuser).
  Entrer chez quelqu'un la nuit est aussi remarqué.

### Monde
- Calendrier (jours, dimanche, 4 saisons de 3 jours), température, météo (soleil, nuages, pluie, orage,
  brouillard, neige) : les PNJ s'abritent sous la pluie, se chauffent quand il fait froid.

### Nouvelles postures et actions
- Postures : debout, assis, couché, **agenouillé**, **adossé** (+ accroupi du joueur).
- 42 unstances (9 en v0.1) → 256 actions générées : prier à l'autel / sur un banc, prêcher, pêcher, fendre du bois,
  laver le linge, coudre, pétrir, cuire le pain, traire, balayer, essuyer les tables, servir, mendier, jouer aux osselets,
  s'asseoir par terre, s'adosser, lire, s'entraîner au mannequin, préparer un remède, vendre à l'étal, danser,
  jouer aux dés, trinquer, se laver, boire au puits, se recueillir sur une tombe, pleurer…

## Le village

Taverne (Marta l'aubergiste, tables avec bol/cuillère/fourchette, comptoir, tonneau, fourneau),
maisons avec lits et coffres, ferme (Petr plume des poulets puis fait des chaussures), forge (Bohdan),
puits, marché, écurie (deux chevaux, une charrette), poste de garde avec son coffre, rempart nord
avec deux créneaux (Radek à l'arc, Lida aux rochers), et deux bandits qui attaquent à 22h.
Les bancs « KCD1 » et « KCD2 » sur la place comparent les deux approches.

## Limitations

- Testé automatiquement sous Linux (Xvfb) ; le build Windows n'a pas été lancé sur un vrai PC.
- Navigation : grille A* maison (0,5 m) plutôt que NavMesh.
- Mode cubes : animations procédurales simples.
- 42 unstances au lieu de 616 (mais 256 actions générées + 48 XML).
- Pas de modèle de poule chez Quaternius (les poules restent des cubes) ; cochon et moutons n'ont qu'une animation d'attente.
- Les mains du joueur restent procédurales ; certaines tenues Quaternius font un peu modernes.
- L'heuristique de l'A* n'est pas strictement admissible avec les actions multi-éléments
  (comme le note la présentation, la recherche reste petite en pratique).

## Crédits

**Assets 3D : [Quaternius](https://quaternius.com) – licence CC0** (domaine public) : Ultimate Modular Men & Women,
Universal Animation Library, Farm Animals / Ultimate Animated Animals, Medieval Village MegaKit,
Fantasy Props / Furniture, Ultimate Food, Medieval Weapons, Crops, Stylized Nature MegaKit.
Seuls les fichiers utilisés sont importés (`Assets/CubeAI/Resources/Q`, voir `Q/License`).

Concepts : présentation de Warhorse Studios sur l'IA de *Kingdom Come: Deliverance II*
(GOAP + Modular Behavior Trees). Implémentation : projet de démonstration indépendant.

## v0.6.0 — Plus de files indiennes, combats évalués

Chemins et destinations personnalisés, évitement latéral et formation de groupe côte à côte ; estimation des chances de victoire (groupe adverse, PV, armes, terrain) intégrée aux utilités et coûts GOAP, affichée dans les bulles et la fiche. Détails : [docs/hunger_games.md](docs/hunger_games.md).

## v0.5.0 — Vraie course et Hunger Games réalistes

Vrai clip de course (emprunté à la version 2019 du pack, même squelette), gong et bain de sang à la Corne (meilleures armes au centre), meute des Carrières qui finit par se déchirer, canon et annonce du soir des tombés, jour/nuit, sponsors ciblés, Juges (festin, mur de feu, brouillard) quand l'arène stagne, finale au jour 6 (alliances rompues, champ resserré). 87 % des morts viennent des combats (10 parties, 74 à 98 % selon le biome). Détails : [docs/hunger_games.md](docs/hunger_games.md).

## v0.4.0 — Vrai GOAP, cachettes, coopération, relief

Buts notés par utilité (besoins, personnalité, compétences, menaces, alliance, fin de partie), 38 actions à préconditions et coûts dynamiques (trajet réel, compétences, danger) enchaînées par A*, 7 types de cachettes (buisson, bosquet, rocher, hautes herbes, tronc, ruine, abri rocheux) avec détection en ligne de vue, groupes coordonnés (rôles, cible commune, prise à revers, secours, sentinelle, partage, soins), arène en relief (collines, ravin et rivière, terrasses, volcan) et nature dense. Plus aucun tribut spectateur d'un combat (mesuré par le smoke test). Détails : [docs/hunger_games.md](docs/hunger_games.md#v040--vrai-goap-cachettes-coopération-de-groupe-relief-et-nature).

## v0.3.0 — Mode Hunger Games

Bouton « ▶ Hunger Games (F10) » dans le village (ou `-hgMode`, `-hgArena <ForetRiviere|DesertAride|ToundraGelee|RuinesJungle|Volcan>`) : 24 tributs aléatoires (Ultimate Animated Character Pack, Quaternius CC0) avec personnalité OCEAN/MBTI, 9 compétences inégales, GOAP de survie et de combat, alliances / solitaires / trahisons, 5 arènes aléatoires, zone qui rétrécit et scène des vainqueurs. Détails : [docs/hunger_games.md](docs/hunger_games.md). Test automatique : `-hgSmoke` (32 vérifications par partie, 160/160 sur les 5 arènes).


## Mode Live TikTok 24/7 (v0.7.0)

CubeAI inclut un mode **Hunger Games Live TikTok (9:16 — 1080×1920)** avec boucle automatique infinie, caméra réalisateur, commandes chat (`!join`, `!vote`, `!stats`), cadeaux TikTok convertis en parachutes sponsors, Hall of Fame persistant, audio procédural et VFX de combat, accompagné de son pont Node.js (`tiktok-bridge/`).

Voir le guide complet en français : [`docs/live_tiktok.md`](docs/live_tiktok.md) et l'audit v0.7.0 : [`docs/v070_audit.md`](docs/v070_audit.md).
