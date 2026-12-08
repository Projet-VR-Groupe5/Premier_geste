using System.Text;
using PremiersGestes.Characters;
using PremiersGestes.Interactions;
using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace PremiersGestes.EditorTools
{
    /// <summary>
    /// Suite de l'installateur (menu « Premiers Gestes → Installer le guidage dans Main ») : la nouvelle fin du scénario.
    /// - 21. L'ambulance arrive en roulant (sirène, gyrophares) et se gare ses portes arrière à environ 5 m de la victime.
    /// - 22. L'évacuation : la civière, la poignée verte des jambes, l'intérieur de l'ambulance (le joueur y monte à la fin).
    /// - 23. Sans manettes : la téléportation en pinçant (arc et disque d'arrivée).
    /// Tout est placé à partir des points déjà posés dans la scène (ArretVoiture, DepartVictime, point de compression) :
    /// on peut relancer le menu sans risque, rien n'est créé en double.
    /// </summary>
    public static partial class InstallerGuidageMain
    {
        // Les portes arrière de l'ambulance à 5 m de la poitrine de la victime : elle se range vers le milieu de la rue
        // (à 4 m de la victime sur le côté) et se gare juste après elle (au moins 2,5 m plus loin, le long de la rue)
        private const float DistancePortesAmbulance = 5f;
        private const float EcartCoteAmbulance = 4f;
        private const float EcartLongMinAmbulance = 2.5f;
        private const float DistanceArriveeAmbulance = 42f; // D'où elle arrive en roulant

        private static void InstallerFinAmbulance(Scene scene, StringBuilder rapport)
        {
            rapport.AppendLine().AppendLine("Fin du scénario (ambulance) :");
            var ambulancier = Trouver<Ambulancier>(scene);
            GameObject rue = TrouverParNom(scene, "Rue");
            GameObject victime = TrouverParNom(scene, "Victime");
            GameObject arret = TrouverParNom(scene, "ArretVoiture");
            GameObject departVictime = TrouverParNom(scene, "DepartVictime");
            var compteur = Trouver<CompteurCompressions>(scene);
            Transform ambulance = rue != null ? rue.transform.Find("Ambulance") : null;
            if (ambulancier == null || victime == null || arret == null || departVictime == null || compteur == null
                || compteur.pointCompression == null || ambulance == null || ambulancier.pointArrivee == null)
            {
                rapport.AppendLine("- Ambulance : ambulancier, ambulance ou points de la rue introuvables (lance d'abord le reste du menu).");
                return;
            }

            // La rue, d'après les points de l'accident : « sens » = circulation de la voie côté parc, « dehors » = du parc vers la rue
            Vector3 sens = Vector3.ProjectOnPlane(arret.transform.forward, Vector3.up).normalized;
            Vector3 dehors = Vector3.ProjectOnPlane(departVictime.transform.forward, Vector3.up).normalized;
            float sol = arret.transform.position.y;
            Vector3 centreVoie = arret.transform.position - sens * 4.5f; // ArretVoiture = milieu de la voie + 4,5 m
            Vector3 poitrine = compteur.pointCompression.position;

            // Les mesures de l'ambulance (sa caisse : avant = +Z, posée au sol)
            var caisse = ambulance.GetComponent<BoxCollider>();
            float demiLongueur = caisse != null ? caisse.size.z * 0.5f : 2.2f;
            float demiLargeur = caisse != null ? caisse.size.x * 0.5f : 1.1f;
            float hauteur = caisse != null ? caisse.size.y : 2.4f;
            float arriereZ = caisse != null ? caisse.center.z - demiLongueur : -demiLongueur;

            // Sur l'autre voie, elle roule vers « -sens » : elle passe à côté de la victime, se range vers le milieu
            // de la rue et se gare juste après elle, les portes arrière tournées vers elle, à 5 m
            Vector3 avance = -sens;
            float cotePoitrine = Vector3.Dot(poitrine - centreVoie, dehors); // Négatif : la victime est côté parc
            float cote = Mathf.Clamp(cotePoitrine + EcartCoteAmbulance, 0f, LargeurVoie);
            float ecartCote = cote - cotePoitrine;
            float ecartLong = Mathf.Sqrt(Mathf.Max(EcartLongMinAmbulance * EcartLongMinAmbulance,
                                                   DistancePortesAmbulance * DistancePortesAmbulance - ecartCote * ecartCote));
            Vector3 aLaHauteurDeLaVictime = centreVoie + dehors * cote + sens * Vector3.Dot(poitrine - centreVoie, sens);
            Vector3 portes = aLaHauteurDeLaVictime + avance * ecartLong;
            Vector3 centre = portes - avance * arriereZ; // arriereZ est négatif : le centre est plus loin, vers l'avant
            Quaternion cap = Quaternion.LookRotation(avance, Vector3.up);
            Transform place = PointRue(scene, "PlaceAmbulance", centre, cap, sol);
            // Elle part de loin, au milieu de l'autre voie (elle ne frôle pas la voiture de l'accident) ; elle se range en freinant
            Vector3 departRoute = centre - avance * DistanceArriveeAmbulance + dehors * (LargeurVoie - cote);
            Transform depart = PointRue(scene, "DepartAmbulance", departRoute, cap, sol);
            Undo.RecordObject(ambulance, "Ambulance garée près de la victime");
            ambulance.SetPositionAndRotation(place.position, place.rotation);

            // La sirène, sur le toit
            Transform toit = ambulance.Find("Sirene");
            if (toit == null)
            {
                toit = new GameObject("Sirene").transform;
                Undo.RegisterCreatedObjectUndo(toit.gameObject, "Créer la sirène");
                toit.SetParent(ambulance, false);
            }
            toit.localPosition = new Vector3(0f, hauteur, caisse != null ? caisse.center.z : 0f);
            AudioSource sirene = Haut_Parleur(toit.gameObject, 0.9f);
            sirene.minDistance = 6f;
            sirene.maxDistance = 120f;
            sirene.dopplerLevel = 0.6f; // Le son monte puis descend quand elle passe : comme une vraie ambulance

            // Les portes arrière ouvertes (cachées tant qu'elle roule)
            GameObject ouvertes = PortesOuvertesAmbulance(ambulance, demiLargeur, hauteur, arriereZ, caisse != null ? caisse.center.y - hauteur * 0.5f : 0f);

            // L'ambulancier descend par l'arrière, face à la victime, et la rejoint en la contournant
            Vector3 dehorsPortes = portes - avance * 0.9f;
            Transform departAmbulancier = PointRue(scene, "DepartAmbulancier", dehorsPortes,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(poitrine - dehorsPortes, Vector3.up).normalized, Vector3.up), sol);

            Undo.RecordObject(ambulancier, "Ambulance qui arrive en roulant");
            ambulancier.ambulance = ambulance.gameObject;
            ambulancier.placeAmbulance = place;
            ambulancier.departAmbulance = depart;
            ambulancier.sirene = sirene;
            ambulancier.portesOuvertes = ouvertes;
            ambulancier.pointDepart = departAmbulancier;
            if (Limites(victime, out Bounds corps))
                ambulancier.chemin = Detour(departAmbulancier.position, ambulancier.pointArrivee.position, corps);
            EditorUtility.SetDirty(ambulancier);

            float distance = Vector3.Distance(Vector3.ProjectOnPlane(portes, Vector3.up), Vector3.ProjectOnPlane(poitrine, Vector3.up));
            rapport.AppendLine($"- Ambulance : arrive en roulant (sirène, gyrophares) et se gare ses portes arrière à {distance:0.0} m de la victime ; " +
                               "les portes s'ouvrent, l'ambulancier en descend.");

            var accident = Trouver<AccidentVoiture>(scene);
            Transform corpsVictime = accident != null && accident.victime != null ? accident.victime : victime.transform;
            InstallerEvacuation(scene, rapport, ambulancier, corpsVictime, ambulance, portes, sol);
        }

        // --- 23. Jouer sans manettes : se téléporter en pinçant (l'arc et le disque d'arrivée) ---

        private static void InstallerTeleportationMains(Scene scene, StringBuilder rapport)
        {
            var mains = Trouver<MainsJoueur>(scene);
            var interactions = Trouver<InteractionsMains>(scene);
            var placer = Trouver<PlacerJoueur>(scene);
            if (mains == null || interactions == null || placer == null)
            {
                rapport.AppendLine("- Téléportation avec les mains : mains ou placement du joueur introuvables.");
                return;
            }

            var teleportation = Trouver<TeleportationMains>(scene);
            GameObject objet = teleportation != null ? teleportation.gameObject : CreerObjet("TeleportationMains", null, Vector3.zero);
            if (teleportation == null) teleportation = Ajouter<TeleportationMains>(objet);

            Material bleu = MateriauRepere("Cyan", new Color(0.2f, 0.8f, 1f));
            Material rouge = MateriauRepere("ArcInvalide", new Color(0.85f, 0.35f, 0.3f));
            var arc = objet.GetComponent<LineRenderer>();
            if (arc == null) arc = Undo.AddComponent<LineRenderer>(objet);
            Undo.RecordObject(arc, "Arc de téléportation");
            arc.useWorldSpace = true;
            arc.startWidth = 0.015f;
            arc.endWidth = 0.008f;
            arc.numCapVertices = 2;
            arc.positionCount = 0;
            arc.sharedMaterial = bleu;
            arc.shadowCastingMode = ShadowCastingMode.Off;
            arc.receiveShadows = false;
            arc.enabled = false;

            Transform cible = objet.transform.Find("Cible");
            if (cible == null)
            {
                cible = Piece(objet.transform, "Cible", PrimitiveType.Cylinder, bleu, Vector3.zero, new Vector3(0.35f, 0.004f, 0.35f));
                Undo.RegisterCreatedObjectUndo(cible.gameObject, "Disque d'arrivée");
            }
            cible.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            cible.gameObject.SetActive(false);

            Undo.RecordObject(teleportation, "Téléportation avec les mains");
            teleportation.mains = mains;
            teleportation.interactions = interactions;
            teleportation.placerJoueur = placer;
            teleportation.tete = Camera.main != null ? Camera.main.transform : null;
            teleportation.joueur = placer.origine != null ? placer.origine.transform : null;
            teleportation.arc = arc;
            teleportation.cible = cible;
            teleportation.materiauValide = bleu;
            teleportation.materiauInvalide = rouge;
            EditorUtility.SetDirty(teleportation);
            rapport.AppendLine("- Sans manettes : pincer en visant le sol montre un arc bleu, relâcher = téléportation (fondu). " +
                               "Bouton MODE ASSIS dans le menu de la montre.");
        }

        // --- 24. Aller chercher le DEA soi-même : la poignée verte sur le DEA, le cercle vert à côté de la victime ---

        private static void InstallerPorterDEA(Scene scene, StringBuilder rapport)
        {
            ApporterDEA apporter = Trouver<ApporterDEA>(scene);
            if (apporter == null || apporter.modeleDEA == null || apporter.positionCible == null
                || !Limites(apporter.modeleDEA.gameObject, out Bounds forme))
            {
                rapport.AppendLine("- Porter le DEA : le DEA ou sa place à côté de la victime est introuvable.");
                return;
            }

            GameObject racine = TrouverParNom(scene, "PorterDEA");
            if (racine == null) racine = CreerObjet("PorterDEA", null, Vector3.zero);
            foreach (string ancien in new[] { "PoigneeDEA", "CercleDEA", "BaliseDEA" })
            {
                Transform t = racine.transform.Find(ancien);
                if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
            }
            Material vert = MateriauRepere("PoigneeVerte", new Color(0.25f, 1f, 0.4f));

            // La poignée, sur le dessus du DEA (PorterDEA la garde dessus quand il bouge). On l'attrape de près seulement :
            // il faut marcher jusqu'à la borne. La main la garde quand l'étape change (l'appel se termine pendant qu'on le porte).
            var objet = new GameObject("PoigneeDEA");
            Undo.RegisterCreatedObjectUndo(objet, "Créer la poignée du DEA");
            objet.transform.SetParent(racine.transform, false);
            objet.transform.SetPositionAndRotation(forme.center + Vector3.up * (forme.extents.y + 0.03f),
                                                   Quaternion.Euler(0f, apporter.modeleDEA.eulerAngles.y, 0f));
            Vector3 zone = new Vector3(Mathf.Max(0.3f, forme.size.x + 0.08f), 0.22f, Mathf.Max(0.24f, forme.size.z + 0.08f));
            Poignee poignee = CreerPoignee(objet, zone, vert, PrimitiveType.Capsule, new Vector3(0.05f, 0.12f, 0.05f), new Vector3(0f, 0f, 90f));
            poignee.prendreDeLoin = false;
            poignee.garderEntreEtapes = true;

            // Le cercle vert en pointillés à côté de la victime, et « Pose le DEA ici » au-dessus (sans collider : rien ne bloque)
            Transform cercle = Vide(racine.transform, "CercleDEA", Vector3.zero);
            Undo.RegisterCreatedObjectUndo(cercle.gameObject, "Créer le cercle du DEA");
            cercle.position = apporter.positionCible.position + Vector3.up * 0.02f;
            const int traits = 16;
            const float rayon = 0.45f;
            for (int i = 0; i < traits; i++)
            {
                float angle = i * 360f / traits;
                Vector3 place = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * rayon;
                Transform trait = Piece(cercle, "Trait", PrimitiveType.Cube, vert, place, new Vector3(0.12f, 0.01f, 0.035f), new Vector3(0f, angle, 0f));
                trait.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            TMPro.TMP_Text texte = CreerTexte(cercle, "TexteDepot", new Vector2(0.7f, 0.15f), 0.9f);
            texte.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            texte.text = "Pose le DEA ici";
            texte.color = new Color(0.45f, 1f, 0.55f);
            if (texte.GetComponent<FaceAuJoueur>() == null) texte.gameObject.AddComponent<FaceAuJoueur>();
            cercle.gameObject.SetActive(false); // Visible seulement quand le joueur porte le DEA

            // La balise verte au-dessus de la borne : une grosse flèche qui pointe vers le DEA, « DEA » écrit au-dessus,
            // et un fin rayon vert qui monte (on la voit de loin, depuis la victime). PorterDEA la montre en mode Guidé
            // tant qu'on peut aller chercher le DEA.
            GameObject station = TrouverParNom(scene, "StationDEA");
            float haut = station != null && Limites(station, out Bounds borne) ? borne.max.y : forme.max.y + 0.8f;
            Vector3 dessus = station != null ? station.transform.position : forme.center;
            Transform balise = Vide(racine.transform, "BaliseDEA", Vector3.zero);
            Undo.RegisterCreatedObjectUndo(balise.gameObject, "Créer la balise du DEA");
            balise.position = new Vector3(dessus.x, haut + 0.45f, dessus.z);
            Transform fleche = Vide(balise, "Fleche", Vector3.zero);
            fleche.gameObject.AddComponent<FaceAuJoueur>();
            Piece(fleche, "Tige", PrimitiveType.Cube, vert, new Vector3(0f, 0.2f, 0f), new Vector3(0.09f, 0.3f, 0.03f));
            Piece(fleche, "PointeGauche", PrimitiveType.Cube, vert, new Vector3(-0.06f, 0.03f, 0f), new Vector3(0.05f, 0.2f, 0.03f), new Vector3(0f, 0f, 45f));
            Piece(fleche, "PointeDroite", PrimitiveType.Cube, vert, new Vector3(0.06f, 0.03f, 0f), new Vector3(0.05f, 0.2f, 0.03f), new Vector3(0f, 0f, -45f));
            Piece(balise, "Rayon", PrimitiveType.Cylinder, vert, new Vector3(0f, 1.6f, 0f), new Vector3(0.04f, 1.2f, 0.04f));
            foreach (Renderer rendu in balise.GetComponentsInChildren<Renderer>(true)) rendu.shadowCastingMode = ShadowCastingMode.Off;
            TMPro.TMP_Text titre = CreerTexte(fleche, "TexteBalise", new Vector2(0.6f, 0.2f), 1.4f);
            titre.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            titre.text = "<b>DEA</b>";
            titre.color = new Color(0.45f, 1f, 0.55f);
            balise.gameObject.SetActive(false);

            var porter = Ajouter<PorterDEA>(racine);
            var passant = Trouver<PassantDEA>(scene);
            Undo.RecordObject(porter, "Porter le DEA");
            porter.dea = apporter;
            porter.poignee = poignee;
            porter.cercle = cercle;
            porter.balise = balise;
            porter.passant = passant;
            EditorUtility.SetDirty(porter);
            if (passant != null)
            {
                Undo.RecordObject(passant, "Le passant sait si le joueur a pris le DEA");
                passant.porteur = porter;
                EditorUtility.SetDirty(passant);
            }
            DeaController dea = Trouver<DeaController>(scene);
            if (dea != null)
            {
                Undo.RecordObject(dea, "Le DEA sait s'il est à côté de la victime");
                dea.apporter = apporter;
                EditorUtility.SetDirty(dea);
            }
            rapport.AppendLine("- Aller chercher le DEA soi-même : poignée verte sur le DEA dans sa borne (pincer, ou bouton de prise de près), " +
                               "on le porte jusqu'au cercle vert à côté de la victime. Le passant n'y va pas si le joueur l'a pris. " +
                               $"Balise verte (flèche « DEA ») au-dessus de la borne, à {haut + 0.45f - (station != null ? station.transform.position.y : 0f):0.0} m du sol.");
        }

        // --- 22. L'évacuation : la civière, la poignée des jambes, l'intérieur de l'ambulance ---

        private const string ConsigneFin = "Les secours sont là ! Aide l'ambulancier : prends les jambes de la victime (poignée verte) " +
                                           "pour la soulever avec lui, pousse la civière jusqu'à l'ambulance, puis monte avec eux.";
        private const float ProfondeurInterieur = 40f; // L'intérieur de l'ambulance est construit sous la rue, hors de vue

        private static void InstallerEvacuation(Scene scene, StringBuilder rapport, Ambulancier ambulancier, Transform victime,
                                                Transform ambulance, Vector3 portes, float sol)
        {
            GameObject racine = TrouverParNom(scene, "Evacuation");
            if (racine == null) racine = CreerObjet("Evacuation", null, Vector3.zero);
            foreach (string ancien in new[] { "Civiere", "PoigneeJambes", "InterieurAmbulance" })
            {
                Transform t = racine.transform.Find(ancien);
                if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
            }

            Material vert = MateriauRepere("PoigneeVerte", new Color(0.25f, 1f, 0.4f));
            Transform civiere = Civiere(racine.transform, ambulance, vert, out Transform ancre, out Transform pieds, out GameObject sangles, out Poignee pousser);
            Poignee jambes = PoigneeJambes(racine.transform, vert);
            Transform interieur = InterieurAmbulance(racine.transform, new Vector3(portes.x, sol - ProfondeurInterieur, portes.z), ambulance.rotation,
                                                     out Transform placeCiviere, out Transform placeAmbulancier, out Transform placeJoueur,
                                                     out AudioSource route, out AudioSource sireneEtouffee, out AudioSource moniteur);

            var evacuation = Ajouter<Evacuation>(racine);
            Undo.RecordObject(evacuation, "Évacuation");
            evacuation.ambulancier = ambulancier;
            evacuation.victime = victime;
            evacuation.placerJoueur = Trouver<PlacerJoueur>(scene);
            evacuation.bilan = Trouver<BilanController>(scene);
            evacuation.civiere = civiere;
            evacuation.ancre = ancre;
            evacuation.pieds = pieds;
            evacuation.sangles = sangles;
            evacuation.poigneeJambes = jambes;
            evacuation.poigneePousser = pousser;
            evacuation.sonCiviere = civiere.GetComponent<AudioSource>();
            evacuation.interieur = interieur.gameObject;
            evacuation.interieurCiviere = placeCiviere;
            evacuation.interieurAmbulancier = placeAmbulancier;
            evacuation.interieurJoueur = placeJoueur;
            evacuation.sonRoute = route;
            evacuation.sireneInterieur = sireneEtouffee;
            evacuation.moniteur = moniteur;

            // Les poses (IK) : l'ambulancier se penche et pose les mains (épaules de la victime, cadre de la civière) ;
            // la victime croise les bras et serre les jambes quand on la porte
            int poses = 0;
            foreach (Transform personnage in new[] { victime, ambulancier != null && ambulancier.personnage != null ? ambulancier.personnage.transform : null })
            {
                Animator animateur = personnage != null ? personnage.GetComponentInChildren<Animator>(true) : null;
                if (animateur == null) continue;
                var pose = Ajouter<PoseIK>(animateur.gameObject);
                Undo.RecordObject(pose, "Pose IK");
                pose.animateur = animateur;
                EditorUtility.SetDirty(pose);
                poses++;
            }
            rapport.AppendLine($"- Évacuation : {poses} pose(s) IK (ambulancier penché, mains aux épaules et sur la civière ; victime bras croisés).");
            evacuation.hauteurMatelas = HauteurMatelas;
            evacuation.demiLongueurCiviere = LongueurCiviere * 0.5f;
            EditorUtility.SetDirty(evacuation);

            // La consigne de la fin, et la voix du bilan (08_Bilan) si elle est enregistrée
            var panneau = Trouver<PanneauConsignesController>(scene);
            int fin = (int)ScenarioStepId.End;
            if (panneau != null && panneau.consignesParEtape != null && panneau.consignesParEtape.Length > fin)
            {
                Undo.RecordObject(panneau, "Consigne de la fin");
                panneau.consignesParEtape[fin] = ConsigneFin;
                EditorUtility.SetDirty(panneau);
            }
            GuideVocal guide = Trouver<GuideVocal>(scene);
            AudioClip voixBilan = ChargerVoix("08_Bilan");
            if (guide != null)
            {
                Undo.RecordObject(guide, "Voix du bilan");
                guide.voixBilan = voixBilan;
                EditorUtility.SetDirty(guide);
            }

            rapport.AppendLine("- Évacuation : le cœur repart, l'ambulancier amène la civière ; le joueur prend les jambes (poignée verte), " +
                               "« à trois, on soulève », puis il pousse la civière jusqu'à l'ambulance et monte à l'arrière " +
                               "(« Bon travail, tu lui as sauvé la vie »), puis le bilan.");
            rapport.AppendLine(voixBilan != null ? "  Voix du bilan : 08_Bilan trouvée." : "  Voix du bilan : 08_Bilan pas encore enregistrée (pas de voix à ce moment-là).");
        }

        private const float LongueurCiviere = 2f;
        private const float HauteurMatelas = 0.85f;

        // La civière : cadre, matelas bleu, pieds à roulettes (repliables), sangles orange, barre pour pousser au pied
        // Racine au sol, avant (+Z) = côté tête. Rangée (cachée) dans l'ambulance jusqu'à la fin du scénario.
        private static Transform Civiere(Transform parent, Transform ambulance, Material vert, out Transform ancre, out Transform pieds,
                                         out GameObject sangles, out Poignee pousser)
        {
            var objet = new GameObject("Civiere");
            Undo.RegisterCreatedObjectUndo(objet, "Créer la civière");
            Transform civiere = objet.transform;
            civiere.SetParent(parent, false);
            civiere.SetPositionAndRotation(ambulance.position, ambulance.rotation);

            Material metal = MateriauDecor("CiviereMetal", new Color(0.72f, 0.74f, 0.78f));
            Material matelas = MateriauDecor("CiviereMatelas", new Color(0.1f, 0.18f, 0.38f));
            Material noir = MateriauDecor("CiviereNoir", new Color(0.08f, 0.08f, 0.09f));
            Material orange = MateriauDecor("CiviereSangles", new Color(0.95f, 0.55f, 0.1f));
            float demi = LongueurCiviere * 0.5f;

            Piece(civiere, "Cadre", PrimitiveType.Cube, metal, new Vector3(0f, 0.72f, 0f), new Vector3(0.62f, 0.05f, LongueurCiviere));
            Piece(civiere, "Matelas", PrimitiveType.Cube, matelas, new Vector3(0f, 0.8f, 0f), new Vector3(0.56f, 0.1f, LongueurCiviere - 0.1f));
            Piece(civiere, "Oreiller", PrimitiveType.Cube, matelas, new Vector3(0f, 0.87f, demi - 0.3f), new Vector3(0.4f, 0.05f, 0.3f));

            // Les pieds : pivot sous le cadre, pour qu'ils se replient vers le haut
            pieds = Vide(civiere, "Pieds", new Vector3(0f, 0.7f, 0f));
            foreach (float x in new[] { -0.25f, 0.25f })
                foreach (float z in new[] { -demi + 0.2f, demi - 0.2f })
                {
                    Piece(pieds, "Pied", PrimitiveType.Cube, metal, new Vector3(x, -0.31f, z), new Vector3(0.04f, 0.6f, 0.04f));
                    Piece(pieds, "Roue", PrimitiveType.Cylinder, noir, new Vector3(x, -0.63f, z), new Vector3(0.12f, 0.025f, 0.12f), new Vector3(0f, 0f, 90f));
                }
            Piece(pieds, "Barre", PrimitiveType.Cube, metal, new Vector3(0f, -0.52f, 0f), new Vector3(0.5f, 0.03f, LongueurCiviere - 0.5f));

            ancre = Vide(civiere, "Ancre", new Vector3(0f, HauteurMatelas, 0f));

            // Les sangles orange (visibles quand la victime est attachée) : sur la poitrine et sur les cuisses.
            // Chacune = une bande par-dessus le corps et deux côtés qui descendent jusqu'au matelas (elle entoure le corps).
            // Evacuation les place à la hauteur réelle du corps quand la victime est posée, et les déroule en 0,3 s.
            sangles = Vide(civiere, "Sangles", Vector3.zero).gameObject;
            foreach (var (z, y) in new[] { (0.3f, 1.03f), (-0.45f, 0.98f) })
            {
                Transform sangle = Vide(sangles.transform, "Sangle", new Vector3(0f, y, z));
                Piece(sangle, "Dessus", PrimitiveType.Cube, orange, Vector3.zero, new Vector3(0.5f, 0.012f, 0.06f));
                Piece(sangle, "CoteGauche", PrimitiveType.Cube, orange, new Vector3(-0.25f, -0.05f, 0f), new Vector3(0.012f, 0.1f, 0.06f));
                Piece(sangle, "CoteDroit", PrimitiveType.Cube, orange, new Vector3(0.25f, -0.05f, 0f), new Vector3(0.012f, 0.1f, 0.06f));
            }
            sangles.SetActive(false);

            // La barre pour pousser, au pied, avec sa lueur verte et sa zone à attraper
            foreach (float x in new[] { -0.28f, 0.28f })
                Piece(civiere, "Montant", PrimitiveType.Cube, metal, new Vector3(x, 0.84f, -demi - 0.05f), new Vector3(0.03f, 0.24f, 0.03f));
            Piece(civiere, "BarrePousser", PrimitiveType.Cylinder, metal, new Vector3(0f, 0.96f, -demi - 0.05f), new Vector3(0.04f, 0.3f, 0.04f), new Vector3(0f, 0f, 90f));
            Transform poignee = Vide(civiere, "PoigneePousser", new Vector3(0f, 0.96f, -demi - 0.05f));
            pousser = CreerPoignee(poignee.gameObject, new Vector3(0.75f, 0.2f, 0.2f), vert, PrimitiveType.Cylinder,
                              new Vector3(0.065f, 0.33f, 0.065f), new Vector3(0f, 0f, 90f));

            AudioSource son = Haut_Parleur(objet, 0.6f);
            son.minDistance = 1f;
            son.maxDistance = 15f;
            objet.SetActive(false); // Cachée jusqu'à ce que l'ambulance se gare
            return civiere;
        }

        // La poignée verte sur les jambes de la victime (placée par Evacuation, sur ses tibias)
        private static Poignee PoigneeJambes(Transform parent, Material vert)
        {
            var objet = new GameObject("PoigneeJambes");
            Undo.RegisterCreatedObjectUndo(objet, "Créer la poignée des jambes");
            objet.transform.SetParent(parent, false);
            return CreerPoignee(objet, new Vector3(0.6f, 0.25f, 0.4f), vert, PrimitiveType.Capsule, new Vector3(0.13f, 0.32f, 0.13f), new Vector3(0f, 0f, 90f));
        }

        // Une poignée : zone à attraper (manette : bouton de saisie, de près ou au rayon ; main : pincer) et lueur verte
        private static Poignee CreerPoignee(GameObject objet, Vector3 zone, Material vert, PrimitiveType forme, Vector3 taille, Vector3 rotation)
        {
            var boite = objet.AddComponent<BoxCollider>();
            boite.size = zone;
            var interactable = objet.AddComponent<XRSimpleInteractable>();
            interactable.colliders.Clear();
            interactable.colliders.Add(boite);
            Transform lueur = Piece(objet.transform, "Lueur", forme, vert, Vector3.zero, taille, rotation);
            lueur.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var poignee = objet.AddComponent<Poignee>();
            poignee.interactable = interactable;
            poignee.zone = boite;
            poignee.lueur = lueur;
            lueur.gameObject.SetActive(false);
            return poignee;
        }

        // L'arrière de l'ambulance, vu de l'intérieur : murs blancs, armoires, banc, moniteur, lumière.
        // Construit sous la rue (hors de vue) et caché : il apparaît pendant le fondu au noir.
        // Repère : avant (+Z) = vers la cabine, droite (+X) = côté du banc où s'assoit le joueur.
        private static Transform InterieurAmbulance(Transform parent, Vector3 position, Quaternion rotation,
                                                    out Transform placeCiviere, out Transform placeAmbulancier, out Transform placeJoueur,
                                                    out AudioSource route, out AudioSource sireneEtouffee, out AudioSource moniteur)
        {
            var objet = new GameObject("InterieurAmbulance");
            Undo.RegisterCreatedObjectUndo(objet, "Créer l'intérieur de l'ambulance");
            Transform interieur = objet.transform;
            interieur.SetParent(parent, false);
            interieur.SetPositionAndRotation(position, rotation);

            Material murs = MateriauDecor("AmbulanceMurs", new Color(0.9f, 0.92f, 0.93f));
            Material plancher = MateriauDecor("AmbulancePlancher", new Color(0.42f, 0.47f, 0.52f));
            Material armoires = MateriauDecor("AmbulanceArmoires", new Color(0.78f, 0.8f, 0.83f));
            Material banc = MateriauDecor("AmbulanceBanc", new Color(0.2f, 0.35f, 0.62f));
            Material rouge = MateriauDecor("AmbulanceBande", new Color(0.8f, 0.15f, 0.12f));
            Material ecran = MateriauRepere("EcranMoniteur", new Color(0.02f, 0.05f, 0.04f));
            Material vitre = MateriauRepere("VitreAmbulance", new Color(0.6f, 0.76f, 0.88f));
            Material vertEcran = MateriauRepere("LigneMoniteur", new Color(0.3f, 1f, 0.45f));

            const float largeur = 2.4f, longueur = 3.8f, hauteur = 2.45f;
            float demiL = largeur * 0.5f, demiP = longueur * 0.5f;
            Piece(interieur, "Plancher", PrimitiveType.Cube, plancher, new Vector3(0f, -0.05f, 0f), new Vector3(largeur, 0.1f, longueur));
            Piece(interieur, "Plafond", PrimitiveType.Cube, murs, new Vector3(0f, hauteur + 0.05f, 0f), new Vector3(largeur, 0.1f, longueur));
            Piece(interieur, "MurGauche", PrimitiveType.Cube, murs, new Vector3(-demiL - 0.05f, hauteur * 0.5f, 0f), new Vector3(0.1f, hauteur, longueur));
            Piece(interieur, "MurDroit", PrimitiveType.Cube, murs, new Vector3(demiL + 0.05f, hauteur * 0.5f, 0f), new Vector3(0.1f, hauteur, longueur));
            Piece(interieur, "MurCabine", PrimitiveType.Cube, murs, new Vector3(0f, hauteur * 0.5f, demiP + 0.05f), new Vector3(largeur, hauteur, 0.1f));
            Piece(interieur, "PortesArriere", PrimitiveType.Cube, murs, new Vector3(0f, hauteur * 0.5f, -demiP - 0.05f), new Vector3(largeur, hauteur, 0.1f));
            Piece(interieur, "FenetreCabine", PrimitiveType.Cube, vitre, new Vector3(0f, 1.65f, demiP - 0.005f), new Vector3(0.9f, 0.35f, 0.01f));
            foreach (float x in new[] { -0.55f, 0.55f })
                Piece(interieur, "VitrePorte", PrimitiveType.Cube, vitre, new Vector3(x, 1.55f, -demiP + 0.005f), new Vector3(0.5f, 0.45f, 0.01f));
            Piece(interieur, "Separation", PrimitiveType.Cube, rouge, new Vector3(0f, 1.25f, -demiP + 0.006f), new Vector3(0.02f, 1.9f, 0.012f));
            foreach (float cote in new[] { -1f, 1f })
                Piece(interieur, "Bande", PrimitiveType.Cube, rouge, new Vector3(cote * (demiL - 0.005f), 1.05f, 0f), new Vector3(0.012f, 0.12f, longueur));

            // À gauche : armoires en haut et un comptoir ; à droite : le banc où s'assoit le joueur
            Piece(interieur, "Armoires", PrimitiveType.Cube, armoires, new Vector3(-demiL + 0.18f, 1.85f, 0.1f), new Vector3(0.36f, 0.65f, 2.6f));
            for (int i = 0; i < 4; i++)
                Piece(interieur, "Poignee", PrimitiveType.Cube, banc, new Vector3(-demiL + 0.365f, 1.7f, -1.05f + i * 0.65f + 0.3f), new Vector3(0.01f, 0.03f, 0.18f));
            Piece(interieur, "Comptoir", PrimitiveType.Cube, armoires, new Vector3(-demiL + 0.22f, 0.45f, demiP - 0.45f), new Vector3(0.44f, 0.9f, 0.8f));
            Piece(interieur, "Banc", PrimitiveType.Cube, banc, new Vector3(demiL - 0.27f, 0.23f, -0.25f), new Vector3(0.5f, 0.46f, 1.9f));
            Piece(interieur, "Dossier", PrimitiveType.Cube, banc, new Vector3(demiL - 0.06f, 0.8f, -0.25f), new Vector3(0.08f, 0.6f, 1.9f));

            // Le moniteur cardiaque, au mur de la cabine : un écran noir, une ligne verte, « ♥ 72 »
            Piece(interieur, "Moniteur", PrimitiveType.Cube, ecran, new Vector3(-0.55f, 1.55f, demiP - 0.06f), new Vector3(0.55f, 0.38f, 0.1f));
            float[] trace = { 0f, 0f, 0.06f, -0.08f, 0.1f, 0f, 0f };
            for (int i = 0; i < trace.Length; i++)
                Piece(interieur, "Trace", PrimitiveType.Cube, vertEcran, new Vector3(-0.73f + i * 0.045f, 1.6f + trace[i], demiP - 0.115f), new Vector3(0.05f, 0.012f, 0.005f));
            TMPro.TMP_Text pouls = CreerTexte(interieur, "Pouls", new Vector2(0.24f, 0.1f), 0.8f);
            pouls.transform.localPosition = new Vector3(-0.4f, 1.47f, demiP - 0.115f);
            pouls.color = new Color(0.3f, 1f, 0.45f);
            pouls.text = "<color=#FF6B6B>♥</color> 72";

            // La lumière du plafond
            var lumiere = Vide(interieur, "Lumiere", new Vector3(0f, hauteur - 0.2f, 0f)).gameObject.AddComponent<Light>();
            lumiere.type = LightType.Point;
            lumiere.range = 5f;
            lumiere.intensity = 2.5f;
            lumiere.color = new Color(1f, 0.96f, 0.9f);
            lumiere.shadows = LightShadows.None;
            Piece(interieur, "Plafonnier", PrimitiveType.Cube, MateriauRepere("Plafonnier", new Color(1f, 0.98f, 0.92f)),
                  new Vector3(0f, hauteur - 0.01f, 0f), new Vector3(0.5f, 0.02f, 1.2f));

            foreach (Renderer rendu in interieur.GetComponentsInChildren<Renderer>(true))
            {
                rendu.shadowCastingMode = ShadowCastingMode.Off;
                rendu.receiveShadows = false; // Sous la rue : on ne veut pas l'ombre du parc
            }

            // Les places : la civière au milieu (tête vers la cabine), l'ambulancier près de la tête, le joueur sur le banc
            placeCiviere = Vide(interieur, "PlaceCiviere", new Vector3(-0.3f, 0f, 0.15f));
            placeAmbulancier = Vide(interieur, "PlaceAmbulancier", new Vector3(0.15f, 0f, 1.3f));
            placeAmbulancier.localRotation = Quaternion.LookRotation(new Vector3(-0.3f, 0f, -1f));
            placeJoueur = Vide(interieur, "PlaceJoueur", new Vector3(0.7f, 0f, -0.4f));
            placeJoueur.localRotation = Quaternion.LookRotation(Vector3.left);

            // Les sons : le moteur, la sirène étouffée par la carrosserie, le bip du moniteur
            Transform sons = Vide(interieur, "Sons", new Vector3(0f, 1.2f, 0f));
            route = sons.gameObject.AddComponent<AudioSource>();
            route.playOnAwake = false;
            route.loop = true;
            route.spatialBlend = 0f;
            route.volume = 0.25f;
            Transform sirene = Vide(interieur, "SireneEtouffee", new Vector3(0f, hauteur, demiP));
            sireneEtouffee = sirene.gameObject.AddComponent<AudioSource>();
            sireneEtouffee.playOnAwake = false;
            sireneEtouffee.loop = true;
            sireneEtouffee.spatialBlend = 0f;
            sireneEtouffee.volume = 0.12f;
            sirene.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 700f;
            Transform bip = Vide(interieur, "BipMoniteur", new Vector3(-0.55f, 1.55f, demiP - 0.2f));
            moniteur = Haut_Parleur(bip.gameObject, 0.6f);
            moniteur.minDistance = 1f;
            moniteur.maxDistance = 8f;

            objet.SetActive(false);
            return interieur;
        }

        // Une pièce sans collision (le décor de la civière et de l'intérieur ne gêne ni les mains ni les rayons)
        private static Transform Piece(Transform parent, string nom, PrimitiveType forme, Material materiau, Vector3 position, Vector3 taille,
                                       Vector3 rotation = default)
        {
            GameObject piece = GameObject.CreatePrimitive(forme);
            piece.name = nom;
            Object.DestroyImmediate(piece.GetComponent<Collider>());
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = position;
            piece.transform.localEulerAngles = rotation;
            piece.transform.localScale = taille;
            piece.GetComponent<Renderer>().sharedMaterial = materiau;
            return piece.transform;
        }

        private static Transform Vide(Transform parent, string nom, Vector3 position)
        {
            var objet = new GameObject(nom);
            objet.transform.SetParent(parent, false);
            objet.transform.localPosition = position;
            return objet.transform;
        }

        // Portes arrière ouvertes : l'ouverture sombre (l'intérieur) et les deux battants ouverts sur les côtés
        private static GameObject PortesOuvertesAmbulance(Transform ambulance, float demiLargeur, float hauteur, float arriereZ, float bas)
        {
            Transform portes = ambulance.Find("PortesOuvertes");
            if (portes == null)
            {
                portes = new GameObject("PortesOuvertes").transform;
                Undo.RegisterCreatedObjectUndo(portes.gameObject, "Créer les portes ouvertes");
                portes.SetParent(ambulance, false);
            }
            for (int i = portes.childCount - 1; i >= 0; i--) Undo.DestroyObjectImmediate(portes.GetChild(i).gameObject);

            float hauteurPorte = hauteur * 0.62f;
            float milieu = bas + 0.32f + hauteurPorte * 0.5f;
            float battant = demiLargeur * 0.85f;
            float largeurPorte = demiLargeur * 1.7f;
            // L'intérieur vu par les portes : gris (plus un aplat noir), avec le plancher clair, le plafonnier allumé
            // et les armoires sur les côtés (vidéo du 7 décembre : la civière s'enfonçait dans un rectangle noir)
            Material interieur = MateriauDecor("AmbulanceInterieurOuverture", new Color(0.32f, 0.35f, 0.38f));
            Material plancher = MateriauDecor("AmbulancePlancherOuverture", new Color(0.62f, 0.64f, 0.66f));
            Material armoires = MateriauDecor("AmbulanceArmoires", new Color(0.78f, 0.8f, 0.82f));
            Material plafonnier = MateriauRepere("Plafonnier", new Color(1f, 0.97f, 0.88f));
            Material blanc = MateriauDecor("AmbulancePortes", new Color(0.92f, 0.92f, 0.9f));
            float bord = arriereZ - 0.012f, devant = arriereZ - 0.014f;
            Marquage(portes, "Ouverture", interieur, new Vector3(0f, milieu, bord), new Vector3(largeurPorte, hauteurPorte, 0.02f));
            Marquage(portes, "PlancherOuverture", plancher, new Vector3(0f, milieu - hauteurPorte * 0.5f + 0.06f, devant), new Vector3(largeurPorte, 0.12f, 0.02f));
            Marquage(portes, "Plafonnier", plafonnier, new Vector3(0f, milieu + hauteurPorte * 0.5f - 0.08f, devant), new Vector3(largeurPorte * 0.45f, 0.05f, 0.02f));
            foreach (float cote in new[] { -1f, 1f })
                Marquage(portes, cote < 0f ? "ArmoireGauche" : "ArmoireDroite", armoires,
                         new Vector3(cote * largeurPorte * 0.4f, milieu + 0.1f, devant), new Vector3(largeurPorte * 0.2f, hauteurPorte * 0.6f, 0.02f));
            foreach (float cote in new[] { -1f, 1f })
                Marquage(portes, cote < 0f ? "BattantGauche" : "BattantDroit", blanc,
                         new Vector3(cote * (demiLargeur + 0.03f), milieu, arriereZ - battant * 0.5f), new Vector3(0.05f, hauteurPorte, battant));
            portes.gameObject.SetActive(false);
            return portes.gameObject;
        }
    }
}
