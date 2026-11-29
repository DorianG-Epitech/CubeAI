# CubeAI – checklist de la spécification (talk Warhorse « GOAP + MBT dans KCD2 »)

Légende : ✅ implémenté et vérifié par le test automatique (`-smoke`) · 🟡 partiel (raison indiquée)

Les numéros de slides renvoient au PDF de la présentation. « Test » = ligne du fichier `smoke/results.txt`.

| Slides | Concept | Statut | Où / comment c'est visible |
|---|---|---|---|
| 5-9 | MBT modulaires : variables de types définis par l'utilisateur, messages aux PNJ et objets, sous-arbres comme appels de fonction | ✅ | `Scripts/MBT/Mbt.cs` : `Blackboard` + `VarType` (Wuid, NpcRef, `FoodOrder` struct utilisateur), `SendMsgNode`/`WaitMsgNode` (client → aubergiste « Commande »/« Servi », PNJ → Fourneau « allumer/éteindre »), `SubTreeNode`. Overlay Tab page 2 : variables + boîte de réception. |
| 10-12 | Debug visuel des MBT | ✅ | Overlay (Tab, F6 page 2) : arbre coloré (en cours / réussi / échec / non visité), infos par nœud. Capture 08, 10. |
| 13 | Inconvénients KCD1 : état caché dans le MBT, In/Loop/Out, pas de transitions | ✅ | Banc « KCD1 » (Vojta) vs banc « KCD2 » (Zdena) : `Assis (KCD1)` garde l'état dans l'arbre (visuel seulement) et doit jouer `Nettoyage KCD1 (Out)` avant de combattre ; Zdena se lève en dégainant en une action. Tests « KCD1 … Out » et « KCD2 … 1 action Fast ». Captures 15-16. |
| 23-24 | GOAP : faim, Manger / Cuisiner / Commander, préconditions, effets, coût, A* | ✅ | `Scripts/Core/Goap.cs`. Jan planifie Commander → Manger (argent), Cuisiner → Manger (ingrédients, moins cher), Manger (nourriture), Travailler → … (rien). Énumération de solutions alternatives. Chaque action GOAP est exécutée par un sous-arbre MBT. Captures 03, 06. |
| 25 | Portée GOAP KCD2 = état d'un seul PNJ ; le MBT spécifie l'état requis ; l'état persiste après la fin du MBT | ✅ | `NpcState` vit dans le PNJ (`Elements.cs`), jamais dans l'arbre. Test « PNJ en discussion garde sa posture », Hana reste couchée jusqu'au comportement suivant. |
| 26-27 | Éléments Main gauche / Main droite, Posture (debout, assis, allongé, cheval, charrette, accroupi) | ✅ | `El.LeftHand/RightHand/Stance`. Panneau debug page 1 « État courant ». |
| 28-29 | Unstance avec In-Loop-Out, données (XML), réactions aux coups, sous-systèmes | ✅ | `Resources/Unstances.xml` (9 unstances : plumer, cordonnier, cuisiner, bière, forger, puits, s'avachir, dormir sur table, quêteur). Réactions aux coups selon posture (`NpcBrain.OnHit` : tombe du banc, sursaut au lit, cheval qui se cabre, recul + objet lâché). 🟡 616 unstances dans KCD2 → 9 ici (même mécanisme, données réduites). |
| 30 | Changer d'équipement | ✅ | `El.Equipment` (vêtements / sous-vêtements / armure) – Hana se déshabille au coffre avant de se coucher, Tomas met son armure pour patrouiller. |
| 31 | Mini-jeu (arc depuis le créneau, rochers) | ✅ | `El.Minigame` : Radek tire à l'arc depuis le Créneau Est, Lida lance des rochers depuis le Créneau Ouest contre les bandits (22h). Captures 20. Tests slide 32. |
| 31 | Objet mis de côté | ✅ | `El.ItemSetAside` : frappée, Hana lâche son bol → l'obligation de le remettre en place est ajoutée automatiquement aux requêtes Default/Slow. Si le joueur ramasse l'objet, le PNJ l'oublie et râle. |
| 32-33 | Utilisation du cheval + réservation ; objets à rendre (confisqués → coffre des gardes) ; automate de combat | ✅ | `El.HorseUsage` (Ondrej réserve le Cheval blanc, doit le ramener avant d'aller au lit), `El.ItemsToReturn` (Tomas confisque l'arme du joueur et la range dans le Coffre du poste de garde), `El.Combat` (automate : choix d'arme, approche, attaque, parade, recul, tir). Captures 13, 14, 21. |
| 34-35 | Actions : préconditions + effets, base XML, majoritairement mono-élément | 🟡 | `Resources/NpcActions.xml` : 48 entrées XML + 52 actions générées depuis les unstances = 100 actions instanciées par templates (KCD2 : 171 entrées). Même structure (types, urgence, priorité, durée). |
| 37-38 | Recherche d'état A*, coût 1, priorité ; ordre correct vs incorrect (objet tombé + aller au lit déshabillé) | ✅ | `StateSearch.cs`. Touche **P** (priorité ON/OFF) + menu M « Scénario slide 38 ». Tests « ordre correct » / « ordre incorrect sans priorité » + version en jeu. Capture 17, 19. |
| 39-52 | Utiliser les MBT : décorateurs d'éléments, nœud d'action qui déclenche la recherche, collecteur d'état requis (la fourchette remplace la cuillère) | ✅ | Arbre `Manger` identique aux slides 41-52 ; `RequiredStateCollector` (Push/Pop/Collect/override visible dans l'overlay). Plan 1 = prendre bol MG, prendre fourchette MD, s'asseoir ; plan 2 = se lever, reposer la fourchette, prendre la cuillère, se rasseoir. Captures 08-10. |
| 53 | Sélection d'un sous-ensemble d'actions (éléments liés) | ✅ | Table `Els.Related` + candidats (objets référencés, possédés, coffres liés). Touche **O**. Test « la sélection réduit le nombre d'actions testées ». Repli sur toutes les actions si échec. |
| 54 | Statistiques | ✅ | Panneau « Statistiques de la recherche d'état » (requêtes, actions sélectionnées max/moy, étapes max/moy, succès immédiats, replis, échecs). Capture 23. |
| 55-56 | Actions multi-éléments : se lever directement en combat | ✅ | `ChangeStanceToCombatAction` : « Se lever en dégainant » (Fast) moins cher que la séquence. Test slides 55-56. |
| 57 | Unstance dans une posture, actions combinées | ✅ | « S'asseoir + unstance in » généré automatiquement (1 action). Test slides 57-60. |
| 60 | Actions générées depuis les données d'unstance ; objet pris pendant l'unstance-in ⇒ précondition main vide | ✅ | `UnstanceTemplate` (parties In/Out/StanceIn/StanceOut). Test slide 60 (la carotte est d'abord reposée). |
| 62 | Urgence Default / Slow / Fast / Instant | ✅ | Chaque action a son urgence ; durée d'exécution adaptée ; combat = Fast ; les obligations (objet mis de côté, objets à rendre) ne sont ajoutées qu'aux requêtes Default/Slow. |
| 64 | Sauvegarde / chargement : sérialiser les éléments, état requis au chargement, recherche avec actions Instant uniquement | ✅ | **F5 / F9** (`SaveLoad.cs`, JSON dans `persistentDataPath`). Rapport du chargement dans le journal. Capture 22. |
| 66-71 | Exemples MBT : manger, plumer, client de taverne, s'asseoir KCD1 vs KCD2, arbre minimal | ✅ | `Trees.cs` : Manger, Plumer, Cordonnier, Client taverne + Aubergiste (commande par message, bière transférée de main en main), Assis (KCD1) / Assis (KCD2) minimal. |
| 72 | Questions ouvertes : torche la nuit dehors, choix d'action de main (ramasser/poser, dégainer/rengainer), délais (pathfinding) | ✅ / 🟡 | Torche : règle d'augmentation de l'état requis (nuit + extérieur ⇒ torche en main gauche, replanification quand la condition change) – test + capture 18. Choix d'action de main : dégainer une arme portée plutôt que la ramasser – test. 🟡 Délais : la marche vers la cible est intégrée à l'exécution de l'action (coût A* constant = 1, la distance n'entre pas dans le coût), comme dans KCD2 où c'est resté une question ouverte. |
| 73 | Conclusions : pas d'état PNJ uniquement dans les MBT, GOAP + MBT ensemble, nouveaux types d'éléments sans impact | ✅ | Architecture entière ; ajouter un élément = une valeur dans `El` + un template d'action. |

## Joueur (hors présentation)

| Fonction | Statut |
|---|---|
| Déplacement, course, saut, accroupi, regard souris | ✅ (testé) |
| Parler (dialogue à choix + texte libre par mots-clés) | ✅ (testé) |
| Ramasser, porter, lancer, lâcher, donner un objet | ✅ (testé) |
| Attaque mêlée (poing / épée / gourdin) et à distance (arc) | ✅ |
| PV, mort, réapparition | ✅ |
| Inventaire / barre rapide 6 emplacements | ✅ |
| Invites d'interaction | ✅ |
| Réactions des PNJ : fuite, riposte, appel à l'aide, mémoire de l'agression, relation | ✅ (testé) |

## v0.2 – vie du village (hors présentation, demandée en plus)

| Fonction | Statut | Test automatique (`smoke`, section v2) |
|---|---|---|
| Personnages humanoïdes Quaternius animés (UAL), objets tenus en IK, bascule cubes (K) | ✅ | avatars ≥ 25, bascule K, captures v2_10…21 |
| Animaux (vaches, cochon, moutons, âne, chien, chevaux, poules) | ✅ | ≥ 10 animaux, 2 chevaux montables |
| Village Medieval MegaKit : murs, toits, intérieurs, église, cimetière, champs, enclos, nature | ✅ | captures v2_01, v2_02 |
| Personnalité OCEAN → MBTI, traits dérivés, effet sur coûts / ton / réactions | ✅ | MBTI dérivé, 16 types présents |
| Familles, arbre généalogique, foyers, repas en famille | ✅ | familles ≥ 6, arbre Dvořák, repas |
| Relations, conversations PNJ ↔ PNJ, rumeurs, réputation | ✅ | rumeur créée + propagée, dialogue alterné |
| Besoins (soif, fatigue, saleté, solitude, ennui), émotions, humeur | ✅ | soif → Boire |
| Santé : maladie, contagion, guérisseuse payante | ✅ | malade soigné, 4 sous payés |
| Emplois du temps par métier, messe du dimanche, soirée taverne, coucher des enfants | ✅ | 10h, messe, 20h |
| Économie : bourse, achat, salaires, étal | ✅ | achat du pain |
| Vol, témoins, amende, arrestation par le garde | ✅ | vol du fromage → garde → amende payée |
| Réactions à l'apparence / aux actes du joueur (arme, tenue, accroupi, blessé, torche) | ✅ | arme dégainée devant un enfant |
| Mort : deuil, héritage, tombe ; résurrection depuis le menu | ✅ | Šimon → Kateřina |
| Météo, saisons, température, abris | ✅ | pluie → s'abriter, captures pluie / neige |
| Vieillissement, grossesse et naissance | ✅ | (non testé automatiquement : prend plusieurs jours de jeu) |
| 42 unstances / 5 postures (agenouillé, adossé…) | ✅ | 16 postures/actions forcées et vérifiées |
| Fiche PNJ en français (I) | ✅ | capture v2_28 |
