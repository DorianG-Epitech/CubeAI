# CubeAI – GOAP + MBT façon Kingdom Come: Deliverance II, avec des cubes

Projet Unity autonome qui implémente le système d'IA présenté par Warhorse Studios
(« GOAP et Modular Behavior Trees dans KCD2 ») dans un petit village médiéval peuplé de
PNJ-cubes (avec des yeux), et un **contrôleur joueur à la première personne** qui peut
parler, ramasser, porter, lancer, donner des objets et attaquer.

> Statut de chaque concept de la présentation : voir [`docs/spec_checklist.md`](docs/spec_checklist.md).

## Aperçu

| | |
|---|---|
| ![MBT + collecteur](docs/screenshots/10_jan_mange_cuillere_mbt.png) | ![Slide 38](docs/screenshots/17_slide38_hana_plan.png) |
| ![KCD1 vs KCD2](docs/screenshots/16_kcd1_nettoyage_vs_kcd2_combat.png) | ![Nuit, torche](docs/screenshots/18_nuit_torche_garde.png) |

Résultat du dernier test automatique : **61 PASS / 0 FAIL** ([`docs/smoke_results.txt`](docs/smoke_results.txt)).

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

## Le village

Taverne (Marta l'aubergiste, tables avec bol/cuillère/fourchette, comptoir, tonneau, fourneau),
maisons avec lits et coffres, ferme (Petr plume des poulets puis fait des chaussures), forge (Bohdan),
puits, marché, écurie (deux chevaux, une charrette), poste de garde avec son coffre, rempart nord
avec deux créneaux (Radek à l'arc, Lida aux rochers), et deux bandits qui attaquent à 22h.
Les bancs « KCD1 » et « KCD2 » sur la place comparent les deux approches.

## Limitations

- Testé automatiquement sous Linux (Xvfb) ; le build Windows n'a pas été lancé sur un vrai PC.
- Navigation : grille A* maison (0,5 m) plutôt que NavMesh.
- Animations procédurales simples (cubes).
- ~100 actions (48 XML + 52 générées) au lieu de 171 ; 9 unstances au lieu de 616.
- L'heuristique de l'A* n'est pas strictement admissible avec les actions multi-éléments
  (comme le note la présentation, la recherche reste petite en pratique).

## Crédits

Concepts : présentation de Warhorse Studios sur l'IA de *Kingdom Come: Deliverance II*
(GOAP + Modular Behavior Trees). Implémentation : projet de démonstration indépendant.
