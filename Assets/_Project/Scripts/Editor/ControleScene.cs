using System.IO;
using System.Linq;
using System.Text;
using PremiersGestes.Characters;
using PremiersGestes.Interactions;
using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PremiersGestes.EditorTools
{
    /// <summary>
    /// Menu « Premiers Gestes → Contrôler la scène » : écrit un rapport sur l'état de la scène Main
    /// et prend des photos depuis les endroits clés (départ, près de la victime, vue de dessus).
    /// Résultats dans le dossier Logs/Controle du projet (ignoré par Git).
    /// Fonctionne aussi en mode Play : le rapport montre alors l'état pendant le jeu.
    /// </summary>
    public static class ControleScene
    {
        private static string Dossier => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Controle"));

        [MenuItem("Premiers Gestes/Contrôler la scène (rapport et photos)")]
        private static void Controler()
        {
            if (!EditorApplication.isPlaying) AssetDatabase.Refresh(); // Fait voir à Unity les scripts modifiés (sinon le menu tournerait avec l'ancienne version)
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorUtility.DisplayDialog("Premiers Gestes", "Unity prépare encore les scripts (rond qui tourne en bas à droite). Attends la fin, puis relance ce menu.", "OK");
                return;
            }
            Directory.CreateDirectory(Dossier);
            Scene scene = SceneManager.GetActiveScene();
            string suffixe = EditorApplication.isPlaying ? "_play" : "";

            File.WriteAllText(Path.Combine(Dossier, $"rapport{suffixe}.txt"), Rapport(scene), Encoding.UTF8);
            int photos = PrendrePhotos(scene, suffixe);

            EditorUtility.DisplayDialog("Premiers Gestes",
                $"Contrôle terminé : rapport et {photos} photo(s) dans\n{Dossier}\n\nDis à Claude « c'est fait ».", "OK");
        }

        // --- Rapport ---

        private static string Rapport(Scene scene)
        {
            var r = new StringBuilder();
            r.AppendLine($"=== Contrôle de la scène {scene.name} — {System.DateTime.Now:yyyy-MM-dd HH:mm} — {(EditorApplication.isPlaying ? "PLAY" : "édition")}");

            r.AppendLine("\n[Projet]");
            r.AppendLine($"Nom de l'application : {PlayerSettings.productName}");
            r.AppendLine($"Plateforme active : {EditorUserBuildSettings.activeBuildTarget}");
            r.AppendLine("Scènes du build : " + string.Join(", ", EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path)));

            r.AppendLine("\n[Racines de la scène]");
            foreach (GameObject racine in scene.GetRootGameObjects())
                r.AppendLine($"- {racine.name} ({racine.transform.childCount} enfants){(racine.activeSelf ? "" : " INACTIF")}");

            r.AppendLine("\n[Simulateur XR]");
            int simulateurs = Tous<MonoBehaviour>(scene).Count(c => c != null && (c.GetType().Name == "XRInteractionSimulator" || c.GetType().Name == "XRDeviceSimulator"));
            r.AppendLine($"Simulateurs présents : {simulateurs} (doit être 0 en édition)");

            r.AppendLine("\n[Joueur]");
            var origine = Tous<Unity.XR.CoreUtils.XROrigin>(scene).FirstOrDefault();
            if (origine != null)
            {
                r.AppendLine($"XR Origin : {Chemin(origine.transform)} pos {origine.transform.position} mode {origine.RequestedTrackingOriginMode} offset Y {origine.CameraYOffset}");
                if (origine.Camera != null)
                {
                    r.AppendLine($"Caméra : {Chemin(origine.Camera.transform)} pos {origine.Camera.transform.position}");
                    foreach (Behaviour b in origine.Camera.GetComponents<Behaviour>())
                        r.AppendLine($"   composant {b.GetType().Name} activé={b.enabled}");
                }
            }
            else r.AppendLine("XR Origin : INTROUVABLE");
            string[] typesJoueur = { "InputActionManager", "ControllerInputActionManager", "TeleportInteractor", "NearFarInteractor", "XRRayInteractor", "DynamicMoveProvider", "ContinuousMoveProvider", "GravityProvider", "JumpProvider", "SnapTurnProvider" };
            foreach (MonoBehaviour c in Tous<MonoBehaviour>(scene).Where(c => c != null && (typesJoueur.Contains(c.GetType().Name) || c.GetType().Name.Contains("TeleportationProvider"))))
            {
                var so = new SerializedObject(c);
                string extra = "";
                var mouvement = so.FindProperty("m_SmoothMotionEnabled");
                if (mouvement != null) extra += $" mouvementContinu={mouvement.boolValue}";
                var rotation = so.FindProperty("m_SmoothTurnEnabled");
                if (rotation != null) extra += $" rotationContinue={rotation.boolValue}";
                var gravite = so.FindProperty("m_UseGravity");
                if (gravite != null) extra += $" gravité={gravite.boolValue}";
                var vitesse = so.FindProperty("m_MoveSpeed");
                if (vitesse != null) extra += $" vitesse={vitesse.floatValue:0.0} m/s";
                r.AppendLine($"   {c.GetType().Name} sur {Chemin(c.transform)} activé={c.enabled && c.gameObject.activeInHierarchy}{extra}");
            }

            r.AppendLine("\n[Téléportation]");
            foreach (var zone in Tous<UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.BaseTeleportationInteractable>(scene))
                r.AppendLine($"- {zone.GetType().Name} {Chemin(zone.transform)} pos {zone.transform.position} calques {zone.interactionLayers.value} actif={zone.isActiveAndEnabled}");

            r.AppendLine("\n[Personnages]");
            GameObject victime = Nom(scene, "Victime");
            foreach (string nom in new[] { "Victime", "Temoin1", "Temoin2" })
            {
                GameObject p = Nom(scene, nom);
                if (p == null) { r.AppendLine($"- {nom} : INTROUVABLE"); continue; }
                var anim = p.GetComponent<Animator>();
                r.AppendLine($"- {nom} {Chemin(p.transform)} pos {p.transform.position} rot {p.transform.eulerAngles} anim={(anim != null && anim.runtimeAnimatorController != null ? anim.runtimeAnimatorController.name : "aucune")} bas du corps y={BasDuCorps(p):0.00}");
            }
            GameObject panneauEntrainement = Nom(scene, "CanvasEntrainement");
            if (panneauEntrainement != null)
            {
                r.AppendLine($"Panneau d'entraînement : {panneauEntrainement.transform.position}");
                foreach (string nom in new[] { "Temoin1", "Temoin2" })
                {
                    GameObject p = Nom(scene, nom);
                    if (p != null) r.AppendLine($"   distance {nom} → panneau d'entraînement : {Vector3.Distance(Plat(p.transform.position), Plat(panneauEntrainement.transform.position)):0.0} m");
                }
            }

            r.AppendLine("\n[Objets nommés DEA, Telephone_VR, PanneauConsignes]");
            foreach (Transform t in Tous<Transform>(scene).Where(t => t.name == "DEA" || t.name == "Telephone_VR" || t.name == "PanneauConsignes" || t.name == "DEAInteractif"))
            {
                string source = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject);
                r.AppendLine($"- {Chemin(t)} pos {t.position} rot {t.eulerAngles} échelle {t.lossyScale} actif={t.gameObject.activeInHierarchy} prefab={source}");
            }
            GameObject consignes = Nom(scene, "PanneauConsignes");
            if (consignes != null && origine != null)
            {
                Transform support = consignes.transform.Find("SupportPanneau");
                Transform cible = support != null ? support : consignes.transform;
                Vector3 versJoueur = Plat(origine.transform.position - cible.position).normalized;
                r.AppendLine($"Panneau de consignes (support) pos {cible.position} avant {cible.forward} — produit avec la direction du joueur : {Vector3.Dot(Plat(cible.forward).normalized, versJoueur):0.00}");
            }

            r.AppendLine("\n[Gestes]");
            Transform ancre = Nom(scene, "PresDeLaVictime")?.transform;
            foreach (string nom in new[] { "Epaule", "PointCompression", "EmplacementDroite", "EmplacementGauche", "BoutonChoc", "Electrode_1", "Electrode_2", "PositionDEA", "PresDeLaVictime", "PanneauRCR", "Danger_1", "Danger_2", "Danger_3", "Ambulancier", "DepartAmbulancier", "ArriveeAmbulancier", "BorneDEA", "StationDEA", "DevantStationDEA", "DepotDEA", "PoigneeDEA", "CercleDEA", "EcranMontre", "BulleTelephone" })
            {
                GameObject g = Nom(scene, nom);
                if (g == null) { r.AppendLine($"- {nom} : INTROUVABLE"); continue; }
                string distance = ancre != null ? $" à {Vector3.Distance(ancre.position, g.transform.position):0.00} m du point de téléportation" : "";
                Transform repere = g.transform.Find("Repere");
                r.AppendLine($"- {nom} pos {g.transform.position}{distance}{(repere != null ? $" repère actif={repere.gameObject.activeSelf}" : "")}");
            }

            r.AppendLine("\n[Composants du jeu]");
            foreach (System.Type type in new[] { typeof(ScenarioManager), typeof(GuideVocal), typeof(BilanController), typeof(ChanceSurvie), typeof(RetourEtape), typeof(GuideVisuel), typeof(FinScenario), typeof(JaugeRCR), typeof(ApporterDEA), typeof(ObjetReinitialisable), typeof(VerifierZone), typeof(ValiderEtapeInteraction), typeof(TelephoneAppel), typeof(CompteurCompressions), typeof(DeaController), typeof(WristMenuController), typeof(PanneauConsignesController), typeof(KneelHeightAdjuster) })
            {
                var trouves = Tous<Component>(scene).Where(c => c != null && type.IsInstanceOfType(c)).ToList();
                r.AppendLine($"- {type.Name} : {trouves.Count}{(trouves.Count > 0 ? " (" + string.Join(", ", trouves.Take(5).Select(c => c.name)) + ")" : "")}");
            }
            int manquants = Tous<Transform>(scene).Sum(t => t.GetComponents<Component>().Count(c => c == null));
            r.AppendLine($"Scripts manquants (Missing Script) : {manquants}");

            r.AppendLine("\n[Mains]");
            var reglagesXR = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            var suiviMains = reglagesXR != null ? reglagesXR.GetFeature<UnityEngine.XR.Hands.OpenXR.HandTracking>() : null;
            r.AppendLine($"Suivi des mains du Quest (OpenXR Android) : {(suiviMains == null ? "INTROUVABLE" : suiviMains.enabled ? "activé" : "DÉSACTIVÉ")}");
            foreach (var pilote in Tous<UnityEngine.XR.Hands.XRHandSkeletonDriver>(scene))
            {
                var evenements = pilote.handTrackingEvents;
                r.AppendLine($"- {Chemin(pilote.transform)} : main {(evenements != null ? evenements.handedness.ToString() : "?")}, {(pilote.jointTransformReferences != null ? pilote.jointTransformReferences.Count : 0)} articulations, poignet {(pilote.rootTransform != null ? pilote.rootTransform.name : "MANQUANT")}");
            }
            foreach (MainsRCR mains in Tous<MainsRCR>(scene))
            {
                r.AppendLine($"- MainsRCR {Chemin(mains.transform)} : dessous {(mains.mainDuDessous != null ? mains.mainDuDessous.name : "MANQUANTE")}, dessus {(mains.mainDuDessus != null ? mains.mainDuDessus.name : "MANQUANTE")}, compteur {(mains.compteur != null ? "relié" : "MANQUANT")}, tête {(mains.tete != null ? mains.tete.name : "MANQUANTE")}, manettes cachées {(mains.visuelsManettes != null ? mains.visuelsManettes.Length : 0)}, avant-bras {(mains.avantBrasDessous != null && mains.avantBrasDessus != null ? "2" : "MANQUANTS")}");
            }
            var compteurMains = Tous<CompteurCompressions>(scene).FirstOrDefault();
            if (compteurMains != null)
                r.AppendLine($"Compteur RCR : vraies mains reliées {(compteurMains.mainsSuivies != null ? compteurMains.mainsSuivies.Count(m => m != null) : 0)}");
            var consignesPanneau = Tous<PanneauConsignesController>(scene).FirstOrDefault();
            if (consignesPanneau != null)
                r.AppendLine($"Consigne RCR : {consignesPanneau.Consigne(ScenarioStepId.Cpr)}");

            r.AppendLine("\n[Interfaces (Canvas)]");
            foreach (Canvas canvas in Tous<Canvas>(scene).Where(c => c.isRootCanvas))
            {
                bool rayon = canvas.GetComponent("TrackedDeviceGraphicRaycaster") != null;
                r.AppendLine($"- {Chemin(canvas.transform)} mode={canvas.renderMode} rayonXR={rayon} actif={canvas.gameObject.activeInHierarchy}");
            }
            foreach (MonoBehaviour module in Tous<MonoBehaviour>(scene).Where(c => c != null && c.GetType().Name.Contains("InputModule")))
                r.AppendLine($"Module d'entrée : {module.GetType().Name} sur {Chemin(module.transform)}");

            if (EditorApplication.isPlaying && ScenarioManager.Instance != null)
                r.AppendLine($"\n[Jeu] Étape en cours : {ScenarioManager.Instance.CurrentStep}, mode {ModeJeu.Actuel}, survie {(ChanceSurvie.Instance != null ? ChanceSurvie.Instance.Texte : "?")}");

            return r.ToString();
        }

        // --- Photos ---

        private static int PrendrePhotos(Scene scene, string suffixe)
        {
            var origine = Tous<Unity.XR.CoreUtils.XROrigin>(scene).FirstOrDefault();
            Vector3 depart = origine != null ? origine.transform.position : Vector3.zero;
            Vector3 avant = origine != null ? Plat(origine.transform.forward).normalized : Vector3.forward;
            if (avant.sqrMagnitude < 0.01f) avant = Vector3.forward;

            int photos = 0;
            Vector3 yeux = depart + Vector3.up * 1.6f;
            photos += Photo($"1_depart_devant{suffixe}", yeux, Quaternion.LookRotation(avant));
            photos += Photo($"2_depart_droite{suffixe}", yeux, Quaternion.LookRotation(Quaternion.Euler(0f, 50f, 0f) * avant));
            photos += Photo($"3_depart_gauche{suffixe}", yeux, Quaternion.LookRotation(Quaternion.Euler(0f, -60f, 0f) * avant));

            GameObject ancre = Nom(scene, "PresDeLaVictime");
            GameObject poitrine = Nom(scene, "PointCompression");
            GameObject victime = Nom(scene, "Victime");
            if (ancre != null && poitrine != null)
            {
                Vector3 aGenoux = ancre.transform.position + Vector3.up * 1.0f;
                photos += Photo($"4_pres_victime_a_genoux{suffixe}", aGenoux, Quaternion.LookRotation(poitrine.transform.position - aGenoux));
                Vector3 debout = ancre.transform.position + Vector3.up * 1.6f - ancre.transform.forward * 0.8f;
                photos += Photo($"5_pres_victime_debout{suffixe}", debout, Quaternion.LookRotation(poitrine.transform.position - debout));
            }
            if (victime != null)
            {
                Vector3 centre = (Plat(depart) + Plat(victime.transform.position)) / 2f;
                Vector3 haut = centre + new Vector3(0f, 9f, -6f);
                photos += Photo($"6_vue_ensemble{suffixe}", haut, Quaternion.LookRotation(centre - haut));
                Vector3 cote = victime.transform.position + Plat(victime.transform.right).normalized * -2.5f + Vector3.up * 1.2f;
                photos += Photo($"7_victime_de_cote{suffixe}", cote, Quaternion.LookRotation(victime.transform.position + Vector3.up * 0.2f - cote));
            }

            // Le chemin de l'ambulancier : depuis son point d'arrivée, on regarde d'où il vient
            GameObject arrivee = Nom(scene, "ArriveeAmbulancier");
            GameObject departAmbulancier = Nom(scene, "DepartAmbulancier");
            if (arrivee != null && departAmbulancier != null)
            {
                Vector3 oeil = arrivee.transform.position + Vector3.up * 1.6f;
                photos += Photo($"8_chemin_ambulancier{suffixe}", oeil, Quaternion.LookRotation(departAmbulancier.transform.position + Vector3.up * 1f - oeil));
            }

            if (ancre != null && poitrine != null) photos += PhotosMainsRCR(scene, ancre.transform, poitrine.transform, suffixe);
            photos += PhotoPoche(scene, yeux, depart.y, avant, suffixe);
            if (suffixe == "" && ancre != null && poitrine != null) photos += PhotosRelais(scene, ancre.transform, poitrine.transform);
            if (suffixe == "") photos += PhotosAccident(scene, yeux);

            // La borne du DEA : vue depuis la victime (on doit la voir de loin), puis de près
            GameObject station = Nom(scene, "StationDEA");
            if (station != null)
            {
                Vector3 haut = station.transform.position + Vector3.up * 1.4f;
                if (ancre != null)
                {
                    Vector3 aGenoux = ancre.transform.position + Vector3.up * 1.0f;
                    photos += Photo($"14_borne_dea_depuis_la_victime{suffixe}", aGenoux, Quaternion.LookRotation(haut - aGenoux));
                }
                Vector3 devant = station.transform.position + station.transform.forward * 2.2f + Vector3.up * 1.6f;
                photos += Photo($"15_borne_dea_de_pres{suffixe}", devant, Quaternion.LookRotation(haut - devant));
            }

            // Les animations de Yohann, posées sur l'allée (en édition seulement)
            if (suffixe == "") photos += PhotosAnimations(depart + avant * 11f, avant);
            return photos;
        }

        // L'accident devant le parc : la rue, la victime sur le passage piéton, la voiture arrêtée (copie temporaire)
        private static int PhotosAccident(Scene scene, Vector3 yeux)
        {
            AccidentVoiture accident = Tous<AccidentVoiture>(scene).FirstOrDefault();
            if (accident == null || accident.victime == null || accident.voiture == null || accident.arretVoiture == null) return 0;

            GameObject copie = Object.Instantiate(accident.voiture.gameObject);
            copie.hideFlags = HideFlags.HideAndDontSave;
            copie.transform.SetPositionAndRotation(accident.arretVoiture.position, accident.arretVoiture.rotation);
            foreach (Transform feu in copie.GetComponentsInChildren<Transform>(true))
                if (feu.name.StartsWith("Detresse")) feu.gameObject.SetActive(true);
            try
            {
                Vector3 victime = accident.victime.position;
                Vector3 sens = accident.arretVoiture.forward;
                Vector3 versRue = Vector3.ProjectOnPlane(victime - yeux, Vector3.up).normalized;
                int photos = 0;
                photos += Photo("18_accident_depuis_le_depart", yeux, Quaternion.LookRotation(victime + Vector3.up * 0.8f - yeux));
                Vector3 trottoir = victime - versRue * 4f + sens * -3f + Vector3.up * 1.6f;
                photos += Photo("18_accident_depuis_le_trottoir", trottoir, Quaternion.LookRotation(victime + sens * 2f - trottoir));
                Vector3 haut = victime - versRue * 10f + Vector3.up * 14f;
                photos += Photo("18_accident_vue_ensemble", haut, Quaternion.LookRotation(victime + versRue * 4f - haut));

                // Là où le joueur arrive quand il appuie sur Commencer : droit devant (l'accident), puis à droite (les consignes)
                GameObject vue = Nom(scene, "VueAccident");
                if (vue != null)
                {
                    Vector3 oeil = vue.transform.position + Vector3.up * 1.6f;
                    Vector3 regard = Vector3.ProjectOnPlane(vue.transform.forward, Vector3.up).normalized;
                    photos += Photo("20_commencer_devant", oeil, Quaternion.LookRotation(regard));
                    photos += Photo("20_commencer_a_droite", oeil, Quaternion.LookRotation(Quaternion.AngleAxis(70f, Vector3.up) * regard));
                    Vector3 dessus = oeil - regard * 6f + Vector3.up * 8f;
                    photos += Photo("20_commencer_de_haut", dessus, Quaternion.LookRotation(victime - dessus));
                }
                return photos;
            }
            finally
            {
                Object.DestroyImmediate(copie);
            }
        }

        // L'ambulancier qui prend le relais : à genoux à sa place, en plein massage (copie temporaire, la scène ne change pas)
        private static int PhotosRelais(Scene scene, Transform ancre, Transform poitrine)
        {
            Ambulancier ambulancier = Tous<Ambulancier>(scene).FirstOrDefault();
            AnimationClip massage = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Prefabs/Personnages/Ch16_nonPBR@Administering Cpr.fbx")
                .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (ambulancier == null || ambulancier.personnage == null || ambulancier.pointArrivee == null || massage == null) return 0;

            GameObject copie = Object.Instantiate(ambulancier.personnage.gameObject);
            copie.hideFlags = HideFlags.HideAndDontSave;
            copie.SetActive(true);
            copie.transform.SetPositionAndRotation(ambulancier.pointArrivee.position, ambulancier.pointArrivee.rotation);
            PlayableGraph graphe = PlayableGraph.Create("ControleRelais");
            try
            {
                Animator animateur = copie.GetComponentInChildren<Animator>();
                if (animateur == null) return 0;
                animateur.applyRootMotion = false;
                animateur.runtimeAnimatorController = null; // Seule l'animation du massage doit jouer sur la copie
                var sortie = AnimationPlayableOutput.Create(graphe, "Animation", animateur);
                var lecture = AnimationClipPlayable.Create(graphe, massage);
                sortie.SetSourcePlayable(lecture);
                lecture.SetTime(massage.length * 0.35f);
                graphe.Evaluate();

                Vector3 point = poitrine.position;
                Vector3 versJoueur = Vector3.ProjectOnPlane(ancre.position - point, Vector3.up).normalized;
                Vector3 cote = Vector3.Cross(Vector3.up, versJoueur);
                int photos = 0;
                Vector3 aGenoux = ancre.position + Vector3.up * 1.0f;
                photos += Photo("17_relais_ambulancier_vue_joueur", aGenoux, Quaternion.LookRotation(point - aGenoux));
                Vector3 deCote = point + cote * 1.8f + Vector3.up * 0.7f;
                photos += Photo("17_relais_ambulancier_de_cote", deCote, Quaternion.LookRotation(point + Vector3.up * 0.2f - deCote));
                return photos;
            }
            finally
            {
                graphe.Destroy();
                Object.DestroyImmediate(copie);
            }
        }

        // --- Les animations de Yohann (Mixamo) : à quoi elles ressemblent, avant de les intégrer à la scène Main ---

        private static readonly string[] AnimationsYohann =
        {
            "Assets/_Project/Prefabs/Personnages/Remy@Kick To The Groin.fbx",
            "Assets/_Project/Prefabs/Personnages/Ch23_nonPBR@Receiving Cpr.fbx",
            "Assets/_Project/Prefabs/Personnages/Ch16_nonPBR@Administering Cpr.fbx",
            "Assets/_Project/Prefabs/Personnages/Ch22_nonPBR@Start Walking.fbx",
        };

        // Chaque animation jouée sur son propre personnage (copie temporaire) : photos au début, au milieu et à la fin,
        // et positions des os par rapport aux pieds, dans Logs/Controle/animations.txt
        private static int PhotosAnimations(Vector3 place, Vector3 avant)
        {
            var r = new StringBuilder();
            r.AppendLine($"=== Animations de Yohann — {System.DateTime.Now:yyyy-MM-dd HH:mm}");
            r.AppendLine("Positions par rapport aux pieds du personnage (X à sa droite, Y en haut, Z devant lui), en mètres.");
            Vector3 droite = Vector3.Cross(Vector3.up, avant);
            int photos = 0;
            foreach (string chemin in AnimationsYohann)
            {
                var modele = AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
                AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(chemin).OfType<AnimationClip>()
                    .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                string nom = Path.GetFileNameWithoutExtension(chemin).Split('@').Last().Replace(' ', '_').ToLowerInvariant();
                if (modele == null || clip == null)
                {
                    r.AppendLine($"\n{chemin} : modèle ou animation introuvable (pas encore importé ?)");
                    continue;
                }
                AnimationClipSettings reglages = AnimationUtility.GetAnimationClipSettings(clip);
                r.AppendLine($"\n[{nom}] {clip.length:0.00} s, boucle={reglages.loopTime}, humanoïde={clip.isHumanMotion}, " +
                             $"déplacement={clip.averageSpeed.magnitude:0.00} m/s, rotation={clip.averageAngularSpeed:0.0}°/s, " +
                             $"hauteur gardée={reglages.keepOriginalPositionY}, avance intégrée={reglages.loopBlendPositionXZ}");

                GameObject perso = Object.Instantiate(modele);
                perso.hideFlags = HideFlags.HideAndDontSave;
                perso.transform.SetPositionAndRotation(place, Quaternion.LookRotation(avant));
                var animateur = perso.GetComponentInChildren<Animator>();
                PlayableGraph graphe = default;
                try
                {
                    if (animateur == null || animateur.avatar == null || !animateur.avatar.isHuman)
                    {
                        r.AppendLine("   pas d'Animator humanoïde : impossible de jouer l'animation.");
                        continue;
                    }
                    animateur.applyRootMotion = false;
                    graphe = PlayableGraph.Create("ControleAnimation");
                    var sortie = AnimationPlayableOutput.Create(graphe, "Animation", animateur);
                    var lecture = AnimationClipPlayable.Create(graphe, clip);
                    sortie.SetSourcePlayable(lecture);
                    foreach (float part in new[] { 0f, 0.5f, 1f })
                    {
                        float t = clip.length * part * 0.999f;
                        lecture.SetTime(t);
                        graphe.Evaluate();
                        r.AppendLine($"   t={t:0.00} s : bassin {Os(perso, animateur, HumanBodyBones.Hips)}, poitrine {Os(perso, animateur, HumanBodyBones.Chest)}, " +
                                     $"tête {Os(perso, animateur, HumanBodyBones.Head)}, main G {Os(perso, animateur, HumanBodyBones.LeftHand)}, main D {Os(perso, animateur, HumanBodyBones.RightHand)}");
                        Vector3 cible = place + Vector3.up * 0.6f;
                        Vector3 oeil = place + droite * 2.8f + avant * 0.4f + Vector3.up * 1.4f;
                        photos += Photo($"16_anim_{nom}_{Mathf.RoundToInt(part * 100):000}", oeil, Quaternion.LookRotation(cible - oeil));
                    }
                }
                finally
                {
                    if (graphe.IsValid()) graphe.Destroy();
                    Object.DestroyImmediate(perso);
                }
            }

            // Croisements : une animation jouée sur le personnage d'un autre membre (le corps reste-t-il à l'endroit ?)
            const string massage = "Assets/_Project/Prefabs/Personnages/Ch16_nonPBR@Administering Cpr.fbx";
            const string attente = "Assets/_Project/Animation/Ch16_nonPBR@Idle.fbx";
            var croisements = new[]
            {
                ("massage_sur_ambulancier_ilyas", "Assets/ThirdParty/Ch16_nonPBR.fbx", massage),
                ("attente_sur_secouriste_yohann", massage, attente),
                ("attente_sur_conductrice", "Assets/_Project/Prefabs/Personnages/Ch22_nonPBR@Start Walking.fbx", attente),
                ("attente_sur_remy", "Assets/_Project/Prefabs/Personnages/Remy@Kick To The Groin.fbx", attente),
            };
            r.AppendLine("\n[Croisements] tête au-dessus du bassin = corps à l'endroit");
            foreach (var (nom, cheminModele, cheminClip) in croisements)
                photos += PhotoCroisee(nom, cheminModele, cheminClip, place, avant, droite, r);

            File.WriteAllText(Path.Combine(Dossier, "animations.txt"), r.ToString(), Encoding.UTF8);
            return photos;
        }

        private static int PhotoCroisee(string nom, string cheminModele, string cheminClip, Vector3 place, Vector3 avant, Vector3 droite, StringBuilder r)
        {
            var modele = AssetDatabase.LoadAssetAtPath<GameObject>(cheminModele);
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(cheminClip).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (modele == null || clip == null)
            {
                r.AppendLine($"- {nom} : modèle ou animation introuvable");
                return 0;
            }
            GameObject perso = Object.Instantiate(modele);
            perso.hideFlags = HideFlags.HideAndDontSave;
            perso.transform.SetPositionAndRotation(place, Quaternion.LookRotation(avant));
            PlayableGraph graphe = PlayableGraph.Create("ControleCroisement");
            try
            {
                Animator animateur = perso.GetComponentInChildren<Animator>();
                if (animateur == null || animateur.avatar == null || !animateur.avatar.isHuman)
                {
                    r.AppendLine($"- {nom} : pas d'Animator humanoïde");
                    return 0;
                }
                animateur.applyRootMotion = false;
                animateur.runtimeAnimatorController = null;
                var sortie = AnimationPlayableOutput.Create(graphe, "Animation", animateur);
                var lecture = AnimationClipPlayable.Create(graphe, clip);
                sortie.SetSourcePlayable(lecture);
                lecture.SetTime(clip.length * 0.45f);
                graphe.Evaluate();
                Transform tete = animateur.GetBoneTransform(HumanBodyBones.Head), bassin = animateur.GetBoneTransform(HumanBodyBones.Hips);
                bool aLEndroit = tete != null && bassin != null && tete.position.y > bassin.position.y;
                r.AppendLine($"- {nom} : {(aLEndroit ? "à l'endroit" : "À L'ENVERS")} (tête {Os(perso, animateur, HumanBodyBones.Head)}, bassin {Os(perso, animateur, HumanBodyBones.Hips)}, " +
                             $"avatar « {animateur.avatar.name} »)");
                Vector3 cible = place + Vector3.up * 0.8f;
                Vector3 oeil = place + droite * 3f + avant * 0.4f + Vector3.up * 1.4f;
                return Photo($"16_croise_{nom}", oeil, Quaternion.LookRotation(cible - oeil));
            }
            finally
            {
                graphe.Destroy();
                Object.DestroyImmediate(perso);
            }
        }

        private static string Os(GameObject perso, Animator animateur, HumanBodyBones os)
        {
            Transform t = animateur.GetBoneTransform(os);
            if (t == null) return "?";
            Vector3 p = perso.transform.InverseTransformPoint(t.position);
            return $"({p.x:0.00}, {p.y:0.00}, {p.z:0.00})";
        }

        // Le téléphone dans la poche, vu par le joueur qui baisse les yeux (copie temporaire, la scène ne change pas)
        private static int PhotoPoche(Scene scene, Vector3 yeux, float solY, Vector3 avant, string suffixe)
        {
            TelephonePoche modele = Tous<TelephonePoche>(scene).FirstOrDefault();
            if (modele == null) return 0;

            GameObject copie = Object.Instantiate(modele.gameObject);
            copie.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                TelephonePoche poche = copie.GetComponent<TelephonePoche>();
                Pose place = poche.Poche(yeux, Quaternion.LookRotation(avant), solY);
                copie.transform.SetPositionAndRotation(place.position, place.rotation);
                poche.PlacerAccessoires(); // Repère au-dessus du téléphone, comme pendant le jeu
                poche.AllumerEcran();      // L'écran affiche l'heure
                Transform repere = copie.transform.Find("Repere");
                if (repere != null) repere.gameObject.SetActive(true); // Comme en mode Guidé à l'étape Alerter
                Vector3 centre = poche.Centre;
                int photos = Photo($"12_telephone_poche{suffixe}", yeux, Quaternion.LookRotation(centre - yeux));
                // De près, pour voir quelle face est vers le joueur (écran ou dos)
                Vector3 pres = centre + (yeux - centre).normalized * 0.2f;
                photos += Photo($"13_telephone_poche_gros_plan{suffixe}", pres, Quaternion.LookRotation(centre - pres));
                return photos;
            }
            finally
            {
                Object.DestroyImmediate(copie);
            }
        }

        // Les mains croisées de la RCR, posées sur la poitrine comme pendant le jeu (copie temporaire, la scène ne change pas)
        private static int PhotosMainsRCR(Scene scene, Transform ancre, Transform poitrine, string suffixe)
        {
            MainsRCR modele = Tous<MainsRCR>(scene).FirstOrDefault();
            if (modele == null) return 0;

            GameObject copie = Object.Instantiate(modele.gameObject);
            copie.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                MainsRCR mains = copie.GetComponent<MainsRCR>();
                mains.visuelsManettes = null; // Ne pas toucher aux vraies manettes de la scène
                Vector3 tete = ancre.position + Vector3.up * 1.0f;
                mains.PoserMains(); // Comme dans le jeu : d'abord la pose des mains, puis la place (les avant-bras suivent les poignets)
                mains.Placer(poitrine, tete, 0f);
                mains.Afficher(true, true);

                Vector3 avant = copie.transform.forward;
                Vector3 droite = copie.transform.right;
                Vector3 point = poitrine.position;
                int photos = 0;
                photos += Photo($"9_mains_rcr_vue_joueur{suffixe}", tete, Quaternion.LookRotation(point - tete));
                Vector3 dessus = point + Vector3.up * 0.32f - avant * 0.22f;
                photos += Photo($"10_mains_rcr_gros_plan{suffixe}", dessus, Quaternion.LookRotation(point - dessus));
                Vector3 cote = point + droite * 0.32f + Vector3.up * 0.06f;
                photos += Photo($"11_mains_rcr_de_cote{suffixe}", cote, Quaternion.LookRotation(point + Vector3.up * 0.03f - cote));
                return photos;
            }
            finally
            {
                Object.DestroyImmediate(copie);
            }
        }

        internal static int Photo(string nom, Vector3 position, Quaternion rotation)
        {
            var objet = new GameObject("CameraControle") { hideFlags = HideFlags.HideAndDontSave };
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            try
            {
                var cam = objet.AddComponent<Camera>();
                Camera principale = Camera.main;
                if (principale != null) cam.CopyFrom(principale);
                cam.fieldOfView = 75f;
                cam.nearClipPlane = 0.05f;
                cam.transform.SetPositionAndRotation(position, rotation);
                cam.targetTexture = rt;

                var requete = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, requete)) RenderPipeline.SubmitRenderRequest(cam, requete);
                else cam.Render();

                RenderTexture precedente = RenderTexture.active;
                RenderTexture.active = rt;
                var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                image.Apply();
                RenderTexture.active = precedente;
                File.WriteAllBytes(Path.Combine(Dossier, nom + ".png"), image.EncodeToPNG());
                Object.DestroyImmediate(image);
                return 1;
            }
            catch (System.Exception erreur)
            {
                Debug.LogWarning($"[Contrôle] Photo « {nom} » impossible : {erreur.Message}");
                return 0;
            }
            finally
            {
                // La caméra lâche l'image avant qu'on la libère (sinon Unity signale une erreur en mode Play)
                var camera = objet.GetComponent<Camera>();
                if (camera != null) camera.targetTexture = null;
                Object.DestroyImmediate(objet);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        // --- Outils ---

        private static System.Collections.Generic.IEnumerable<T> Tous<T>(Scene scene) where T : Component
        {
            foreach (GameObject racine in scene.GetRootGameObjects())
                foreach (T c in racine.GetComponentsInChildren<T>(true))
                    yield return c;
        }

        private static GameObject Nom(Scene scene, string nom)
        {
            return Tous<Transform>(scene).FirstOrDefault(t => t.name == nom)?.gameObject;
        }

        private static string Chemin(Transform t)
        {
            string chemin = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) chemin = p.name + "/" + chemin;
            return chemin;
        }

        private static Vector3 Plat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static float BasDuCorps(GameObject personnage)
        {
            var rendus = personnage.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (rendus.Length == 0) return personnage.transform.position.y;
            float bas = float.MaxValue;
            foreach (var rendu in rendus) bas = Mathf.Min(bas, rendu.bounds.min.y);
            return bas;
        }
    }
}
