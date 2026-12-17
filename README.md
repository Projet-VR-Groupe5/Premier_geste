# Premiers Gestes – Formation VR aux premiers secours

Application de réalité virtuelle pour **Meta Quest 3** qui permet de pratiquer les premiers gestes face à un arrêt cardiaque : sécuriser, alerter le 911, faire la RCR et utiliser un défibrillateur (DEA).

Projet de cours **INFO4900 – Réalité virtuelle et technologies immersives**.

<table>
  <tr>
    <td width="50%"><img src="docs/images/montre.gif" alt="On touche Commencer sur la montre au poignet, puis l'accident se produit devant le joueur" width="100%"><br><b>La montre</b> : on touche « Commencer », l'accident se produit.</td>
    <td width="50%"><img src="docs/images/rcr.gif" alt="Massage cardiaque avec les mains, la jauge affiche le compte et le rythme" width="100%"><br><b>La RCR</b> : 30 compressions, la jauge guide le rythme.</td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/images/dea.gif" alt="Pose des deux électrodes du DEA sur la poitrine, puis analyse" width="100%"><br><b>Le DEA</b> : poser les électrodes, puis l'analyse et le choc.</td>
    <td width="50%"><img src="docs/images/civiere.gif" alt="Le joueur et l'ambulancier soulèvent la victime sur la civière" width="100%"><br><b>L'évacuation</b> : soulever la victime à deux sur la civière.</td>
  </tr>
</table>

## Vidéo de démonstration

[![Vidéo de démonstration de Premiers Gestes, tournée sur le Meta Quest 3](https://img.youtube.com/vi/aEQkgAed4S4/hqdefault.jpg)](https://youtu.be/aEQkgAed4S4)

Le scénario complet, tourné sur le Meta Quest 3 : [regarder sur YouTube](https://youtu.be/aEQkgAed4S4).

## Équipe et rôles

| Membre | Rôle | Compte GitHub |
|---|---|---|
| Emile Otton | Gestionnaire de projet et intégration | XxEmile |
| Yohann | Responsable des interactions VR | Copernic67 |
| Abdelmoghite Zerane | Responsable locomotion, ergonomie et interface | zabdelmoghite-dotcom |
| Ilyas | Responsable environnement et systèmes | moutadiilyas |
| Aina | Responsable tests, build et performance | Bounii |

## Objectif et scénario d'utilisation

**Objectif :** permettre à une personne sans formation de pratiquer, dans un environnement réaliste et sans risque, les gestes qui sauvent lors d'un arrêt cardiaque.

**Scénario :** l'utilisateur se trouve dans un parc quand, devant l'entrée, une voiture renverse un piéton qui traversait. Il doit :

1. **Accueil** – apprendre dans une zone d'entraînement à se téléporter, saisir un objet et appuyer sur un bouton.
2. **Sécuriser** – vérifier que la zone est sans danger : la voiture arrêtée et la circulation des deux côtés.
3. **Vérifier** – sans déplacer la victime, taper sur son épaule pour voir si elle réagit.
4. **Alerter** – appeler le 911 depuis sa montre (bouton vert APPELER LE 911) et faire apporter le DEA : envoyer un passant le chercher, ou aller le prendre soi-même dans sa borne.
5. **RCR** – faire les compressions thoraciques au bon rythme.
6. **DEA** – poser les électrodes au bon endroit et délivrer le choc.
7. **Fin** – l'ambulance arrive ; on soulève la victime avec l'ambulancier, on pousse la civière jusqu'à l'ambulance et on monte à l'arrière (« Bon travail, tu lui as sauvé la vie ») ; puis le bilan : temps de réaction, qualité des compressions, erreurs.

## Fonctionnalités

| # | Exigence du cours | Dans notre projet | Responsable | État |
|---|---|---|---|---|
| 1 | Environnement immersif | Parc et rue à l'échelle réelle, accident de la route, victime, passants, ambulance | Ilyas | ✅ |
| 2 | Locomotion | Téléportation (joystick droit, ou pincer de la main droite en visant le sol), marche au joystick gauche à 1,4 m/s, rotation par crans de 45° | Abdelmoghite | ✅ |
| 3 | Interactions VR | 8 interactions : taper sur l'épaule, appeler le 911 sur la montre, désigner un passant, aller chercher le DEA et le porter, masser, poser les électrodes, donner le choc, soulever et pousser la civière | Yohann | ✅ |
| 4 | Retour utilisateur | Son et vibration à chaque étape réussie, jauge et métronome pendant la RCR, écran et voix du DEA, réactions de la victime | Yohann | ✅ |
| 5 | Interface immersive | Montre connectée au poignet, panneau de consignes, bilan dans l'ambulance | Abdelmoghite | ✅ |
| 6 | Gestion des états | ScenarioManager (7 étapes), recommencer l'étape, retour à l'accueil, modes Guidé et Examen | Emile | ✅ |
| 7 | Fonctionnalité avancée | Suivi des mains (XR Hands) et analyse des compressions (profondeur et rythme) | Aina | ✅ |
| 8 | Stabilité sur Quest 3 | 6 séances de test au casque ; la dernière version n'y a pas encore été testée | Aina | 🔨 |
| 9 | Performance et confort | Confort traité (voir plus bas) ; images par seconde pas encore mesurées (objectif 72 Hz) | Aina | 🔨 |

⏳ À faire · 🔨 En cours · ✅ Terminé

## Technologies

- **Unity 6000.6.2f1** (même version que le labo), modèle Universal 3D (URP)
- **OpenXR** avec le groupe de fonctionnalités Meta Quest
- **XR Interaction Toolkit** (avec Starter Assets) et **XR Hands**
- **Git, Git LFS et GitHub**
- **Casque :** Meta Quest 3 (Android)

**Versions des packages :** XR Interaction Toolkit 3.6.1, XR Hands 1.9.0, OpenXR 1.18.0, XR Plug-in Management 4.7.0, Input System 1.20.0, URP 17.6.0 (liste complète : `Packages/manifest.json`).

## Ouvrir le projet

**Prérequis :**

- Unity Hub avec **Unity 6000.6.2f1** et le module **Android Build Support** (OpenJDK, Android SDK & NDK)
- **Git et Git LFS**, ou **GitHub Desktop**

**Étapes :**

```text
git lfs install
git clone https://github.com/Projet-VR-Groupe5/Premier_geste.git
```

1. Dans Unity Hub : **Add** → **Add project from disk** → choisir le dossier cloné.
2. Ouvrir la scène principale : `Assets/_Project/Scenes/Main.unity`.

Pour la méthode de travail de l'équipe, voir le [guide rapide](docs/guide-rapide.md).

## Build sur le Meta Quest 3

1. Ouvrir `Assets/_Project/Scenes/Main.unity`, plateforme **Android** (File → Build Profiles → Switch Platform).
2. **Premiers Gestes → Installer le guidage dans Main**, puis Ctrl+S.
3. **Premiers Gestes → Build → Construire l'APK Quest** (ou *Build And Run* avec le casque branché).
4. Installer l'APK (`Builds/PremiersGestes_v1.0.0.apk`) avec Meta Quest Developer Hub ou `adb install -r`.

Procédure complète, réglages et problèmes fréquents : [docs/build.md](docs/build.md). L'APK final sera publié dans les Releases au jalon 5.

## Architecture

**Principe :** un chef d'orchestre, le `ScenarioManager`, connaît l'étape en cours. Les scripts de gestes lui disent « fini » ; les autres systèmes écoutent quand l'étape change. Aucun geste ne connaît la voix, la montre ou le bilan : on peut ajouter ou changer un système sans toucher aux autres.

```mermaid
flowchart LR
    subgraph Gestes["Gestes du joueur"]
        V["VerifierZone<br/>(Sécuriser)"]
        E["ValiderEtapeInteraction<br/>(épaule)"]
        T["TelephoneAppel<br/>(911)"]
        C["CompteurCompressions<br/>(RCR)"]
        D["DeaController<br/>(électrodes, choc)"]
    end
    SM["ScenarioManager<br/>étape en cours"]
    subgraph Systemes["Systèmes qui écoutent StepChanged"]
        GV["GuideVocal"]
        M["MontreConnectee"]
        P["PanneauConsignes"]
        CS["ChanceSurvie"]
        R["RetourEtape"]
        B["BilanController"]
        F["FinScenario, Evacuation"]
    end
    V & E & T & C & D -- "TryCompleteStep(étape)" --> SM
    SM -- "StepChanged(étape)" --> GV & M & P & CS & R & B & F
```

- **`ScenarioManager`** (`Scripts/Scenario`) : un seul dans la scène (singleton, `[DefaultExecutionOrder(-100)]` pour exister avant les autres). `TryCompleteStep(étape)` ne fait rien si ce n'est pas l'étape en cours : un geste fait trop tôt ou deux fois ne saute pas d'étape. `RestartStep()` et `BackToHome()` ramènent à un état stable.
- **Les mains** : `MainsJoueur` (ordre -50) est le seul script qui lit XR Hands ; `InteractionsMains` (10) et `TeleportationMains` (20) lisent son état. Le test automatique remplace les vraies mains par des mains simulées.
- **Dossiers des scripts** : `Scenario/` (déroulé, placement du joueur), `Interactions/` (gestes, mains, DEA, RCR), `Interface/` (montre, voix, consignes, bilan, retours), `Characters/` (accident, passant, ambulancier, évacuation), `Editor/` (installateur, test automatique, build Quest).
- **Intégration** : chacun travaille dans sa scène `Sandbox_<Prénom>`. La scène `Main` est montée par le menu **Premiers Gestes → Installer le guidage dans Main** (`InstallerGuidageMain`), qu'on peut relancer sans risque : il cherche avant de créer et met à jour ce qui existe.

**Organisation des dossiers :**

```text
Assets/
├── _Project/              ← tout ce que l'équipe crée
│   ├── Scripts/           ← un dossier par système
│   ├── Scenes/            ← Main et les scènes Sandbox de chaque membre
│   ├── Prefabs/
│   ├── Audio/
│   ├── Materials/
│   └── ScriptableObjects/ ← les données des étapes du scénario
└── ThirdParty/            ← ressources externes (voir CREDITS.md)
```

## Les systèmes

_Chaque responsable complète sa partie au jalon 5 : ce que fait le système, les scripts principaux, comment le tester._

### Scénario et intégration – Emile

- **Scénario.** `ScenarioManager` enchaîne les 7 étapes (Accueil, Sécuriser, Vérifier, Alerter, RCR, DEA, Fin) et prévient les autres systèmes à chaque changement. `StartScenario()` empêche de sauter une étape, même si on appuie deux fois sur « Commencer ».
- **Guidage.** Panneau de consignes, menu au poignet (il apparaît quand on regarde son poignet gauche, affiche la consigne en cours et la chance de survie), guide vocal (`GuideVocal`), repères colorés de l'étape en cours, aide automatique après 20 s sans progrès (`GuideVisuel`).
- **Deux modes.** *Guidé* (repères, aides, voix, métronome) ou *Examen* (aucune aide, seul le bilan compte), au choix dans le menu au poignet.
- **Retours.** Son et vibration à chaque étape réussie (`RetourEtape`), jauge colorée et métronome à 110/min pendant la RCR (`JaugeRCR`), écran du DEA, sirène d'ambulance à la fin (`FinScenario`).
- **Enjeu.** Jauge « chance de survie » (`ChanceSurvie`) : elle baisse sans massage cardiaque de qualité et remonte avec le choc du DEA.
- **Bilan.** Temps total, délai avant la 1re compression, étoiles par étape, qualité des compressions, chance de survie, « Le savais-tu ? » (`BilanController`).
- **Personnages vivants.** Un passant qu'on vise et qu'on désigne part chercher le DEA et le pose à côté de la victime (`PassantDEA`) ; à la fin, l'ambulance arrive en roulant (sirène, gyrophares) et se gare ses portes arrière à 5 m de la victime, puis l'ambulancier en descend (`Ambulancier`) ; bulles de dialogue et sous-titres du 911 (`SousTitres`) ; marche sans fichier d'animation (`ProceduralWalker`). Fonctions reprises et adaptées de la copie du projet du 23 novembre.
- **Montre connectée au poignet gauche** (`MontreConnectee`). Elle est portée par la manette gauche ou par la vraie main gauche. Le petit cadran montre toujours l'étape et la chance de survie. Quand on lève le poignet pour la regarder, un grand écran s'ouvre au-dessus, avec 3 pages qu'on fait défiler : **À FAIRE** (ce qu'il reste à faire dans l'étape, coché au fur et à mesure, et comment le faire), **ÉTAPES** (la progression des 5 étapes) et **MENU** (Commencer, Mode Examen, Répéter la consigne, Recommencer l'étape, Près de la victime, Gifles, Mode assis, Accueil). Pour défiler : glisser le doigt sur l'écran, toucher les flèches ◄ ►, ou pousser le joystick droit (la rotation est coupée pendant ce temps). Une fois ouvert, l'écran reste immobile (on peut viser ses boutons même si le poignet bouge) et ne se ferme pas tant qu'un doigt est tout près. On appuie comme sur un écran tactile : le doigt arrive par devant et touche l'écran ; le bouton visé grossit avant l'appui, et un doigt qui glisse derrière l'écran n'appuie sur rien. Il ne s'ouvre pas pendant le massage, quand les mains sont sur la poitrine. Le bouton Menu de la manette gauche épingle l'écran devant soi. Elle remplace l'ancien menu au poignet. La montre est stabilisée : un filtre adaptatif la garde très calme quand le bras ne bouge pas et la laisse suivre sans retard quand il bouge, les tout petits tremblements sont ignorés, et un saut du suivi des mains pendant une image ou deux ne la fait plus clignoter. Le grand écran suit le joueur quand il marche ou se téléporte, mais pas les petits mouvements de tête ; rouvert juste après, il reprend sa place au lieu de sauter.
- **Vraies mains** (`MainsJoueur`, `InteractionsMains`). Une fois les manettes posées, tout le scénario se joue avec les mains : toucher l'épaule, toucher APPELER LE 911 sur la montre, montrer le passant du doigt et pincer pour l'envoyer chercher le DEA (ou pincer la poignée verte du DEA dans sa borne et le porter jusqu'au cercle vert), masser, pincer une électrode et la lâcher sur un rond vert, toucher le bouton rouge, pincer les poignées vertes de la fin. Pour se déplacer sans manette : pincer de la main droite en visant le sol (un arc bleu montre où on arrive), puis relâcher (`TeleportationMains`) ; un pincement qui attrape un objet ne téléporte pas. La main gauche porte la montre et ne téléporte pas, sauf quand la droite porte le DEA. Le bouton **Près de la victime** de la montre reste là comme raccourci, et le bouton **Mode assis** remonte la vue à hauteur d'adulte debout pour jouer sur une chaise (`KneelHeightAdjuster`).
- **Rester au sol** (`GarderAuSol`). Sans gravité, le joueur montait sur les obstacles bas (victime, DEA, trottoir) en marchant au joystick gauche et ne redescendait plus : il se retrouvait en l'air. Pendant la marche, ses pieds restent maintenant au niveau du sol, et il ne monte que des marches de 10 cm au plus.
- **La victime réagit au massage** (`VictimeRCR`). À chaque compression, sa poitrine s'enfonce sous les mains, sa tête rebondit et ses bras bougent un peu (aussi sous les mains de l'ambulancier à la fin).
- **DEA plus clair.** Les électrodes sont orange et, en mode Guidé, elles grossissent doucement sur le DEA pour montrer quoi prendre ; l'écran du DEA dit quoi faire à chaque moment. Le disque bleu de téléportation disparaît quand on est dessus.
- **Déplacements.** Joystick gauche : marcher (avancer, reculer, pas de côté) à vitesse de marche. Joystick droit : téléportation et rotation par crans. Le saut du bouton A est coupé et la gravité aussi (on reste au niveau du sol). Réglé par **Installer le guidage dans Main**.
- **Mains réalistes pour la RCR.** Il faut poser les deux mains l'une sur l'autre au centre de la poitrine. Avec les manettes, deux mains croisées (doigts entrelacés) apparaissent à leur place sur la poitrine et s'enfoncent à chaque compression (`MainsRCR`). Si on pose les manettes, le Quest suit les vraies mains du joueur, affichées avec le même modèle, et le compteur de compressions les utilise (suivi des mains XR Hands). Modèles de mains : exemple du package XR Hands (voir CREDITS). Avec les manettes, des avant-bras relient les mains croisées aux épaules du joueur.
- **Téléphone dans la montre.** Le téléphone est maintenant dans la montre : à l'étape Alerter, la montre affiche 911 et la page À FAIRE un gros bouton vert **APPELER LE 911**, qu'on touche avec l'index de l'autre main (ou la manette). Pendant l'appel, la montre affiche « Appel en cours · 9-1-1 », sa durée et ce que dit le répartiteur (`MontreConnectee`, `TelephoneAppel`). Le téléphone de poche ci-dessous reste caché.
- **Téléphone dans la poche (remplacé par la montre).** Comme dans la vraie vie, le joueur a son téléphone sur lui : il est dans sa poche de poitrine (à droite, tourné vers ses yeux) et le suit partout. On le sort avec le bouton de prise (grip) pour appeler le 911 ; dans la main, on le tient comme un vrai téléphone, écran vers soi (il affiche l'heure, puis l'appel au 9-1-1 en cours et sa durée) ; lâché, il retourne dans la poche (`TelephonePoche`). Les sous-titres du 911 s'affichent devant les yeux. Il n'est visible qu'à l'étape Alerter : le reste du temps il est rangé, pour ne pas gêner la vue quand on se penche sur la victime.
- **Accident de la route.** Devant le portail du parc, l'installateur construit une rue (trottoirs, chaussée, ligne jaune, passage piéton, immeubles en face). Au bouton Commencer, après un court fondu au noir, le joueur se retrouve dans le parc, près du portail et face à la rue, à environ 9 m du passage piéton (`PlacerJoueur`) ; il revient à son point de départ au retour à l'accueil. Sous ses yeux, un piéton traverse, une voiture le renverse (crissement de pneus, choc), il tombe sur la chaussée, la voiture s'arrête avec ses feux de détresse, la conductrice sort, choquée, et des passants s'approchent (`AccidentVoiture`). Les dangers à regarder sont la voiture et la circulation des deux côtés. La voiture et l'ambulance (qui arrive en roulant à la fin) viennent du Car Kit de Kenney (CC0) ; la chute sera remplacée par une animation Mixamo.
- **Panneaux dégagés.** Aucun panneau en travers du regard : le panneau d'entraînement est sur le côté de l'allée et disparaît au bouton Commencer ; les consignes sont cachées à l'accueil, se placent sur la droite du joueur pendant Sécuriser (la rue reste dégagée), puis sur le trottoir à côté de la scène, à 1,6 m du mur du parc pour ne pas y être collées (`DeplacerSelonEtape`) ; le compteur de RCR est de l'autre côté de la victime ; le bilan apparaît à la toute fin, dans l'ambulance, un peu sur le côté.
- **Option « Gifles » (pour s'amuser).** Désactivée au départ, elle s'active avec le bouton GIFLES : OUI / NON du menu de la montre (caché en mode Examen). Elle revient à NON à chaque lancement du jeu (elle n'est plus gardée d'une partie à l'autre). De l'étape Vérifier à l'étape DEA, une main (manette ou vraie main) qui passe vite sur le visage de la victime est une gifle : bruit de claque, la tête part sur le côté puis revient, la manette vibre, et un témoin réagit en rappelant le bon geste (dans la vraie vie, on ne gifle jamais une victime : on lui tape sur les épaules). Une main qui se sert de la montre (écran ouvert, doigt sur la montre) ne compte jamais comme une gifle. Elle ne valide aucune étape ; le bilan compte les gifles (`GifleVisage`).
- **Borne du DEA.** Le défibrillateur n'est pas par terre à côté de la victime : il est rangé dans une borne publique (panneau vert « DEA ») près de l'entrée du parc. Le passant désigné y court, le prend et revient le poser à côté de la victime, puis il s'écarte de 1,2 m (il ne reste jamais collé à la tête du joueur). S'il n'a pas été envoyé, à l'étape DEA il laisse d'abord le choix (« Le DEA est dans la borne verte… Allez-y, ou je cours le chercher ! ») et n'y va de lui-même qu'après quelques secondes, plus tard si le joueur s'approche de la borne. Le joueur peut aussi y aller lui-même (`PorterDEA`) : en mode Guidé, une flèche verte « DEA » flotte au-dessus de la borne (consignes et montre disent « borne verte, sous la flèche verte ») ; une poignée verte brille sur le DEA, on le prend (pincer, ou bouton de prise de près), on le porte en marchant ou en se téléportant, et on le lâche dans le cercle vert à côté de la victime ; lâché ailleurs, il tombe au sol et on peut le reprendre. Les électrodes ne se prennent que quand le DEA est à côté de la victime, et elles se posent à plat sur la poitrine. Si le joueur a pris le DEA, le passant n'y va pas (ou fait demi-tour). Les personnages contournent la victime au lieu de lui marcher dessus, et passent par le milieu du portail entre le parc et la rue (passants de l'accident, passant du DEA à l'aller et au retour) ; l'ambulancier descend de l'ambulance garée.
- **Animations de Yohann.** Les animations Mixamo apportées par Yohann (branche `interaction`) sont dans le projet. À la fin, l'ambulancier prend le relais : il s'agenouille de l'autre côté de la victime et fait le massage cardiaque (« Administering CPR »), ses mains placées sur la poitrine grâce à une mesure de l'animation faite par l'installateur. La chute de la victime au début est prévue avec une animation de chute à récupérer sur Mixamo.
- **Intégration.** Le menu **Premiers Gestes → Installer le guidage dans Main** installe et met à jour toute la scène en un clic : gestes de Yohann, victime couchée et témoins animés d'Ilyas, parc aligné sur le sol du joueur, points de téléportation, remise à zéro des objets, rangement de la scène. Il peut être relancé sans risque, par exemple quand les voix sont ajoutées.
- **Évacuation (nouvelle fin)** (`Evacuation`, `Poignee`, `PoseIK`). Après le choc du DEA, l'ambulancier masse un moment en parlant au joueur (ambiance de ville et moteur de l'ambulance en fond : plus de silence), puis le cœur repart : il va chercher la civière (sortie de l'ambulance) et la pousse devant lui, les deux mains sur la barre, jusqu'à côté de la victime. Il va ensuite à sa tête, se penche et glisse ses mains sous ses épaules. Le joueur prend les jambes (poignée verte, à la manette ou en pinçant, de près ou en la montrant du doigt) : « à trois, on soulève ». Le compte tolère une perte du suivi de la main de 0,45 s. Le levage se fait en plusieurs temps : la victime croise les bras et serre les jambes, elle est soulevée bien à plat, portée en arc au-dessus de la civière (elle tourne un peu, ses jambes suivent la hauteur de la main du joueur, l'ambulancier et le joueur font le pas de côté), puis posée alignée, tête sur l'oreiller et pieds sur la civière. La poignée reste dans la main du joueur. Les sangles se posent par-dessus le corps (poitrine et cuisses). Le joueur pousse ensuite la civière par sa poignée verte : tant qu'il la tient, elle roule vers l'ambulance et il avance avec elle, pendant que l'ambulancier la guide d'une main. Elle monte dans l'ambulance (pieds repliés) ; l'arrière ouvert montre un vrai intérieur (plancher, armoires, plafonnier) et le fondu au noir commence pendant qu'elle glisse dedans. Le joueur se retrouve assis à l'arrière, à côté de l'ambulancier et de la victime (moniteur qui bipe, moteur, sirène étouffée) : « Bon travail, tu lui as sauvé la vie. » Le bilan apparaît alors presque droit devant lui, à 1,3 m. La civière et l'intérieur de l'ambulance sont construits par l'installateur avec des formes simples. L'étape reste « Fin » du début à la fin.
- **Retours de la vidéo du 7 décembre.** Sous-titres du 911 sur un fond sombre, dessinés par-dessus le décor, dans la direction du regard et un peu plus bas (`FondTexte`, shader `PremiersGestes/FondSurTout`). Compteur et jauge de RCR plus bas et plus près (0,4 m au-dessus de la poitrine, de l'autre côté de la victime) : on les voit en regardant ses mains. La montre ne flotte plus seule quand la main gauche est perdue un instant (le boîtier se cache), et son écran ne s'ouvre pas pendant le massage, même avec une seule main suivie. Le test automatique écrit `Logs/Controle/rectangle_noir.txt` : tout ce qui se voit en levant la tête près de la victime à l'étape DEA, avec les objets suspects (matériau presque noir, shader non pris en charge, toile à fond sombre) et 5 photos.
- **Tester sans casque.** **Premiers Gestes → Tester le scénario automatiquement** joue tout le scénario en mode Play et vérifie environ 202 points (dont les vraies mains, la montre-téléphone, le DEA porté soi-même, l'évacuation, la téléportation en pinçant de la main droite et le mode assis) (rapport dans `Logs/Controle/test_scenario.txt`) ; **Contrôler la scène** écrit un rapport et prend des photos des endroits clés. **Essayer directement → Massage cardiaque (RCR)** ou **→ Défibrillateur (DEA)** lance le jeu à cette étape, le joueur déjà à côté de la victime (avec le casque : on fait les gestes soi-même ; sans casque : une vue regarde la poitrine et, pour la RCR, les mains appuient toutes seules en comptant les compressions). À la main : en Play, clic droit sur chaque script → « Test : … » ; touche F8 = une compression, F9 = sortir le téléphone et appeler le 911, F10 = poser les 2 électrodes du DEA puis donner le choc, F5/F6 = s'agenouiller/se relever.

### Interactions VR – Yohann
_À compléter._

### Locomotion, ergonomie et interface – Abdelmoghite

- **Locomotion et confort.** Le XR Origin utilise XR Interaction Toolkit 3.6.1 et OpenXR 1.18.0. Le réglage retenu est la téléportation seule, avec des crans de 45°. Ces réglages ont été validés dans la Sandbox (crans de 45°, déplacement continu désactivé). Émile les applique dans Main avec le menu « Premiers Gestes → Installer le guidage dans Main ».
- **Interfaces.** Le menu au poignet et le panneau de consignes accompagnent les étapes du scénario. Le menu propose une disposition mise à jour et une confirmation masquée par défaut. Le prefab `PanneauBilan` utilise un Canvas World Space et du texte TextMeshPro. Ses valeurs illustrent le rendu et ses boutons attendent leur raccordement.
- **Ergonomie de la RCR.** Le prototype ajuste la hauteur de Camera Offset pendant la RCR. La portée des mains et la transition de hauteur restent à contrôler sur casque.
- **Entraînement.** `ZoneEntrainement` regroupe une surface téléportable, un cube saisissable et un panneau avec un bouton Commencer. Le prototype a été testé sur le simulateur XR sur PC. L’intégration dans Main a été faite par Émile via la PR nº 38.
- **Validation de cette livraison.** Le menu au poignet et le panneau de bilan ont été vérifiés visuellement dans Unity. Les tests de locomotion réalisés avec le simulateur XR sur PC ont confirmé le bon fonctionnement de la téléportation, de la rotation par crans de 45° et de la désactivation du déplacement continu. Les tests fonctionnels des nouvelles interfaces et les essais sur Meta Quest 3 restent à réaliser.

[Parcours utilisateur et règles de confort](docs/parcours-et-confort.md) · [Préparation des voix](docs/preparation-voix.md) · [Rapport des tests](docs/rapport-tests.md)

### Environnement et systèmes – Ilyas
_À compléter._

### Tests, build, performance et analyse des compressions – Aina

- **Analyse des compressions** (`CompteurCompressions`, `Scripts/Interactions`). Le compteur ne démarre que quand les deux mains sont posées l'une sur l'autre au centre de la poitrine : les deux manettes, ou les vraies mains suivies par le casque. Pour chaque compression, il mesure la **profondeur** (la descente des mains, bonne à partir de 5 cm) et le **rythme** (bon entre 100 et 120 par minute ; une pause de plus de 2 s ne compte pas dans la moyenne). La jauge affiche le compte, le rythme et un conseil : « Appuie plus fort ! », « Plus vite ! », « Moins vite ! » ou « Bien ! ». Après 30 compressions, l'étape se termine et le résultat (bonnes compressions, rythme moyen) part au bilan.
- **Build Quest** (`QuestBuild`, `Scripts/Editor/Build`). **Premiers Gestes → Build → Préparer le projet pour le Quest** règle le nom, la version et la scène du build (Main seule), et limite les textures des personnages Mixamo à 1024 pixels en compression ASTC (elles étaient en 4096). **Construire l'APK Quest** fait le build Android en un clic.
- **Tests au casque.** Chaque séance suit la même feuille de route, du bouton Commencer jusqu'au bilan dans l'ambulance : Commencer → Sécuriser → Vérifier → Alerter → RCR → DEA → relais de l'ambulancier → civière → bilan → rejouer (tout doit revenir à sa place). Chaque test est filmé, puis la vidéo est découpée en extraits et analysée image par image avec MATLAB. Chaque problème trouvé devient une issue (`[v1]`, `[v2]`), avec sa cause avant la correction.
- **Test automatique** (`TestScenarioAuto`, `Scripts/Editor`). **Premiers Gestes → Tester le scénario automatiquement** joue tout le scénario en mode Play à la place du joueur et fait 201 vérifications ; rapport dans `Logs/Controle/test_scenario.txt`. On le lance avant chaque build pour ne jamais emporter une version cassée au casque.

**Comment tester :**

- Tout le scénario sans casque : **Premiers Gestes → Tester le scénario automatiquement**, puis lire `Logs/Controle/test_scenario.txt`.
- La RCR seule : **Premiers Gestes → Essayer directement → Massage cardiaque (RCR)** ; en Play, la touche **F8** fait une compression parfaite.
- Au casque : installer l'APK de la dernière Release et suivre la feuille de route ci-dessus.

## Choix techniques

| Décision | Pourquoi |
|---|---|
| Unity 6000.6.2f1 | Même version que le labo, pour éviter les conflits |
| URP (Universal Render Pipeline) | Adapté aux performances d'un casque autonome |
| OpenXR | Recommandé par Meta pour les nouveaux projets Quest |
| Téléportation et rotation par crans | Limiter l'inconfort (cybermalaise) |
| Marche au joystick gauche à 1,4 m/s, sans saut ni gravité | Demandée après le test sur casque pour se déplacer librement ; vitesse de marche pour le confort ; pas de gravité car le parc n'a pas de sol solide partout |
| Une scène Sandbox par membre | Les scènes Unity se fusionnent mal : on évite les conflits |
| Git LFS | Garder le dépôt léger malgré les modèles 3D et les sons |
| Scène Main montée par un installateur en code | Les scènes se fusionnent mal dans Git ; le code se relit dans une pull request et la scène peut être reconstruite |
| Scénario par événements (`TryCompleteStep` / `StepChanged`) | Les gestes et les systèmes (voix, montre, bilan…) ne dépendent pas les uns des autres |
| Suivi des mains (XR Hands) | Au 3e test au casque, le DEA était difficile à utiliser avec les manettes ; avec les mains, les gestes de secours deviennent naturels |
| Pincement à deux seuils (2 cm pour commencer, 4,5 cm pour finir) | Avec un seul seuil, les tremblements du suivi feraient pincer et lâcher en boucle |
| Interface sur une montre au poignet | Interface dans le monde, qui ne cache jamais la victime ; le grand écran ne s'ouvre que quand on regarde sa montre |
| Textures des personnages à 1024, compression ASTC | Mémoire et performance du Quest 3 |
| Test automatique du scénario | Vérifier tout le scénario sans casque avant chaque build |

## Performance et confort

**Objectif :** 72 images par seconde, la fréquence du Quest 3. Chaque image doit donc être prête en moins de **13,9 ms** ; au-delà, l'image saccade et peut donner mal au cœur.

**Ce qui a allégé le projet :**

- Textures des personnages Mixamo ramenées de 4096 à 1024 pixels et compressées en ASTC pour le casque : 16 fois moins de pixels par texture, sans différence visible à plus d'un mètre (`QuestBuild`).
- Une seule scène dans le build (Main).
- Les objets de l'intérieur de l'ambulance restent cachés jusqu'au fondu de la fin.

**Résultat :** au casque, pendant les séances de test, l'application tourne à **72 Hz** de façon stable, du bouton Commencer jusqu'au bilan, sans saccade ressentie.

**Mesures dans Unity** (plusieurs parties enregistrées, une ligne par seconde, environ 1 800 secondes de jeu, de l'accueil jusqu'à la RCR) :

- **Temps d'une image : 2,5 à 3,5 ms en moyenne**, soit 4 à 5 fois moins que le budget de 13,9 ms. Même le pire pic relevé (14 ms, une seule fois, pendant le chargement de l'accueil) reste au niveau du budget.
- **Le GPU n'est jamais le goulot** : moins de 1 ms par image en moyenne, 2,4 ms au pire.
- **La scène s'est allégée** : entre les premières et les dernières parties, le nombre de triangles affichés a été divisé par plus de 2 (de 1,4 million à moins de 700 000), les changements de matériau (SetPass) par 3 (de 85 à 31 au plus) et la mémoire utilisée par plus de 2 (de 3,9 à 1,7 Go).

**Confort :**

- Téléportation et rotation par crans de 45° (pas de rotation continue), marche au joystick gauche à vitesse de marche (1,4 m/s), sans saut ni gravité.
- Fondu au noir quand le jeu déplace le joueur (début du scénario, montée dans l'ambulance).
- Interfaces dans le monde et jamais devant la victime : montre au poignet, panneau de consignes sur le côté, sous-titres du 911 un peu sous le regard.
- Mode assis : la vue remonte à hauteur d'adulte debout pour jouer sur une chaise.
- Le disque bleu de téléportation disparaît quand on est dessus, pour ne pas cacher la victime.

**Notes et expériences :**

- **Mon rôle, en résumé :** tester le projet au casque, trouver et décrire les bugs, proposer leurs corrections, faire les différents builds, filmer les tests, puis monter la vidéo de démonstration et créer les GIF.
- La plupart des corrections de bugs que j'ai proposées ou auxquelles j'ai participé ont été faites en direct avec Emile, sur les ordinateurs communs pendant les réunions en présentiel. C'est pour ça qu'il y a peu de commits à mon nom dans `main` : ces corrections y sont arrivées par les pull requests d'Emile.
- Les corrections que j'ai proposées et faites de mon côté sont visibles dans les branches de correction de bugs, et pas seulement (par exemple, le testeur de performance : je l'ai gardé dans une branche de correction et sur mon ordinateur, mais pas dans `main`, car il servait seulement aux tests et ne mérite pas, selon moi, d'être dans le projet final).
- Dans les Releases, je n'ai publié que 3 builds : ce sont, selon moi, les versions où l'on voit vraiment nos changements. Les autres builds, faits pour les nombreux tests, sont en pré-release plutôt qu'en release.

Un grand merci à **Emile** pour tout ce qu'il a fait avancer dans le projet, et pour son aide pendant les tests qu'on a faits tous les deux !

## Limitations connues

- Les corrections faites après la vidéo du 7 décembre (levage sur la civière, portail, flèche du DEA, sous-titres, montre…) n'ont pas encore été testées sur le casque. Le rectangle noir vu dans cette vidéo (112 – 116 s, au-dessus de la rue à l'étape DEA) n'est pas encore identifié avec certitude : voir `Logs/Controle/rectangle_noir.txt` après le test automatique.
- Les images par seconde n'ont pas encore été mesurées sur le Quest 3 (objectif : 72 Hz).
- La profondeur des compressions est mesurée par la descente des mains : c'est une approximation, la poitrine n'offre pas de vraie résistance.
- Au choc du DEA, il n'y a ni flash ni sursaut de la victime : seulement le son et la vibration de réussite, l'écran du DEA et la chance de survie qui remonte.
- La chute du piéton utilise une animation provisoire (une animation Mixamo est prévue).
- Des voix de l'instructeur sont à refaire pour la nouvelle fin (voir `docs/voix-a-generer.md`).
- La chance de survie et les textes de secourisme sont simplifiés pour l'apprentissage ; ils doivent être relus avec une source officielle.
- La vérification du regard à l'étape Sécuriser est à confirmer sur le casque (issue nº 64).

## Gestion de projet

- **Jalons :** [Milestones](https://github.com/Projet-VR-Groupe5/Premier_geste/milestones)
- **Tâches :** [Issues](https://github.com/Projet-VR-Groupe5/Premier_geste/issues)
- **Tableau de tâches :** _à venir_
- **Comptes rendus de réunion :** `docs/reunions/` _(à venir)_
- **Méthode de travail :** [guide rapide](docs/guide-rapide.md)

## Crédits et utilisation de l'IA

- Ressources externes et licences : [CREDITS.md](CREDITS.md)
- Utilisation de l'IA générative : [AI_USAGE.md](AI_USAGE.md)

