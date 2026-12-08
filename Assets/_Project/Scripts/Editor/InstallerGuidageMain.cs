using System.Collections.Generic;
using System.Linq;
using System.Text;
using PremiersGestes.Characters;
using PremiersGestes.Interactions;
using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Hands;

namespace PremiersGestes.EditorTools
{
    /// <summary>
    /// Menu « Premiers Gestes → Installer le guidage dans Main ».
    /// En un clic, installe ou met à jour dans la scène Main : le guide vocal (avec les voix trouvées
    /// dans Audio/Voix), le bilan, le confort (téléportation seulement), les 5 gestes de secours,
    /// la victime couchée sur l'allée, les repères, les points de téléportation, la jauge de RCR,
    /// l'écran du DEA, la chance de survie, les aides, la sirène de fin, le mode Examen,
    /// puis range la scène en groupes clairs.
    /// On peut le relancer sans risque (par exemple quand les voix sont ajoutées) : il ne crée rien en double.
    /// </summary>
    public static partial class InstallerGuidageMain
    {
        private const string CheminPanneauBilan = "Assets/_Project/Prefabs/Interface/PanneauBilan.prefab";
        private const string DossierVoix = "Assets/_Project/Audio/Voix";
        private static readonly string[] NomsVoix =
            { "01_Accueil", "02_Securiser", "03_Verifier", "04_Alerter", "05_RCR", "06_DEA", "07_Fin" };

        // Le panneau de consignes tourne autour du point de départ pour ne plus cacher le panneau d'entraînement
        private const float RotationPanneauConsignes = 50f;

        [MenuItem("Premiers Gestes/Installer le guidage dans Main")]
        private static void Installer()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Message("Arrête d'abord le mode Play, puis relance ce menu.");
                return;
            }
            if (!EditorApplication.isPlaying) AssetDatabase.Refresh(); // Fait voir à Unity les scripts modifiés (sinon le menu tournerait avec l'ancienne version)
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                Message("Unity prépare encore les scripts (rond qui tourne en bas à droite). Attends la fin, puis relance ce menu.");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != "Main")
            {
                Message($"Ouvre la scène Main avant de lancer ce menu (scène ouverte : {scene.name}).");
                return;
            }
            if (Trouver<ScenarioManager>(scene) == null)
            {
                Message("Aucun ScenarioManager dans la scène Main : installation annulée.");
                return;
            }

            var rapport = new StringBuilder();
            Undo.SetCurrentGroupName("Installer le guidage dans Main");
            int groupe = Undo.GetCurrentGroup();

            RetirerSimulateur(scene, rapport);
            InstallerGuideVocal(scene, rapport);
            InstallerBilan(scene, rapport);
            AppliquerConfort(scene, rapport);
            PlacerPanneauConsignes(scene, rapport);
            VerifierMenuPoignet(scene, rapport);
            InstallerGestes(scene, rapport);
            InstallerExperience(scene, rapport);
            InstallerMains(scene, rapport);
            InstallerPocheTelephone(scene, rapport);
            InstallerRelaisAmbulancier(scene, rapport); // Avant la borne : les détours vont jusqu'à sa place à genoux
            InstallerStationDEA(scene, rapport);
            InstallerAccident(scene, rapport);          // Après la borne : l'ambulancier arrive par la rue
            InstallerVueAccident(scene, rapport);       // « Commencer » : le joueur près du portail, face à l'accident
            InstallerGifle(scene, rapport);             // Option pour s'amuser : gifler la victime (bouton de la montre)
            InstallerMontreEtMains(scene, rapport);     // Montre connectée, gestes avec les vraies mains, électrodes bien visibles
            InstallerSolEtVictime(scene, rapport);      // Rester au sol en marchant ; la victime bouge sous le massage
            InstallerFinAmbulance(scene, rapport);      // L'ambulance arrive en roulant et se gare à 5 m, puis l'évacuation (fichier InstallerGuidageMainFin.cs)
            InstallerTeleportationMains(scene, rapport); // Sans manettes : se téléporter en pinçant (même fichier)
            InstallerPorterDEA(scene, rapport);         // Aller chercher le DEA soi-même : poignée verte, cercle vert (même fichier)
            DegagerPanneaux(scene, rapport);            // Plus rien en travers du regard (après la vue : les consignes s'y placent)

            Undo.CollapseUndoOperations(groupe);
            EditorSceneManager.MarkSceneDirty(scene);

            rapport.AppendLine().Append("Dernière étape : enregistre la scène avec Ctrl+S.");
            Debug.Log("[Installation du guidage]\n" + rapport);
            Message(rapport.ToString());
        }

        // --- 1. Guide vocal ---

        private static void InstallerGuideVocal(Scene scene, StringBuilder rapport)
        {
            GuideVocal guide = Trouver<GuideVocal>(scene);
            if (guide == null)
            {
                var objet = new GameObject("GuideVocal");
                SceneManager.MoveGameObjectToScene(objet, scene);
                Undo.RegisterCreatedObjectUndo(objet, "Créer le guide vocal");
                objet.AddComponent<AudioSource>();
                guide = objet.AddComponent<GuideVocal>();
                rapport.AppendLine("- Guide vocal : créé (objet « GuideVocal »).");
            }
            else
            {
                rapport.AppendLine("- Guide vocal : déjà présent.");
            }

            Undo.RecordObject(guide, "Voix du guide");
            System.Array.Resize(ref guide.voixParEtape, NomsVoix.Length);
            int trouvees = 0;
            for (int i = 0; i < NomsVoix.Length; i++)
            {
                AudioClip clip = ChargerVoix(NomsVoix[i]);
                if (clip == null) continue;
                guide.voixParEtape[i] = clip;
                trouvees++;
            }
            EditorUtility.SetDirty(guide);
            rapport.AppendLine($"  Voix trouvées dans {DossierVoix} : {trouvees} / {NomsVoix.Length}.");
        }

        private static AudioClip ChargerVoix(string nom)
        {
            foreach (string extension in new[] { ".wav", ".mp3", ".ogg" })
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{DossierVoix}/{nom}{extension}");
                if (clip != null) return clip;
            }
            return null;
        }

        // --- 2. Bilan ---

        private static void InstallerBilan(Scene scene, StringBuilder rapport)
        {
            BilanController bilan = Trouver<BilanController>(scene);
            if (bilan == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CheminPanneauBilan);
                if (prefab == null)
                {
                    rapport.AppendLine($"- Bilan : prefab introuvable ({CheminPanneauBilan}). Fais un pull de main.");
                    return;
                }

                GameObject panneau = TrouverInstance(scene, prefab);
                if (panneau == null)
                {
                    panneau = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    Undo.RegisterCreatedObjectUndo(panneau, "Créer le panneau de bilan");
                    // Rangé sur le côté : en jeu, il se place tout seul devant le joueur à la fin
                    panneau.transform.position = new Vector3(-3f, 1.5f, 3f);
                }
                bilan = Undo.AddComponent<BilanController>(panneau);
                rapport.AppendLine("- Bilan : panneau ajouté. Il apparaîtra devant le joueur à la fin du scénario.");
            }
            else
            {
                rapport.AppendLine("- Bilan : déjà présent.");
            }

            if (bilan.cameraJoueur == null && Camera.main != null)
            {
                Undo.RecordObject(bilan, "Caméra du bilan");
                bilan.cameraJoueur = Camera.main.transform;
                EditorUtility.SetDirty(bilan);
            }

            // Vidéo du 7 décembre : à 1,5 m et 35° sur le côté, le bilan apparaissait coupé, en haut à gauche.
            // Presque droit devant (10°) et plus près (1,3 m).
            if (!Mathf.Approximately(bilan.distance, 1.3f) || !Mathf.Approximately(bilan.decalageCote, 10f))
            {
                Undo.RecordObject(bilan, "Bilan droit devant");
                bilan.distance = 1.3f;
                bilan.decalageCote = 10f;
                EditorUtility.SetDirty(bilan);
                rapport.AppendLine("- Bilan : apparaît presque droit devant (10°), à 1,3 m.");
            }
        }

        private static GameObject TrouverInstance(Scene scene, GameObject prefab)
        {
            foreach (GameObject racine in scene.GetRootGameObjects())
            {
                if (PrefabUtility.GetCorrespondingObjectFromSource(racine) == prefab) return racine;
            }
            return null;
        }

        // --- 3. Déplacements et confort ---
        // Joystick gauche : marcher (avancer, reculer, pas de côté), à vitesse de marche.
        // Joystick droit : téléportation (pousser vers l'avant) et rotation par crans de 45°.
        // Pas de saut (le bouton A faisait monter le joueur de plus d'un mètre) et pas de gravité :
        // le parc n'a pas de sol solide partout, on reste donc à la hauteur du sol en marchant.

        private const float VitesseMarche = 1.4f;

        private static void AppliquerConfort(Scene scene, StringBuilder rapport)
        {
            int changements = 0;
            foreach (MonoBehaviour composant in TrouverTous<MonoBehaviour>(scene))
            {
                if (composant == null) continue; // Script manquant
                switch (composant.GetType().Name)
                {
                    case "ControllerInputActionManager":
                        bool gauche = composant.gameObject.name.Contains("Left");
                        changements += Regler(composant, "m_SmoothMotionEnabled", gauche); // Gauche = marcher, droite = téléportation
                        changements += Regler(composant, "m_SmoothTurnEnabled", false);   // Rotation par crans
                        break;
                    case "DynamicMoveProvider":
                    case "ContinuousMoveProvider":
                        changements += Regler(composant, "m_UseGravity", false);
                        changements += Regler(composant, "m_EnableFly", false);
                        changements += ReglerNombre(composant, "m_MoveSpeed", VitesseMarche);
                        break;
                    case "GravityProvider":
                        changements += Regler(composant, "m_UseGravity", false);
                        break;
                    case "JumpProvider":
                        if (composant.enabled)
                        {
                            Undo.RecordObject(composant, "Pas de saut");
                            composant.enabled = false;
                            changements++;
                        }
                        break;
                }
            }
            rapport.AppendLine(changements > 0
                ? $"- Déplacements : joystick gauche = marcher ({VitesseMarche} m/s), joystick droit = téléportation et rotation par crans, pas de saut ni de gravité ({changements} réglage(s) modifié(s))."
                : "- Déplacements : déjà réglés (marche au joystick gauche, téléportation au droit, pas de saut).");
        }

        private static int Regler(Object composant, string propriete, bool valeur)
        {
            var objet = new SerializedObject(composant);
            SerializedProperty champ = objet.FindProperty(propriete);
            if (champ == null || champ.boolValue == valeur) return 0;
            champ.boolValue = valeur;
            objet.ApplyModifiedProperties();
            return 1;
        }

        private static int ReglerNombre(Object composant, string propriete, float valeur)
        {
            var objet = new SerializedObject(composant);
            SerializedProperty champ = objet.FindProperty(propriete);
            if (champ == null || Mathf.Approximately(champ.floatValue, valeur)) return 0;
            champ.floatValue = valeur;
            objet.ApplyModifiedProperties();
            return 1;
        }

        // --- 4. Panneau de consignes ---

        private static void PlacerPanneauConsignes(Scene scene, StringBuilder rapport)
        {
            PanneauConsignesController panneau = Trouver<PanneauConsignesController>(scene);
            if (panneau == null)
            {
                rapport.AppendLine("- Panneau de consignes : introuvable.");
                return;
            }

            Transform t = panneau.transform;
            Vector3 angles = t.localEulerAngles;
            if (Mathf.Abs(Mathf.DeltaAngle(angles.y, RotationPanneauConsignes)) < 0.1f)
            {
                rapport.AppendLine("- Panneau de consignes : déjà placé.");
                return;
            }

            Undo.RecordObject(t, "Placer le panneau de consignes");
            t.localEulerAngles = new Vector3(angles.x, RotationPanneauConsignes, angles.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            rapport.AppendLine($"- Panneau de consignes : tourné de {RotationPanneauConsignes}° vers la droite, il ne cache plus le panneau d'entraînement.");
        }

        // --- 5. Menu au poignet (vérification seulement) ---

        private static void VerifierMenuPoignet(Scene scene, StringBuilder rapport)
        {
            WristMenuController menu = MenuPoignet(scene);
            if (menu == null || menu.wristMenu == null)
            {
                rapport.AppendLine("- Menu au poignet : introuvable.");
                return;
            }

            bool boutonRepeter = false;
            foreach (Button bouton in menu.wristMenu.GetComponentsInChildren<Button>(true))
            {
                if (bouton.name == "BoutonRepeter") boutonRepeter = true;
            }
            rapport.AppendLine(boutonRepeter
                ? "- Menu au poignet : OK (ses boutons sont reliés automatiquement par le script)."
                : "- Menu au poignet : bouton « Répéter » absent. Fais un pull de main (PR #39).");
        }

        // --- 6. Les 5 gestes de secours (scripts de la PR nº 41) ---

        private static void InstallerGestes(Scene scene, StringBuilder rapport)
        {
            rapport.AppendLine().AppendLine("Gestes de secours :");
            InstallerZone(scene, rapport);
            Transform victime = InstallerVictime(scene, rapport);
            InstallerTelephone(scene, rapport);
            InstallerDea(scene, victime, rapport);
            CoucherVictime(scene, rapport);
            AnimerTemoins(scene, rapport);
            BrancherVoix911(scene, rapport);
            AlignerParc(scene, rapport);
            PlacerSceneAccident(scene, rapport); // La rue devant le parc : la victime est déplacée sur le passage piéton
            PoserBrasVictime(scene, rapport);
            RendreDEAFixe(scene, rapport);
            PlacerAutourDeLaVictime(scene, rapport);
            AjusterTaillesEtSol(scene, rapport);
            PlacerGestesSurLeCorps(scene, rapport);
            ReglerEmplacementsElectrodes(scene, rapport);
            AjouterReperes(scene, rapport);
        }

        // Électrodes plus faciles à poser : zone un peu plus grande, et l'électrode « s'aimante » déjà quand on l'approche
        // (on voit qu'elle est au bon endroit avant de la lâcher)
        private static void ReglerEmplacementsElectrodes(Scene scene, StringBuilder rapport)
        {
            int regles = 0, aplat = 0;
            GameObject victime = TrouverParNom(scene, "Victime");
            foreach (string nom in new[] { "EmplacementDroite", "EmplacementGauche" })
            {
                GameObject emplacement = TrouverParNom(scene, nom);
                var socle = emplacement != null ? emplacement.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor>() : null;
                var zone = emplacement != null ? emplacement.GetComponent<SphereCollider>() : null;
                if (socle == null || zone == null) continue;

                // L'électrode posée à plat sur la poitrine (vidéo du 7 décembre : elle était posée sur la tranche).
                // Le rond prend l'orientation de son parent (la victime couchée) : son « haut » était parallèle au sol.
                // Une attache dont le haut est la normale de la poitrine (vers le ciel), juste au-dessus de la peau.
                if (victime != null)
                {
                    Transform attache = emplacement.transform.Find("AttacheElectrode");
                    if (attache == null)
                    {
                        attache = new GameObject("AttacheElectrode").transform;
                        Undo.RegisterCreatedObjectUndo(attache.gameObject, "Attache de l'électrode");
                        attache.SetParent(emplacement.transform, false);
                    }
                    Vector3 normale = victime.transform.forward; // Couchée sur le dos : son avant regarde le ciel
                    Vector3 versPieds = Vector3.ProjectOnPlane(-victime.transform.up, normale);
                    if (versPieds.sqrMagnitude < 1e-4f) versPieds = Vector3.ProjectOnPlane(Vector3.forward, normale);
                    Undo.RecordObject(attache, "Électrode à plat");
                    attache.SetPositionAndRotation(emplacement.transform.position + normale * 0.006f, Quaternion.LookRotation(versPieds.normalized, normale));
                    if (socle.attachTransform != attache)
                    {
                        Undo.RecordObject(socle, "Électrode à plat");
                        socle.attachTransform = attache;
                        EditorUtility.SetDirty(socle);
                    }
                    aplat++;
                }
                if (zone.radius >= 0.14f && socle.hoverSocketSnapping) continue;
                Undo.RecordObject(zone, "Zone de l'électrode");
                zone.radius = 0.14f;
                Undo.RecordObject(socle, "Électrode aimantée");
                socle.hoverSocketSnapping = true;
                socle.socketSnappingRadius = 0.12f;
                EditorUtility.SetDirty(socle);
                regles++;
            }
            if (regles > 0) rapport.AppendLine($"- Électrodes : {regles} emplacement(s) agrandi(s) (14 cm), l'électrode s'aimante quand on l'approche.");
            if (aplat > 0) rapport.AppendLine($"- Électrodes : posées à plat sur la poitrine ({aplat} attache(s) tournée(s) comme la peau).");
        }

        // --- 9. Zones des gestes placées sur le squelette de la victime ---

        private static void PlacerGestesSurLeCorps(Scene scene, StringBuilder rapport)
        {
            GameObject victime = TrouverParNom(scene, "Victime");
            GameObject gestes = TrouverParNom(scene, "InteractionsVictime");
            if (victime == null || gestes == null) return;

            Transform hanches = Os(victime, HumanBodyBones.Hips, "Hips");
            Transform poitrine = Os(victime, HumanBodyBones.Chest, "Spine1");
            Transform hautPoitrine = Os(victime, HumanBodyBones.UpperChest, "Spine2");
            Transform cou = Os(victime, HumanBodyBones.Neck, "Neck");
            Transform epauleDroite = Os(victime, HumanBodyBones.RightUpperArm, "RightArm");
            Transform epauleGauche = Os(victime, HumanBodyBones.LeftUpperArm, "LeftArm");
            if (hanches == null || poitrine == null || hautPoitrine == null || cou == null || epauleDroite == null || epauleGauche == null)
            {
                rapport.AppendLine("- Zones sur le corps : squelette de la victime introuvable, positions inchangées.");
                return;
            }

            Vector3 devant = victime.transform.forward;                         // Vers le ciel : elle est couchée sur le dos
            Vector3 versPieds = (hanches.position - cou.position).normalized;   // Le long du corps, vers les pieds

            // La forme réelle du corps : chaque zone est posée sur la peau (pas cachée dans le torse)
            var peau = new List<Vector3>();
            foreach (SkinnedMeshRenderer rendu in victime.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                peau.AddRange(Sommets(rendu));

            int deplacees = 0;
            // Bas du sternum, à la surface de la poitrine : là où on pose les mains pour la RCR
            Vector3 sternum = SurLaPeau(peau, Vector3.Lerp(poitrine.position, hautPoitrine.position, 0.4f) + devant * 0.11f, 0.01f);
            deplacees += PlacerMonde(gestes.transform, "PointCompression", sternum);
            // Épaule droite : là où on tape pour vérifier si la victime réagit
            deplacees += PlacerMonde(gestes.transform, "Epaule", SurLaPeau(peau, epauleDroite.position + devant * 0.06f, 0.02f));
            // Électrode 1 : sous la clavicule droite
            deplacees += PlacerMonde(gestes.transform, "EmplacementDroite",
                SurLaPeau(peau, Vector3.Lerp(hautPoitrine.position, epauleDroite.position, 0.5f) + versPieds * 0.05f + devant * 0.1f, 0.01f));
            // Électrode 2 : côté gauche sous l'aisselle, à la hauteur du bas du sternum (position « antérolatérale »).
            // Sur la peau du torse seulement (les bras un peu écartés ne comptent pas), au bord gauche de la poitrine
            // sans descendre trop bas sur le côté : visible et atteignable depuis le côté droit de la victime.
            Vector3 niveauBasSternum = Vector3.Lerp(poitrine.position, hautPoitrine.position, 0.4f);
            Vector3 versGauche = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(epauleGauche.position - hautPoitrine.position, versPieds), devant).normalized;
            List<Vector3> torse = SommetsDuTorse(victime, Os(victime, HumanBodyBones.Spine, "Spine"), poitrine, hautPoitrine);
            bool surLeTorse = BordDeLaPoitrine(torse, niveauBasSternum, versPieds, versGauche, sternum.y - 0.07f, out Vector3 bord);
            Vector3 aisselle = surLeTorse
                ? SurLaPeau(torse, bord - versGauche * 0.015f, 0.01f, 0.025f) // Un peu vers l'intérieur : sur la peau, pas au ras du bord
                : SurLaPeau(peau, niveauBasSternum + versGauche * 0.12f + devant * 0.1f, 0.01f, 0.03f);
            deplacees += PlacerMonde(gestes.transform, "EmplacementGauche", aisselle);
            if (!surLeTorse) rapport.AppendLine("  Attention : peau du torse introuvable, rond de l'aisselle placé à 12 cm du milieu de la poitrine.");

            rapport.AppendLine(deplacees > 0
                ? $"- Zones sur le corps : {deplacees} placée(s) sur le squelette (poitrine, épaule droite, électrodes)."
                : "- Zones sur le corps : déjà bien placées.");
        }

        // Os du squelette : d'abord par l'avatar Humanoid, sinon par le nom Mixamo (ex. « mixamorig12:Spine1 »)
        private static Transform Os(GameObject modele, HumanBodyBones os, string nomMixamo)
        {
            Animator animateur = modele.GetComponent<Animator>();
            if (animateur != null && animateur.avatar != null && animateur.avatar.isHuman)
            {
                Transform trouve = animateur.GetBoneTransform(os);
                if (trouve != null) return trouve;
            }
            foreach (Transform enfant in modele.GetComponentsInChildren<Transform>(true))
            {
                if (enfant.name == nomMixamo || enfant.name.EndsWith(":" + nomMixamo)) return enfant;
            }
            return null;
        }

        // La peau du torse seulement : les sommets surtout attachés aux os du dos et de la poitrine (pas aux bras ni aux épaules)
        private static List<Vector3> SommetsDuTorse(GameObject victime, params Transform[] osDuTorse)
        {
            var torse = new List<Vector3>();
            var os = new HashSet<Transform>();
            foreach (Transform t in osDuTorse) if (t != null) os.Add(t);
            foreach (SkinnedMeshRenderer rendu in victime.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (rendu.sharedMesh == null) continue;
                BoneWeight[] poids = rendu.sharedMesh.boneWeights;
                Transform[] squelette = rendu.bones;
                var sommets = new List<Vector3>(Sommets(rendu));
                if (poids.Length != sommets.Count) continue;
                for (int i = 0; i < sommets.Count; i++)
                {
                    int principal = poids[i].boneIndex0; // Le poids le plus fort est toujours le premier
                    if (principal >= 0 && principal < squelette.Length && os.Contains(squelette[principal])) torse.Add(sommets[i]);
                }
            }
            return torse;
        }

        // Le bord de la poitrine d'un côté, à une hauteur du corps donnée : le sommet le plus loin sur le côté
        // (dans une bande de 3 cm), mais pas plus bas que « hauteurMin » (on reste visible du dessus)
        private static bool BordDeLaPoitrine(List<Vector3> torse, Vector3 niveau, Vector3 versPieds, Vector3 cote, float hauteurMin, out Vector3 bord)
        {
            bord = niveau;
            float plusLoin = 0f;
            bool trouve = false;
            foreach (Vector3 sommet in torse)
            {
                Vector3 ecart = sommet - niveau;
                if (Mathf.Abs(Vector3.Dot(ecart, versPieds)) > 0.03f || sommet.y < hauteurMin) continue;
                float lateral = Vector3.Dot(ecart, cote);
                if (lateral <= plusLoin) continue;
                plusLoin = lateral;
                bord = sommet;
                trouve = true;
            }
            return trouve;
        }

        // Le point le plus haut de la peau juste au-dessus du point (la victime est couchée sur le dos)
        private static Vector3 SurLaPeau(List<Vector3> peau, Vector3 point, float marge, float rayon = 0.05f)
        {
            float haut = float.NegativeInfinity;
            foreach (Vector3 sommet in peau)
            {
                float dx = sommet.x - point.x, dz = sommet.z - point.z;
                if (dx * dx + dz * dz < rayon * rayon && sommet.y > haut) haut = sommet.y;
            }
            return float.IsNegativeInfinity(haut) ? point : new Vector3(point.x, haut + marge, point.z);
        }

        private static int PlacerMonde(Transform parent, string nom, Vector3 position)
        {
            Transform enfant = parent.Find(nom);
            if (enfant == null || Vector3.Distance(enfant.position, position) < 0.01f) return 0;
            Undo.RecordObject(enfant, "Placer " + nom);
            enfant.position = position;
            return 1;
        }

        // --- 7 bis. Alignement du parc : l'allée du parc à la hauteur du sol du joueur ---

        // Forme 3D du parc (sans collisions) : on mesure sa surface directement sur ses triangles
        private class MaillageParc
        {
            public Vector3[] sommets; // En coordonnées du monde
            public int[] triangles;
            public Bounds limites;
        }

        private static List<MaillageParc> maillagesParc;

        private static void PreparerParc(Scene scene)
        {
            maillagesParc = new List<MaillageParc>();
            GameObject parc = TrouverParNom(scene, "parco con fontana");
            if (parc == null) return;

            foreach (MeshFilter filtre in parc.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh maillage = filtre.sharedMesh;
                if (maillage == null) continue;
                Matrix4x4 versMonde = filtre.transform.localToWorldMatrix;
                Vector3[] locaux = maillage.vertices;
                var monde = new Vector3[locaux.Length];
                for (int i = 0; i < locaux.Length; i++) monde[i] = versMonde.MultiplyPoint3x4(locaux[i]);
                if (monde.Length == 0) continue;
                var limites = new Bounds(monde[0], Vector3.zero);
                foreach (Vector3 point in monde) limites.Encapsulate(point);
                maillagesParc.Add(new MaillageParc { sommets = monde, triangles = maillage.triangles, limites = limites });
            }
        }

        // Hauteur de la plus haute surface plate du parc sous le point (x, z), en dessous de « plafond »
        private static float? HauteurParc(float x, float z, float plafond)
        {
            if (maillagesParc == null) return null;
            float meilleure = float.NegativeInfinity;
            foreach (MaillageParc m in maillagesParc)
            {
                if (x < m.limites.min.x || x > m.limites.max.x || z < m.limites.min.z || z > m.limites.max.z) continue;
                Vector3[] s = m.sommets;
                int[] tri = m.triangles;
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    Vector3 a = s[tri[i]], b = s[tri[i + 1]], c = s[tri[i + 2]];
                    if (x < Mathf.Min(a.x, b.x, c.x) || x > Mathf.Max(a.x, b.x, c.x)) continue;
                    if (z < Mathf.Min(a.z, b.z, c.z) || z > Mathf.Max(a.z, b.z, c.z)) continue;
                    Vector3 normale = Vector3.Cross(b - a, c - a);
                    if (normale.sqrMagnitude < 1e-12f || Mathf.Abs(normale.normalized.y) < 0.7f) continue; // Pas une surface plate

                    float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                    if (Mathf.Abs(d) < 1e-9f) continue;
                    float l1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
                    float l2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
                    float l3 = 1f - l1 - l2;
                    if (l1 < 0f || l2 < 0f || l3 < 0f) continue; // Le point n'est pas au-dessus de ce triangle

                    float y = l1 * a.y + l2 * b.y + l3 * c.y;
                    if (y < plafond && y > meilleure) meilleure = y;
                }
            }
            return float.IsNegativeInfinity(meilleure) ? (float?)null : meilleure;
        }

        private static void AlignerParc(Scene scene, StringBuilder rapport)
        {
            GameObject decor = TrouverParNom(scene, "Decor");
            PreparerParc(scene);
            if (decor == null || maillagesParc.Count == 0)
            {
                rapport.AppendLine("- Parc : modèle « parco con fontana » introuvable, hauteur inchangée.");
                return;
            }

            var origine = Trouver<Unity.XR.CoreUtils.XROrigin>(scene);
            Vector3 depart = origine != null ? origine.transform.position : Vector3.zero;
            float solJoueur = depart.y;

            float? allee = HauteurParc(depart.x, depart.z, solJoueur + 0.5f);
            if (allee == null)
            {
                rapport.AppendLine("- Parc : pas d'allée trouvée sous le point de départ, hauteur inchangée.");
                return;
            }

            float ecart = allee.Value - solJoueur;
            if (Mathf.Abs(ecart) < 0.02f)
            {
                rapport.AppendLine("- Parc : déjà aligné sur le sol du joueur.");
                return;
            }

            Undo.RecordObject(decor.transform, "Aligner le parc");
            decor.transform.position -= new Vector3(0f, ecart, 0f); // Tout le décor bouge ensemble
            Physics.SyncTransforms();
            PreparerParc(scene); // Nouvelle position du parc pour les mesures suivantes
            rapport.AppendLine($"- Parc : {(ecart < 0f ? "remonté" : "descendu")} de {Mathf.Abs(ecart):0.00} m, l'allée est maintenant au niveau du sol du joueur.");
        }

        // --- 7 ter. Témoins et téléphone autour de la victime ---

        // Les témoins regardent la scène depuis le côté gauche de la victime (le joueur arrive à droite),
        // au lieu de rester près de l'entrée où ils cachaient le panneau d'entraînement.
        private static void PlacerAutourDeLaVictime(Scene scene, StringBuilder rapport)
        {
            GameObject victime = TrouverParNom(scene, "Victime");
            if (victime == null) return;
            Transform poitrine = Os(victime, HumanBodyBones.Chest, "Spine1");
            Transform cou = Os(victime, HumanBodyBones.Neck, "Neck");
            Transform hanches = Os(victime, HumanBodyBones.Hips, "Hips");
            if (poitrine == null || cou == null || hanches == null) return;

            Vector3 centre = poitrine.position;
            Vector3 droite = Vector3.ProjectOnPlane(victime.transform.right, Vector3.up).normalized;
            Vector3 versTete = Vector3.ProjectOnPlane(cou.position - hanches.position, Vector3.up).normalized;

            int places = 0;
            places += PlacerEtTourner(scene, "Temoin1", centre - droite * 1.9f + versTete * 0.6f, centre);
            // Côté tête : sur le trottoir (après l'accident, les pieds de la victime sont sur la chaussée)
            places += PlacerEtTourner(scene, "Temoin2", centre - droite * 1.4f + versTete * 1.4f, centre);

            // Le téléphone n'est plus posé au sol : il est dans la poche du joueur (section 12)
            Physics.SyncTransforms();
            rapport.AppendLine(places > 0
                ? "- Témoins placés près de la victime (ils ne cachent plus le panneau d'entraînement)."
                : "- Témoins : déjà bien placés.");
        }

        // Victime couchée sur le dos : les bras le long du corps (au lieu des bras en croix du modèle)
        private static void PoserBrasVictime(Scene scene, StringBuilder rapport)
        {
            GameObject victime = TrouverParNom(scene, "Victime");
            if (victime == null) return;
            Transform cou = Os(victime, HumanBodyBones.Neck, "Neck");
            Transform hanches = Os(victime, HumanBodyBones.Hips, "Hips");
            if (cou == null || hanches == null) return;

            Vector3 versPieds = (hanches.position - cou.position).normalized;
            int poses = PoserBras(victime, HumanBodyBones.RightUpperArm, "RightArm", HumanBodyBones.RightLowerArm, "RightForeArm", versPieds)
                      + PoserBras(victime, HumanBodyBones.LeftUpperArm, "LeftArm", HumanBodyBones.LeftLowerArm, "LeftForeArm", versPieds);
            rapport.AppendLine(poses > 0
                ? "- Victime : bras posés le long du corps (plus de bras en croix)."
                : "- Victime : bras déjà le long du corps.");
        }

        private static int PoserBras(GameObject victime, HumanBodyBones haut, string nomHaut, HumanBodyBones bas, string nomBas, Vector3 versPieds)
        {
            Transform bras = Os(victime, haut, nomHaut);
            Transform avantBras = Os(victime, bas, nomBas);
            if (bras == null || avantBras == null) return 0;

            Vector3 actuel = (avantBras.position - bras.position).normalized;
            Vector3 exterieur = Vector3.ProjectOnPlane(actuel, versPieds);
            if (exterieur.sqrMagnitude < 0.0001f) return 0;
            exterieur.Normalize();

            // Le long du corps, un peu écarté vers l'extérieur, posé vers le sol
            Vector3 cible = (versPieds * 0.92f + exterieur * 0.38f + Vector3.down * 0.05f).normalized;
            if (Vector3.Angle(actuel, cible) < 8f) return 0;

            Undo.RecordObject(bras, "Poser le bras de la victime");
            bras.rotation = Quaternion.FromToRotation(actuel, cible) * bras.rotation;
            PrefabUtility.RecordPrefabInstancePropertyModifications(bras);
            return 1;
        }

        // Le DEA est apporté tout seul à côté de la victime : il ne doit pas être attrapé
        // (sinon le joueur le déplace sans ses électrodes, et Unity le sort de son groupe)
        private static void RendreDEAFixe(Scene scene, StringBuilder rapport)
        {
            GameObject dea = TrouverParNom(scene, "DEA");
            if (dea == null) return;
            var attrape = dea.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (attrape == null) return;
            Undo.DestroyObjectImmediate(attrape);
            rapport.AppendLine("- DEA : il n'est plus attrapable (on attrape les électrodes et le bouton Choc).");
        }

        private static int PlacerEtTourner(Scene scene, string nom, Vector3 position, Vector3 regarde)
        {
            GameObject personne = TrouverParNom(scene, nom);
            if (personne == null) return 0;
            Transform t = personne.transform;
            Vector3 direction = Vector3.ProjectOnPlane(regarde - position, Vector3.up);
            Quaternion rotation = direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction) : t.rotation;
            var cible = new Vector3(position.x, t.position.y, position.z);
            if (Vector3.Distance(t.position, cible) < 0.05f && Quaternion.Angle(t.rotation, rotation) < 2f) return 0;

            Undo.RecordObject(t, "Placer " + nom);
            t.SetPositionAndRotation(cible, rotation);
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            return 1;
        }

        // --- 8. Tailles réelles et sol : victime posée sur le sol, téléphone et DEA à la bonne taille ---

        private const float TailleTelephone = 0.16f; // Un smartphone : environ 16 cm
        private const float TailleDea = 0.30f;       // Un vrai défibrillateur : environ 30 cm

        private static void AjusterTaillesEtSol(Scene scene, StringBuilder rapport)
        {
            Physics.SyncTransforms();

            GameObject victime = TrouverParNom(scene, "Victime");
            if (victime != null)
                rapport.AppendLine(PoserAuSol(victime)
                    ? "- Victime : posée sur le sol (elle n'est plus enterrée)."
                    : "- Victime : déjà sur le sol.");

            int temoinsPoses = 0;
            foreach (string nom in new[] { "Temoin1", "Temoin2" })
            {
                GameObject temoin = TrouverParNom(scene, nom);
                if (temoin != null && PoserAuSol(temoin)) temoinsPoses++;
            }
            if (temoinsPoses > 0) rapport.AppendLine($"- Témoins : {temoinsPoses} reposé(s) sur l'allée.");

            GameObject telephone = TrouverParNom(scene, "Telephone_VR");
            if (telephone != null)
            {
                bool taille = Redimensionner(telephone, TailleTelephone);
                bool sol = PoserAuSol(telephone);
                rapport.AppendLine(taille || sol
                    ? $"- Téléphone : ramené à environ {TailleTelephone * 100f:0} cm et posé sur ce qu'il y a dessous."
                    : "- Téléphone : taille et position déjà bonnes.");
            }

            GameObject dea = TrouverParNom(scene, "DEA");
            if (dea != null)
            {
                bool taille = Redimensionner(dea, TailleDea);
                bool sol = PoserAuSol(dea);
                bool dessus = PlacerSurLeDea(scene, dea);
                rapport.AppendLine(taille || sol || dessus
                    ? $"- DEA : ramené à environ {TailleDea * 100f:0} cm, posé au sol, électrodes et bouton Choc replacés dessus."
                    : "- DEA : taille et position déjà bonnes.");
            }
        }

        // Change l'échelle pour que la plus grande dimension vaille « cible » (sans bouger le centre)
        private static bool Redimensionner(GameObject objet, float cible)
        {
            if (!Limites(objet, out Bounds avant)) return false;
            float taille = Mathf.Max(avant.size.x, avant.size.y, avant.size.z);
            if (taille <= 0f || Mathf.Abs(taille - cible) / cible < 0.2f) return false; // Déjà la bonne taille

            Transform t = objet.transform;
            Undo.RecordObject(t, "Redimensionner " + objet.name);
            t.localScale *= cible / taille;
            if (Limites(objet, out Bounds apres))
            {
                Vector3 decalage = avant.center - apres.center;
                t.position += new Vector3(decalage.x, 0f, decalage.z); // Reste au même endroit
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            Physics.SyncTransforms();
            return true;
        }

        // Pose le point le plus bas de l'objet sur ce qu'il y a juste en dessous (sol, banc, table…)
        private static bool PoserAuSol(GameObject objet)
        {
            if (!Limites(objet, out Bounds limites)) return false;
            float ecart = limites.min.y - HauteurSous(objet, limites);
            if (Mathf.Abs(ecart) < 0.03f) return false; // Déjà posé

            Transform t = objet.transform;
            Undo.RecordObject(t, "Poser " + objet.name);
            t.position -= new Vector3(0f, ecart, 0f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            Physics.SyncTransforms();
            return true;
        }

        // Hauteur de la surface sous l'objet : la plus haute entre la forme du parc et les collisions
        // (sol du joueur, tables…) ; à défaut, le sol du joueur (Y = 0)
        private static float HauteurSous(GameObject objet, Bounds limites)
        {
            float plafond = limites.min.y + 0.3f; // Au-dessus : ce n'est pas une surface sous l'objet
            float? meilleure = HauteurParc(limites.center.x, limites.center.z, plafond);

            var depart = new Vector3(limites.center.x, limites.max.y + 0.05f, limites.center.z);
            RaycastHit[] touches = Physics.RaycastAll(depart, Vector3.down, limites.size.y + 5f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(touches, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit touche in touches)
            {
                Transform t = touche.collider.transform;
                if (t.IsChildOf(objet.transform)) continue;                    // L'objet lui-même
                if (t.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) continue; // Le joueur
                if (touche.point.y > plafond) continue;
                if (meilleure == null || touche.point.y > meilleure.Value) meilleure = touche.point.y;
                break;
            }
            return meilleure ?? 0f;
        }

        // Électrodes, bouton Choc et voyant sur le dessus du DEA
        private static bool PlacerSurLeDea(Scene scene, GameObject dea)
        {
            GameObject pieces = TrouverParNom(scene, "DEAInteractif");
            if (pieces == null || !Limites(dea, out Bounds limites)) return false;

            var cible = new Vector3(limites.center.x, limites.max.y + 0.01f, limites.center.z);
            if (Vector3.Distance(pieces.transform.position, cible) < 0.02f) return false;
            Undo.RecordObject(pieces.transform, "Placer les pièces du DEA");
            pieces.transform.position = cible;
            return true;
        }

        // Boîte englobante précise de la forme visible (sans les repères ni les gestes ajoutés)
        private static bool Limites(GameObject objet, out Bounds limites)
        {
            limites = new Bounds();
            bool trouve = false;
            foreach (Renderer rendu in objet.GetComponentsInChildren<Renderer>(true))
            {
                if (EstAjoute(rendu.transform, objet.transform)) continue;
                foreach (Vector3 point in Sommets(rendu))
                {
                    if (!trouve) { limites = new Bounds(point, Vector3.zero); trouve = true; }
                    else limites.Encapsulate(point);
                }
            }
            return trouve;
        }

        // Ignore ce que l'outil a ajouté dans le modèle : repères, gestes, bulles, écrans et textes
        // (sinon une bulle au-dessus du téléphone le ferait paraître plus grand, et il serait rétréci)
        private static bool EstAjoute(Transform t, Transform racine)
        {
            if (t.GetComponent<TMPro.TMP_Text>() != null) return true;
            for (Transform courant = t; courant != null && courant != racine; courant = courant.parent)
            {
                string nom = courant.name;
                if (nom == "Repere" || nom == "InteractionsVictime" || nom == "DEAInteractif"
                    || nom.StartsWith("Bulle") || nom.StartsWith("Ecran")) return true;
            }
            return false;
        }

        // Sommets en coordonnées du monde (forme réelle, y compris un personnage couché)
        private static IEnumerable<Vector3> Sommets(Renderer rendu)
        {
            var points = new List<Vector3>();
            try
            {
                if (rendu is SkinnedMeshRenderer peau && peau.sharedMesh != null)
                {
                    var maillage = new Mesh();
                    peau.BakeMesh(maillage, true); // Échelle incluse : il reste la position et la rotation
                    Transform t = peau.transform;
                    foreach (Vector3 v in maillage.vertices) points.Add(t.position + t.rotation * v);
                    Object.DestroyImmediate(maillage);
                }
                else if (rendu.TryGetComponent(out MeshFilter filtre) && filtre.sharedMesh != null)
                {
                    Matrix4x4 versMonde = rendu.transform.localToWorldMatrix;
                    foreach (Vector3 v in filtre.sharedMesh.vertices) points.Add(versMonde.MultiplyPoint3x4(v));
                }
            }
            catch (System.Exception)
            {
                points.Clear();
            }

            if (points.Count == 0)
            {
                // Secours : la boîte calculée par Unity (un peu moins précise)
                Bounds b = rendu.bounds;
                points.Add(b.min);
                points.Add(b.max);
            }
            return points;
        }

        // --- 7. Travail d'Ilyas (PR nº 44) : victime couchée, témoins animés, voix du 911 ---

        // Pose de la victime dans la scène d'Ilyas : sur le dos, la tête vers +X
        private static readonly Vector3 PoseCouchee = new Vector3(-90f, 0f, -90f);

        private static void CoucherVictime(Scene scene, StringBuilder rapport)
        {
            GameObject victime = TrouverParNom(scene, "Victime");
            if (victime == null) victime = TrouverParNom(scene, "Ch01_nonPBR");
            if (victime == null)
            {
                rapport.AppendLine("- Victime couchée : modèle introuvable (Victime ou Ch01_nonPBR).");
                return;
            }

            Transform t = victime.transform;
            bool dejaCouchee = Vector3.Angle(t.up, Vector3.up) > 45f;
            if (!dejaCouchee)
            {
                Undo.RecordObject(t, "Coucher la victime");
                t.localEulerAngles = PoseCouchee;
                t.localPosition += new Vector3(0f, 0.14f, 0f); // Ne s'enfonce pas dans le sol
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            }
            Renommer(victime, "Victime");

            // Les gestes deviennent des enfants de la victime : ils la suivent si elle bouge
            GameObject gestes = TrouverParNom(scene, "InteractionsVictime");
            bool dejaAlignes = gestes != null && gestes.transform.parent == t;
            if (gestes != null && !dejaAlignes)
            {
                Transform g = gestes.transform;
                Undo.SetTransformParent(g, t, "Placer les gestes sur la victime");
                Undo.RecordObject(g, "Placer les gestes sur la victime");
                g.localPosition = Vector3.zero;
                g.localRotation = Quaternion.identity;
                Vector3 echelle = t.lossyScale;
                g.localScale = new Vector3(1f / echelle.x, 1f / echelle.y, 1f / echelle.z);

                // Positions dans le repère du corps : X = côté droit, Y = vers la tête, Z = devant (vers le ciel une fois couchée)
                Placer(g, "Epaule", new Vector3(0.18f, 1.42f, 0.05f));
                Placer(g, "PointCompression", new Vector3(0f, 1.25f, 0.13f));
                Placer(g, "EmplacementDroite", new Vector3(0.1f, 1.35f, 0.12f));
                Placer(g, "EmplacementGauche", new Vector3(-0.17f, 1.18f, 0.07f));
                Placer(g, "RCR", Vector3.zero);
            }

            rapport.AppendLine(dejaCouchee && dejaAlignes
                ? "- Victime couchée : déjà fait."
                : "- Victime couchée sur le dos (pose d'Ilyas) ; épaule, poitrine et électrodes placées sur son corps (à ajuster si besoin).");
        }

        private static void Placer(Transform parent, string nom, Vector3 position)
        {
            Transform enfant = parent.Find(nom);
            if (enfant == null) return;
            Undo.RecordObject(enfant, "Placer " + nom);
            enfant.localPosition = position;
            enfant.localRotation = Quaternion.identity;
        }

        private static void AnimerTemoins(Scene scene, StringBuilder rapport)
        {
            var controleur = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Project/Animation/Temoin1.controller");
            if (controleur == null)
            {
                rapport.AppendLine("- Témoins : animation Temoin1 introuvable (Assets/_Project/Animation).");
                return;
            }

            int animes = Animer(scene, "Temoin1", "Ch16_nonPBR", controleur) + Animer(scene, "Temoin2", "Ch42_nonPBR", controleur);
            rapport.AppendLine(animes > 0
                ? $"- Témoins : {animes} animé(s) avec l'animation Idle d'Ilyas (renommés Temoin1 et Temoin2)."
                : "- Témoins : déjà animés.");
        }

        private static int Animer(Scene scene, string nouveauNom, string ancienNom, RuntimeAnimatorController controleur)
        {
            GameObject temoin = TrouverParNom(scene, nouveauNom);
            if (temoin == null) temoin = TrouverParNom(scene, ancienNom);
            if (temoin == null) return 0;
            Renommer(temoin, nouveauNom);

            Animator animateur = temoin.GetComponent<Animator>();
            if (animateur == null || animateur.runtimeAnimatorController == controleur) return 0;
            Undo.RecordObject(animateur, "Animer " + nouveauNom);
            animateur.runtimeAnimatorController = controleur;
            animateur.applyRootMotion = false; // Reste sur place
            PrefabUtility.RecordPrefabInstancePropertyModifications(animateur);
            return 1;
        }

        private static void BrancherVoix911(Scene scene, StringBuilder rapport)
        {
            TelephoneAppel telephone = Trouver<TelephoneAppel>(scene);
            var voix = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Voix911.mp3");
            if (telephone == null || voix == null)
            {
                rapport.AppendLine("- Voix du 911 : téléphone ou fichier Voix911.mp3 introuvable.");
                return;
            }

            bool vide = telephone.repliques == null || telephone.repliques.Length == 0
                        || System.Array.TrueForAll(telephone.repliques, replique => replique == null);
            if (!vide)
            {
                rapport.AppendLine("- Voix du 911 : le téléphone a déjà ses répliques.");
                return;
            }

            Undo.RecordObject(telephone, "Voix du 911");
            telephone.repliques = new[] { voix };
            EditorUtility.SetDirty(telephone);
            rapport.AppendLine("- Voix du 911 : Voix911.mp3 (Ilyas) jouée par le téléphone quand on décroche.");
        }

        private static void Renommer(GameObject objet, string nom)
        {
            if (objet.name == nom) return;
            Undo.RecordObject(objet, "Renommer " + nom);
            objet.name = nom;
            PrefabUtility.RecordPrefabInstancePropertyModifications(objet);
        }

        // Repères visibles : sans eux, le joueur ne voit pas où regarder ou toucher dans le casque
        private static void AjouterReperes(Scene scene, StringBuilder rapport)
        {
            var jaune = new Color(1f, 0.85f, 0.1f);
            var bleu = new Color(0.2f, 0.5f, 1f);
            var rouge = new Color(1f, 0.2f, 0.2f);
            var vert = new Color(0.2f, 0.9f, 0.3f);

            int ajoutes = 0;
            ajoutes += Repere(scene, "Danger_1", "Jaune", jaune, 0.15f);
            ajoutes += Repere(scene, "Danger_2", "Jaune", jaune, 0.15f);
            ajoutes += Repere(scene, "Danger_3", "Jaune", jaune, 0.15f);
            ajoutes += Repere(scene, "Epaule", "Bleu", bleu, 0.08f);
            ajoutes += Repere(scene, "PointCompression", "Rouge", rouge, 0.06f);
            ajoutes += Repere(scene, "EmplacementDroite", "Vert", vert, 0.06f);
            ajoutes += Repere(scene, "EmplacementGauche", "Vert", vert, 0.06f);
            ajoutes += RepereAuDessus(scene, "Telephone_VR", "Bleu", bleu, 0.07f);

            // Couleurs du DEA : bouton Choc rouge, voyant vert
            Colorer(scene, "BoutonChoc", "Rouge", rouge);
            Colorer(scene, "VoyantPret", "Vert", vert);

            rapport.AppendLine(ajoutes > 0
                ? $"- Repères visibles : {ajoutes} ajouté(s) (jaune = danger, bleu = épaule, rouge = poitrine, vert = électrodes)."
                : "- Repères visibles : déjà présents.");
        }

        private static int Repere(Scene scene, string cible, string nomCouleur, Color couleur, float taille)
        {
            GameObject objet = TrouverParNom(scene, cible);
            if (objet == null || objet.transform.Find("Repere") != null) return 0;

            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(sphere.GetComponent<Collider>()); // Visuel seulement : ne gêne pas les interactions
            sphere.name = "Repere";
            Undo.RegisterCreatedObjectUndo(sphere, "Ajouter un repère");
            sphere.transform.SetParent(objet.transform, false);
            sphere.transform.localPosition = Vector3.zero;
            sphere.transform.localScale = Vector3.one * taille;
            sphere.GetComponent<Renderer>().sharedMaterial = MateriauRepere(nomCouleur, couleur);
            return 1;
        }

        // Repère placé au-dessus de la forme visible d'un objet (utile quand son point d'origine est décalé)
        private static int RepereAuDessus(Scene scene, string cible, string nomCouleur, Color couleur, float taille)
        {
            GameObject objet = TrouverParNom(scene, cible);
            if (objet == null || objet.transform.Find("Repere") != null || !Limites(objet, out Bounds limites)) return 0;

            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(sphere.GetComponent<Collider>());
            sphere.name = "Repere";
            Undo.RegisterCreatedObjectUndo(sphere, "Ajouter un repère");
            sphere.transform.position = new Vector3(limites.center.x, limites.max.y + taille, limites.center.z);
            sphere.transform.SetParent(objet.transform, true);
            Vector3 echelle = objet.transform.lossyScale;
            sphere.transform.localScale = new Vector3(taille / echelle.x, taille / echelle.y, taille / echelle.z);
            sphere.GetComponent<Renderer>().sharedMaterial = MateriauRepere(nomCouleur, couleur);
            return 1;
        }

        private static void Colorer(Scene scene, string cible, string nomCouleur, Color couleur)
        {
            GameObject objet = TrouverParNom(scene, cible);
            var rendu = objet != null ? objet.GetComponent<Renderer>() : null;
            if (rendu == null) return;
            Undo.RecordObject(rendu, "Colorer " + cible);
            rendu.sharedMaterial = MateriauRepere(nomCouleur, couleur);
        }

        // Un matériau simple (non éclairé) par couleur, enregistré dans Materials/Reperes
        private static Material MateriauRepere(string nomCouleur, Color couleur)
        {
            const string dossier = "Assets/_Project/Materials/Reperes";
            string chemin = $"{dossier}/Repere_{nomCouleur}.mat";
            var materiau = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (materiau != null) return materiau;

            if (!AssetDatabase.IsValidFolder(dossier))
                AssetDatabase.CreateFolder("Assets/_Project/Materials", "Reperes");
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            materiau = new Material(shader);
            materiau.SetColor("_BaseColor", couleur);
            materiau.color = couleur;
            AssetDatabase.CreateAsset(materiau, chemin);
            return materiau;
        }

        // Sécuriser la zone : 3 dangers à regarder autour du point de départ
        private static void InstallerZone(Scene scene, StringBuilder rapport)
        {
            if (Trouver<VerifierZone>(scene) != null)
            {
                rapport.AppendLine("- Sécuriser la zone : déjà présent.");
                return;
            }

            GameObject zone = CreerObjet("VerifierZone", null, Vector3.zero);
            var verifier = zone.AddComponent<VerifierZone>();
            verifier.pointsARegarder = new[]
            {
                CreerObjet("Danger_1", zone.transform, new Vector3(-3f, 1f, 2f)).transform,
                CreerObjet("Danger_2", zone.transform, new Vector3(3f, 1f, 2f)).transform,
                CreerObjet("Danger_3", zone.transform, new Vector3(0f, 1f, -3f)).transform,
            };
            rapport.AppendLine("- Sécuriser la zone : ajouté (3 points Danger_1 à 3, à déplacer sur de vrais dangers).");
        }

        // Vérifier la victime, RCR et emplacements des électrodes : tout est regroupé dans « InteractionsVictime »
        private static Transform InstallerVictime(Scene scene, StringBuilder rapport)
        {
            GameObject existant = TrouverParNom(scene, "InteractionsVictime");
            if (existant != null)
            {
                rapport.AppendLine("- Victime (épaule, RCR, emplacements) : déjà présent.");
                return existant.transform;
            }

            Transform modele = TrouverParNom(scene, "Victime")?.transform ?? TrouverParNom(scene, "Ch01_nonPBR")?.transform;
            Vector3 position = modele != null ? modele.position : new Vector3(-2f, 0f, 2f);
            GameObject racine = CreerObjet("InteractionsVictime", null, position);
            Transform t = racine.transform;

            // Épaule : toucher pour vérifier si la victime réagit
            GameObject epaule = CreerObjet("Epaule", t, new Vector3(0.2f, 0.2f, 0.45f));
            epaule.AddComponent<SphereCollider>().radius = 0.12f;
            epaule.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>();
            var valider = epaule.AddComponent<ValiderEtapeInteraction>();
            valider.etape = ScenarioStepId.CheckVictim;

            // RCR : point de compression au centre de la poitrine, et compteur relié aux manettes
            GameObject point = CreerObjet("PointCompression", t, new Vector3(0f, 0.25f, 0.2f));
            var compteur = CreerObjet("RCR", t, Vector3.zero).AddComponent<CompteurCompressions>();
            compteur.pointCompression = point.transform;
            compteur.mainGauche = TrouverParNom(scene, "Left Controller")?.transform;
            compteur.mainDroite = TrouverParNom(scene, "Right Controller")?.transform;

            // Emplacements des électrodes : sous la clavicule droite, et côté gauche sous l'aisselle
            CreerEmplacement("EmplacementDroite", t, new Vector3(0.12f, 0.25f, 0.35f));
            CreerEmplacement("EmplacementGauche", t, new Vector3(-0.15f, 0.22f, 0.1f));

            rapport.AppendLine(modele != null
                ? $"- Victime : épaule, RCR et emplacements ajoutés autour de « {modele.name} ». Ajuste « InteractionsVictime » quand elle sera couchée."
                : "- Victime : modèle introuvable, gestes placés à un endroit provisoire (objet « InteractionsVictime »).");
            if (compteur.mainGauche == null || compteur.mainDroite == null)
                rapport.AppendLine("  Attention : manettes introuvables, relie « Main Gauche / Main Droite » du RCR à la main.");
            return t;
        }

        private static void CreerEmplacement(string nom, Transform parent, Vector3 position)
        {
            GameObject emplacement = CreerObjet(nom, parent, position);
            var zone = emplacement.AddComponent<SphereCollider>();
            zone.isTrigger = true;
            zone.radius = 0.1f;
            emplacement.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor>();
        }

        // Alerter : prendre le téléphone déclenche l'appel au 911
        private static void InstallerTelephone(Scene scene, StringBuilder rapport)
        {
            if (Trouver<TelephoneAppel>(scene) != null)
            {
                rapport.AppendLine("- Téléphone : déjà présent.");
                return;
            }

            GameObject telephone = TrouverParNom(scene, "Telephone_VR");
            if (telephone == null)
            {
                rapport.AppendLine("- Téléphone : « Telephone_VR » introuvable dans la scène.");
                return;
            }

            Undo.AddComponent<TelephoneAppel>(telephone); // Ajoute aussi XR Grab Interactable et Rigidbody
            var corps = telephone.GetComponent<Rigidbody>();
            if (corps != null)
            {
                corps.useGravity = false;   // Reste où on le lâche, ne tombe pas à travers le décor
                corps.isKinematic = true;
            }
            rapport.AppendLine("- Téléphone : on peut le prendre, l'appel au 911 démarre.");
        }

        // DEA : 2 électrodes à poser, analyse, puis bouton Choc
        private static void InstallerDea(Scene scene, Transform victime, StringBuilder rapport)
        {
            if (Trouver<DeaController>(scene) != null)
            {
                rapport.AppendLine("- DEA : déjà présent.");
                return;
            }

            GameObject modele = TrouverParNom(scene, "DEA");
            Vector3 position = modele != null ? modele.transform.position + new Vector3(0f, 0.15f, 0f) : new Vector3(-1.5f, 0.3f, 2f);
            GameObject racine = CreerObjet("DEAInteractif", null, position);
            Transform t = racine.transform;

            CreerCube("Electrode_1", t, new Vector3(-0.06f, 0f, 0f), new Vector3(0.08f, 0.01f, 0.12f), true);
            CreerCube("Electrode_2", t, new Vector3(0.06f, 0f, 0f), new Vector3(0.08f, 0.01f, 0.12f), true);
            GameObject bouton = CreerCube("BoutonChoc", t, new Vector3(0f, 0f, 0.12f), new Vector3(0.05f, 0.03f, 0.05f), false);
            GameObject voyant = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            voyant.name = "VoyantPret";
            voyant.transform.SetParent(t, false);
            voyant.transform.localPosition = new Vector3(0f, 0.03f, -0.1f);
            voyant.transform.localScale = Vector3.one * 0.03f;
            Object.DestroyImmediate(voyant.GetComponent<Collider>());
            voyant.SetActive(false);

            var son = racine.AddComponent<AudioSource>();
            son.playOnAwake = false;
            son.spatialBlend = 1f;

            var dea = racine.AddComponent<DeaController>();
            dea.boutonChoc = bouton.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>();
            dea.voyantPret = voyant;
            dea.hautParleur = son;
            if (victime != null)
            {
                dea.emplacements = new[]
                {
                    victime.Find("EmplacementDroite")?.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor>(),
                    victime.Find("EmplacementGauche")?.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor>(),
                };
            }

            rapport.AppendLine(modele != null
                ? "- DEA : 2 électrodes, bouton Choc et voyant ajoutés sur le DEA (objet « DEAInteractif »)."
                : "- DEA : modèle « DEA » introuvable, placé à un endroit provisoire (objet « DEAInteractif »).");
        }

        private static GameObject CreerCube(string nom, Transform parent, Vector3 position, Vector3 taille, bool attrapable)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = nom;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = position;
            cube.transform.localScale = taille;
            if (attrapable)
            {
                cube.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
                var corps = cube.GetComponent<Rigidbody>();
                if (corps != null)
                {
                    corps.useGravity = false;
                    corps.isKinematic = true;
                }
            }
            else
            {
                cube.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>();
            }
            return cube;
        }

        private static GameObject CreerObjet(string nom, Transform parent, Vector3 position)
        {
            var objet = new GameObject(nom);
            if (parent == null)
            {
                SceneManager.MoveGameObjectToScene(objet, SceneManager.GetActiveScene());
                Undo.RegisterCreatedObjectUndo(objet, "Créer " + nom);
                objet.transform.position = position;
            }
            else
            {
                objet.transform.SetParent(parent, false);
                objet.transform.localPosition = position;
            }
            return objet;
        }

        private static GameObject TrouverParNom(Scene scene, string nom)
        {
            foreach (GameObject racine in scene.GetRootGameObjects())
            {
                foreach (Transform enfant in racine.GetComponentsInChildren<Transform>(true))
                {
                    if (enfant.name == nom) return enfant.gameObject;
                }
            }
            return null;
        }

        // --- 0. Simulateur XR : il ne doit pas être dans la scène ---

        // Le simulateur sert à tester au clavier. Placé dans la scène, il prend la place du vrai casque
        // dans le build : la vue ne suit plus la tête et les manettes ne répondent plus.
        // Dans l'éditeur, Unity l'ajoute déjà tout seul (réglage XR Device Simulator : « éditeur seulement »).
        private static void RetirerSimulateur(Scene scene, StringBuilder rapport)
        {
            int retires = 0;
            foreach (GameObject racine in scene.GetRootGameObjects())
            {
                bool simulateur = racine.name.Contains("Simulator");
                if (!simulateur)
                {
                    foreach (MonoBehaviour composant in racine.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (composant == null) continue;
                        string type = composant.GetType().Name;
                        if (type == "XRInteractionSimulator" || type == "XRDeviceSimulator") { simulateur = true; break; }
                    }
                }
                if (!simulateur) continue;
                Undo.DestroyObjectImmediate(racine);
                retires++;
            }
            rapport.AppendLine(retires > 0
                ? "- Simulateur XR retiré de la scène : le casque suivra la tête et les manettes (il reste actif dans l'éditeur)."
                : "- Simulateur XR : absent de la scène (correct).");
        }

        // --- 10. Expérience : téléportation, affichages, systèmes de jeu, mode Examen, rangement ---

        private static void InstallerExperience(Scene scene, StringBuilder rapport)
        {
            rapport.AppendLine().AppendLine("Expérience :");
            AgrandirZones(scene, rapport);
            Transform positionDEA = CreerPointsTeleportation(scene, rapport);
            CreerAffichages(scene, rapport);
            InstallerSystemes(scene, positionDEA, rapport);
            InstallerPersonnages(scene, positionDEA, rapport);
            CreerSousTitresTelephone(scene, rapport);
            CreerEcranMontre(scene, rapport);
            AjouterBoutonExamen(scene, rapport);
            AjouterBoutonGifles(scene, rapport);
            NommerApplication(rapport);
            RangerScene(scene, rapport);
        }

        // Des zones un peu plus grandes : avec de vraies mains, les cibles trop petites sont frustrantes
        private static void AgrandirZones(Scene scene, StringBuilder rapport)
        {
            RegleRayon(scene, "Epaule", 0.18f);
            RegleRayon(scene, "EmplacementDroite", 0.14f);
            RegleRayon(scene, "EmplacementGauche", 0.14f);

            CompteurCompressions compteur = Trouver<CompteurCompressions>(scene);
            if (compteur != null)
            {
                Undo.RecordObject(compteur, "Zone de RCR");
                compteur.rayon = 0.25f;
                compteur.hauteurMax = 0.5f;
                compteur.profondeurSousPoint = 0.3f;
                EditorUtility.SetDirty(compteur);
            }
            rapport.AppendLine("- Zones à toucher agrandies (épaule, électrodes, poitrine).");
        }

        private static void RegleRayon(Scene scene, string nom, float rayon)
        {
            GameObject objet = TrouverParNom(scene, nom);
            var zone = objet != null ? objet.GetComponent<SphereCollider>() : null;
            if (zone == null || Mathf.Approximately(zone.radius, rayon)) return;
            Undo.RecordObject(zone, "Agrandir " + nom);
            zone.radius = rayon;
        }

        // Point de téléportation à genoux à côté de la victime, et emplacement où le DEA sera apporté
        private static Transform CreerPointsTeleportation(Scene scene, StringBuilder rapport)
        {
            GameObject victime = TrouverParNom(scene, "Victime");
            GameObject point = TrouverParNom(scene, "PointCompression");
            if (victime == null || point == null || !Limites(victime, out Bounds corps))
            {
                rapport.AppendLine("- Points de téléportation : victime introuvable.");
                return null;
            }

            float sol = corps.min.y;
            Vector3 droite = Vector3.ProjectOnPlane(victime.transform.right, Vector3.up).normalized; // Côté droit de la victime

            GameObject racine = TrouverParNom(scene, "PointsTeleportation");
            if (racine == null) racine = CreerObjet("PointsTeleportation", null, Vector3.zero);

            // À genoux sur le côté droit, face à la poitrine
            Transform ancre = racine.transform.Find("PresDeLaVictime");
            if (ancre == null) ancre = CreerAncre(scene, "PresDeLaVictime", racine.transform);
            Vector3 positionAncre = point.transform.position + droite * 0.6f;
            positionAncre.y = sol;
            Undo.RecordObject(ancre, "Placer le point de téléportation");
            ancre.SetPositionAndRotation(positionAncre, Quaternion.LookRotation(-droite));

            // Le DEA sera posé du même côté, vers la tête
            Transform epaule = Os(victime, HumanBodyBones.RightUpperArm, "RightArm");
            Transform cou = Os(victime, HumanBodyBones.Neck, "Neck");
            Transform hanches = Os(victime, HumanBodyBones.Hips, "Hips");
            Vector3 versTete = cou != null && hanches != null ? (cou.position - hanches.position).normalized : victime.transform.up;
            Vector3 positionDEA = (epaule != null ? epaule.position : point.transform.position) + versTete * 0.3f + droite * 0.45f;
            positionDEA.y = sol;

            GameObject cible = TrouverParNom(scene, "PositionDEA");
            if (cible == null) cible = CreerObjet("PositionDEA", null, positionDEA);
            Undo.RecordObject(cible.transform, "Placer la position du DEA");
            cible.transform.position = positionDEA;

            rapport.AppendLine("- Point de téléportation « Près de la victime » (disque bleu) : on arrive à genoux, face à sa poitrine.");
            return cible.transform;
        }

        private static Transform CreerAncre(Scene scene, string nom, Transform parent)
        {
            GameObject disque = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disque.name = nom;
            Undo.RegisterCreatedObjectUndo(disque, "Créer " + nom);
            disque.transform.SetParent(parent, false);
            disque.transform.localScale = new Vector3(0.7f, 0.005f, 0.7f);
            Object.DestroyImmediate(disque.GetComponent<Collider>());
            disque.AddComponent<BoxCollider>();
            disque.GetComponent<Renderer>().sharedMaterial = MateriauRepere("Cyan", new Color(0.2f, 0.8f, 1f));

            var ancre = disque.AddComponent<UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationAnchor>();
            ancre.matchOrientation = UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.MatchOrientation.TargetUpAndForward;

            // Même calque d'interaction que le sol de téléportation existant (« Teleport »)
            var sol = Trouver<UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea>(scene);
            if (sol != null) ancre.interactionLayers = sol.interactionLayers;
            return disque.transform;
        }

        // Le texte et la jauge de la RCR au-dessus de la victime, l'écran du DEA
        private static void CreerAffichages(Scene scene, StringBuilder rapport)
        {
            CompteurCompressions compteur = Trouver<CompteurCompressions>(scene);
            GameObject point = TrouverParNom(scene, "PointCompression");
            if (compteur != null && point != null)
            {
                GameObject panneau = TrouverParNom(scene, "PanneauRCR");
                if (panneau == null) panneau = CreerObjet("PanneauRCR", null, Vector3.zero);
                Undo.RecordObject(panneau.transform, "Placer le panneau de RCR");
                // De l'autre côté de la victime, assez bas et assez près pour rester dans la vue quand on regarde
                // ses mains (vidéo du 7 décembre : à 0,9 m et 0,8 m plus haut, il sortait du champ pendant le massage).
                // Décalé vers les pieds : il ne cache pas le visage de la victime.
                GameObject ancre = TrouverParNom(scene, "PresDeLaVictime");
                Vector3 versJoueur = ancre != null ? Vector3.ProjectOnPlane(ancre.transform.position - point.transform.position, Vector3.up) : Vector3.zero;
                Vector3 versPieds = Vector3.zero;
                GameObject victimeRCR = TrouverParNom(scene, "Victime");
                Animator corpsVictime = victimeRCR != null ? victimeRCR.GetComponentInChildren<Animator>(true) : null;
                Transform teteVictime = corpsVictime != null && corpsVictime.isHuman ? corpsVictime.GetBoneTransform(HumanBodyBones.Head) : null;
                if (teteVictime != null) versPieds = Vector3.ProjectOnPlane(point.transform.position - teteVictime.position, Vector3.up);
                if (versPieds.sqrMagnitude > 0.0001f && versJoueur.sqrMagnitude > 0.0001f)
                    versPieds = Vector3.ProjectOnPlane(versPieds, versJoueur.normalized); // Le long du corps seulement
                panneau.transform.position = versJoueur.sqrMagnitude > 0.0001f
                    ? point.transform.position - versJoueur.normalized * 0.55f + Vector3.up * 0.4f
                      + (versPieds.sqrMagnitude > 0.0001f ? versPieds.normalized * 0.3f : Vector3.zero)
                    : point.transform.position + Vector3.up * 0.55f;
                Ajouter<FaceAuJoueur>(panneau);
                var jauge = Ajouter<JaugeRCR>(panneau);
                jauge.compteur = compteur;

                TMPro.TMP_Text texte = CreerTexte(panneau.transform, "TexteRCR", new Vector2(0.5f, 0.2f), 1.5f);
                Undo.RecordObject(compteur, "Texte de la RCR");
                compteur.affichage = texte;
                EditorUtility.SetDirty(compteur);
            }

            DeaController dea = Trouver<DeaController>(scene);
            if (dea != null)
            {
                Transform ecran = dea.transform.Find("EcranDEA");
                TMPro.TMP_Text texte = ecran != null
                    ? ecran.GetComponent<TMPro.TMP_Text>()
                    : CreerTexte(dea.transform, "EcranDEA", new Vector2(0.32f, 0.12f), 0.6f);
                if (ecran == null)
                {
                    texte.transform.localPosition = new Vector3(0f, 0.16f, 0f);
                    texte.gameObject.AddComponent<FaceAuJoueur>();
                }
                Undo.RecordObject(dea, "Écran du DEA");
                dea.ecran = texte;
                EditorUtility.SetDirty(dea);
            }
            rapport.AppendLine("- Jauge et compteur de RCR de l'autre côté de la victime (0,4 m au-dessus de la poitrine, visibles en regardant ses mains), écran du DEA qui donne ses instructions.");
        }

        private static TMPro.TMP_Text CreerTexte(Transform parent, string nom, Vector2 taille, float policeMax)
        {
            Transform existant = parent.Find(nom);
            if (existant != null && existant.GetComponent<TMPro.TMP_Text>() != null) return existant.GetComponent<TMPro.TMP_Text>();

            var objet = new GameObject(nom);
            Undo.RegisterCreatedObjectUndo(objet, "Créer " + nom);
            objet.transform.SetParent(parent, false);
            var texte = objet.AddComponent<TMPro.TextMeshPro>();
            texte.rectTransform.sizeDelta = taille;
            texte.alignment = TMPro.TextAlignmentOptions.Center;
            texte.enableAutoSizing = true;
            texte.fontSizeMin = 0.05f;
            texte.fontSizeMax = policeMax;
            texte.color = new Color(1f, 0.85f, 0.2f); // Jaune vif : lisible sur l'allée claire comme sur l'herbe
            texte.text = "";
            return texte;
        }

        // Les systèmes de jeu : chance de survie, retours, aides, sirène, DEA apporté, remise à zéro
        private static void InstallerSystemes(Scene scene, Transform positionDEA, StringBuilder rapport)
        {
            GameObject systemes = TrouverParNom(scene, "SystemesJeu");
            if (systemes == null) systemes = CreerObjet("SystemesJeu", null, Vector3.zero);
            Ajouter<ChanceSurvie>(systemes);
            Ajouter<RetourEtape>(systemes);

            // Sirène : un objet à part, car il se déplace (l'ambulance qui approche)
            Transform sirene = systemes.transform.Find("SireneAmbulance");
            GameObject objetSirene = sirene != null ? sirene.gameObject : CreerObjet("SireneAmbulance", systemes.transform, Vector3.zero);
            Ajouter<AudioSource>(objetSirene);
            Ajouter<FinScenario>(objetSirene);

            // Aide visuelle : les repères de chaque étape
            var guide = Ajouter<GuideVisuel>(systemes);
            Undo.RecordObject(guide, "Repères par étape");
            guide.reperesParEtape = new[]
            {
                Groupe(scene, ScenarioStepId.SecureArea, "Danger_1", "Danger_2", "Danger_3"),
                Groupe(scene, ScenarioStepId.CheckVictim, "Epaule"),
                Groupe(scene, ScenarioStepId.CallForHelp, "Telephone_VR"),
                Groupe(scene, ScenarioStepId.Cpr, "PointCompression"),
                Groupe(scene, ScenarioStepId.Aed, "EmplacementDroite", "EmplacementGauche"),
            };
            EditorUtility.SetDirty(guide);

            // Le DEA est apporté à côté de la victime au début de l'étape DEA
            GameObject modeleDEA = TrouverParNom(scene, "DEA");
            GameObject piecesDEA = TrouverParNom(scene, "DEAInteractif");
            var apporter = Ajouter<ApporterDEA>(systemes);
            Undo.RecordObject(apporter, "DEA apporté");
            apporter.modeleDEA = modeleDEA != null ? modeleDEA.transform : null;
            apporter.piecesDEA = piecesDEA != null ? piecesDEA.transform : null;
            apporter.positionCible = positionDEA;
            EditorUtility.SetDirty(apporter);

            // Voix enregistrées par l'équipe (si elles sont déposées dans Audio/Voix) : répartiteur et DEA
            BrancherVoixEnregistrees(scene, rapport);

            // Remise à zéro des objets déplacés par le joueur
            Reinitialisable(scene, "Electrode_1", ScenarioStepId.Aed);
            Reinitialisable(scene, "Electrode_2", ScenarioStepId.Aed);
            Reinitialisable(scene, "DEA", ScenarioStepId.Welcome);
            Reinitialisable(scene, "DEAInteractif", ScenarioStepId.Welcome);

            rapport.AppendLine("- Chance de survie, son et vibration à chaque étape réussie, aide automatique après 20 s, sirène de fin.");
            rapport.AppendLine("- Le DEA est apporté à côté de la victime ; électrodes et DEA reviennent à leur place à l'accueil.");
        }

        // Repartiteur_01.wav, Repartiteur_02.wav… remplacent Voix911.mp3 ; DEA_Analyse et DEA_Choc donnent la voix du DEA
        private static void BrancherVoixEnregistrees(Scene scene, StringBuilder rapport)
        {
            var repliques = new List<AudioClip>();
            for (int i = 1; i <= 9; i++)
            {
                AudioClip clip = ChargerVoix($"Repartiteur_{i:00}");
                if (clip != null) repliques.Add(clip);
            }
            TelephoneAppel telephone = Trouver<TelephoneAppel>(scene);
            if (telephone != null && repliques.Count > 0)
            {
                Undo.RecordObject(telephone, "Répliques du répartiteur");
                telephone.repliques = repliques.ToArray();
                EditorUtility.SetDirty(telephone);
                rapport.AppendLine($"- Répartiteur du 911 : {repliques.Count} réplique(s) enregistrée(s) branchée(s).");
            }

            DeaController dea = Trouver<DeaController>(scene);
            AudioClip analyse = ChargerVoix("DEA_Analyse");
            AudioClip choc = ChargerVoix("DEA_Choc");
            if (dea != null && (analyse != null || choc != null))
            {
                Undo.RecordObject(dea, "Voix du DEA");
                if (analyse != null) dea.annonceAnalyse = analyse;
                if (choc != null) dea.annonceChoc = choc;
                EditorUtility.SetDirty(dea);
                rapport.AppendLine("- Voix du DEA enregistrée branchée.");
            }
        }

        // --- 11. Repris de la copie : ambulancier, passant qui va chercher le DEA, sous-titres, montre ---

        private static void InstallerPersonnages(Scene scene, Transform positionDEA, StringBuilder rapport)
        {
            GameObject victime = TrouverParNom(scene, "Victime");
            GameObject systemes = TrouverParNom(scene, "SystemesJeu");
            if (victime == null || systemes == null) return;
            Transform poitrine = Os(victime, HumanBodyBones.Chest, "Spine1");
            Transform cou = Os(victime, HumanBodyBones.Neck, "Neck");
            Transform hanches = Os(victime, HumanBodyBones.Hips, "Hips");
            if (poitrine == null || cou == null || hanches == null) return;

            Vector3 centre = poitrine.position;
            Vector3 droite = Vector3.ProjectOnPlane(victime.transform.right, Vector3.up).normalized;
            Vector3 versTete = Vector3.ProjectOnPlane(cou.position - hanches.position, Vector3.up).normalized;
            GameObject pointPoitrine = TrouverParNom(scene, "PointCompression");
            Transform regarde = pointPoitrine != null ? pointPoitrine.transform : poitrine;

            // L'ambulancier : le personnage en tenue médicale (ancien Temoin1), caché jusqu'à la fin
            GameObject soignant = TrouverParNom(scene, "Ambulancier");
            if (soignant == null) soignant = TrouverParNom(scene, "Temoin1");
            if (soignant != null)
            {
                Renommer(soignant, "Ambulancier");
                var marcheSoignant = Ajouter<ProceduralWalker>(soignant);
                SousTitres bulleSoignant = CreerBulle(soignant.transform, "BulleAmbulancier", "Ambulancier");

                var origine = Trouver<Unity.XR.CoreUtils.XROrigin>(scene);
                Vector3 departJoueur = origine != null ? origine.transform.position : Vector3.zero;
                Vector3 avant = origine != null ? Vector3.ProjectOnPlane(origine.transform.forward, Vector3.up).normalized : Vector3.forward;
                Transform depart = Point(scene, "DepartAmbulancier", departJoueur + avant * 13f, centre);
                Transform arrivee = Point(scene, "ArriveeAmbulancier", centre + versTete * 0.9f - droite * 0.75f, centre);

                Transform existant = systemes.transform.Find("Ambulance");
                GameObject objet = existant != null ? existant.gameObject : CreerObjet("Ambulance", systemes.transform, Vector3.zero);
                var ambulancier = Ajouter<Ambulancier>(objet);
                Undo.RecordObject(ambulancier, "Ambulancier");
                ambulancier.personnage = marcheSoignant;
                ambulancier.bulle = bulleSoignant;
                ambulancier.pointDepart = depart;
                ambulancier.pointArrivee = arrivee;
                ambulancier.regarde = regarde;
                EditorUtility.SetDirty(ambulancier);
                rapport.AppendLine("- Ambulancier : il arrive à pied depuis l'entrée du parc à la fin et prend le relais.");
            }

            // Le passant (Temoin2) : on le vise et on appuie, il va chercher le DEA
            GameObject temoin = TrouverParNom(scene, "Temoin2");
            ApporterDEA apporter = Trouver<ApporterDEA>(scene);
            GameObject modeleDEA = TrouverParNom(scene, "DEA");
            if (temoin != null && apporter != null && modeleDEA != null && positionDEA != null && Limites(modeleDEA, out Bounds formeDEA))
            {
                var marchePassant = Ajouter<ProceduralWalker>(temoin);
                SousTitres bullePassant = CreerBulle(temoin.transform, "BullePassant", "Passant");

                var zone = temoin.GetComponent<BoxCollider>();
                if (zone == null) zone = Undo.AddComponent<BoxCollider>(temoin);
                zone.center = new Vector3(0f, 0.9f, 0f);
                zone.size = new Vector3(0.6f, 1.8f, 0.4f);
                Ajouter<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>(temoin);
                var designer = Ajouter<DesignerPassant>(temoin);

                Transform borne = Point(scene, "BorneDEA", formeDEA.center, centre);
                Transform depot = Point(scene, "DepotDEA", positionDEA.position + droite * 0.55f + versTete * 0.25f, centre);

                Transform existant = systemes.transform.Find("Passant");
                GameObject objet = existant != null ? existant.gameObject : CreerObjet("Passant", systemes.transform, Vector3.zero);
                var passant = Ajouter<PassantDEA>(objet);
                Undo.RecordObject(passant, "Passant");
                passant.personnage = marchePassant;
                passant.bulle = bullePassant;
                passant.dea = apporter;
                passant.borne = borne;
                passant.pointDepot = depot;
                passant.regarde = regarde;
                EditorUtility.SetDirty(passant);

                Undo.RecordObject(designer, "Désigner le passant");
                designer.passant = passant;
                EditorUtility.SetDirty(designer);

                Undo.RecordObject(apporter, "DEA apporté par le passant");
                apporter.apporterAutomatiquement = false; // C'est le passant qui l'apporte
                EditorUtility.SetDirty(apporter);
                rapport.AppendLine("- Passant : on le vise et on appuie, il va chercher le DEA et le pose à côté de la victime.");
            }
        }

        // Un point de repère du scénario (au sol), tourné vers « regarde »
        private static Transform Point(Scene scene, string nom, Vector3 position, Vector3 regarde)
        {
            GameObject racine = TrouverParNom(scene, "PointsScenario");
            if (racine == null) racine = CreerObjet("PointsScenario", null, Vector3.zero);
            Transform existant = racine.transform.Find(nom);
            GameObject point = existant != null ? existant.gameObject : CreerObjet(nom, racine.transform, Vector3.zero);

            float sol = HauteurParc(position.x, position.z, position.y + 1f) ?? 0f;
            var surLeSol = new Vector3(position.x, sol, position.z);
            Vector3 direction = Vector3.ProjectOnPlane(regarde - surLeSol, Vector3.up);
            Undo.RecordObject(point.transform, "Placer " + nom);
            point.transform.SetPositionAndRotation(surLeSol,
                direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction) : Quaternion.identity);
            return point.transform;
        }

        // Bulle de dialogue au-dessus d'un personnage
        private static SousTitres CreerBulle(Transform personnage, string nom, string quiParle)
        {
            Transform existant = personnage.Find(nom);
            GameObject bulle = existant != null ? existant.gameObject : null;
            if (bulle == null)
            {
                bulle = new GameObject(nom);
                Undo.RegisterCreatedObjectUndo(bulle, "Créer " + nom);
                bulle.transform.SetParent(personnage, false);
                bulle.transform.localPosition = new Vector3(0f, 2.05f, 0f);
                bulle.AddComponent<FaceAuJoueur>();
                CreerTexte(bulle.transform, "Texte", new Vector2(1.3f, 0.45f), 1.2f);
            }
            var sousTitres = Ajouter<SousTitres>(bulle);
            Undo.RecordObject(sousTitres, "Bulle " + nom);
            sousTitres.texte = bulle.GetComponentInChildren<TMPro.TMP_Text>(true);
            sousTitres.personnage = quiParle;
            EditorUtility.SetDirty(sousTitres);
            return sousTitres;
        }

        // Sous-titres du répartiteur au-dessus du téléphone (ils suivent le téléphone quand on le tient)
        private static void CreerSousTitresTelephone(Scene scene, StringBuilder rapport)
        {
            TelephoneAppel telephone = Trouver<TelephoneAppel>(scene);
            if (telephone == null || !Limites(telephone.gameObject, out Bounds forme)) return;

            Transform existant = telephone.transform.Find("BulleTelephone");
            GameObject bulle = existant != null ? existant.gameObject : null;
            if (bulle == null)
            {
                bulle = new GameObject("BulleTelephone");
                Undo.RegisterCreatedObjectUndo(bulle, "Créer la bulle du téléphone");
                bulle.transform.position = new Vector3(forme.center.x, forme.max.y + 0.25f, forme.center.z);
                bulle.transform.SetParent(telephone.transform, true);
                Vector3 echelle = telephone.transform.lossyScale;
                bulle.transform.localScale = new Vector3(1f / echelle.x, 1f / echelle.y, 1f / echelle.z);
                var face = bulle.AddComponent<FaceAuJoueur>();
                face.horizontalSeulement = false;
                CreerTexte(bulle.transform, "Texte", new Vector2(0.55f, 0.18f), 0.5f);
            }
            var sousTitres = Ajouter<SousTitres>(bulle);
            Undo.RecordObject(sousTitres, "Sous-titres du 911");
            sousTitres.texte = bulle.GetComponentInChildren<TMPro.TMP_Text>(true);
            sousTitres.personnage = "911";
            EditorUtility.SetDirty(sousTitres);

            Undo.RecordObject(telephone, "Sous-titres du 911");
            telephone.sousTitres = sousTitres;
            EditorUtility.SetDirty(telephone);
            rapport.AppendLine("- Sous-titres du 911 au-dessus du téléphone (le dialogue s'affiche même sans voix enregistrée).");
            FondEtTexteSurTout(bulle, sousTitres.texte, rapport);
        }

        private const string DossierMateriauxInterface = "Assets/_Project/Materials/Interface";

        // Vidéo du 7 décembre : les sous-titres jaunes, sans fond, étaient barrés par la ligne de la route.
        // Un fond sombre semi-transparent derrière eux, et le texte comme le fond dessinés par-dessus le décor.
        private static void FondEtTexteSurTout(GameObject bulle, TMPro.TMP_Text texte, StringBuilder rapport)
        {
            if (bulle == null || texte == null) return;
            if (!AssetDatabase.IsValidFolder(DossierMateriauxInterface))
                AssetDatabase.CreateFolder("Assets/_Project/Materials", "Interface");

            string cheminFond = DossierMateriauxInterface + "/FondSousTitres.mat";
            Material fond = AssetDatabase.LoadAssetAtPath<Material>(cheminFond);
            Shader shaderFond = Shader.Find("PremiersGestes/FondSurTout");
            if (fond == null && shaderFond != null)
            {
                fond = new Material(shaderFond);
                fond.SetColor("_Color", new Color(0.05f, 0.06f, 0.08f, 0.78f));
                AssetDatabase.CreateAsset(fond, cheminFond);
            }
            if (fond == null)
            {
                rapport.AppendLine("- ATTENTION : shader « PremiersGestes/FondSurTout » introuvable (Assets/_Project/Shaders) : sous-titres du 911 sans fond.");
                return;
            }

            var cadre = Ajouter<FondTexte>(bulle);
            Undo.RecordObject(cadre, "Fond des sous-titres");
            cadre.texte = texte;
            cadre.materiau = fond;
            EditorUtility.SetDirty(cadre);

            Shader surTout = Shader.Find("TextMeshPro/Distance Field Overlay");
            if (surTout != null && texte.font != null && texte.font.material != null)
            {
                string cheminTexte = DossierMateriauxInterface + "/TexteSousTitresSurTout.mat";
                Material materiauTexte = AssetDatabase.LoadAssetAtPath<Material>(cheminTexte);
                if (materiauTexte == null)
                {
                    materiauTexte = new Material(texte.font.material) { shader = surTout };
                    AssetDatabase.CreateAsset(materiauTexte, cheminTexte);
                }
                if (texte.fontSharedMaterial != materiauTexte)
                {
                    Undo.RecordObject(texte, "Texte par-dessus le décor");
                    texte.fontSharedMaterial = materiauTexte;
                    EditorUtility.SetDirty(texte);
                }
            }
            rapport.AppendLine("- Sous-titres du 911 : fond sombre, dessinés par-dessus le décor, 0,25 m sous le centre du regard.");
        }

        // Petit écran de montre sur le poignet gauche : étape et chance de survie d'un coup d'œil
        private static void CreerEcranMontre(Scene scene, StringBuilder rapport)
        {
            WristMenuController menu = MenuPoignet(scene);
            if (menu == null || menu.wristMenu == null || menu.wristMenu.transform.parent == null) return;
            Transform manette = menu.wristMenu.transform.parent;
            if (manette.Find("EcranMontre") != null) return;

            TMPro.TMP_Text ecran = CreerTexte(manette, "EcranMontre", new Vector2(0.11f, 0.05f), 0.35f);
            ecran.transform.localPosition = new Vector3(0f, 0.035f, -0.09f);
            var face = ecran.gameObject.AddComponent<FaceAuJoueur>();
            face.horizontalSeulement = false;
            rapport.AppendLine("- Montre : petit écran sur le poignet gauche (étape et chance de survie).");
        }

        private static ReperesEtape Groupe(Scene scene, ScenarioStepId etape, params string[] noms)
        {
            var reperes = new List<GameObject>();
            foreach (string nom in noms)
            {
                GameObject objet = TrouverParNom(scene, nom);
                Transform repere = objet != null ? objet.transform.Find("Repere") : null;
                if (repere != null) reperes.Add(repere.gameObject);
            }
            return new ReperesEtape { etape = etape, reperes = reperes.ToArray() };
        }

        private static void Reinitialisable(Scene scene, string nom, ScenarioStepId etape)
        {
            GameObject objet = TrouverParNom(scene, nom);
            if (objet == null) return;
            var reinitialisable = Ajouter<ObjetReinitialisable>(objet);
            Undo.RecordObject(reinitialisable, "Remise à zéro " + nom);
            reinitialisable.etapeLiee = etape;
            EditorUtility.SetDirty(reinitialisable);
        }

        // Bouton « Mode Examen » dans le menu au poignet, à la place de « Recommencer » (caché à l'accueil)
        private static void AjouterBoutonExamen(Scene scene, StringBuilder rapport)
        {
            WristMenuController menu = MenuPoignet(scene);
            if (menu == null || menu.wristMenu == null) return;

            Button commencer = null, recommencer = null, examen = null;
            foreach (Button bouton in menu.wristMenu.GetComponentsInChildren<Button>(true))
            {
                if (bouton.name == "BoutonCommencer") commencer = bouton;
                if (bouton.name == "BoutonRecommencer") recommencer = bouton;
                if (bouton.name == "BoutonExamen") examen = bouton;
            }
            if (examen != null)
            {
                rapport.AppendLine("- Mode Examen : bouton déjà présent dans le menu au poignet.");
                return;
            }
            if (commencer == null) return;

            GameObject copie = Object.Instantiate(commencer.gameObject, commencer.transform.parent);
            copie.name = "BoutonExamen";
            Undo.RegisterCreatedObjectUndo(copie, "Bouton Mode Examen");
            var position = copie.GetComponent<RectTransform>();
            if (recommencer != null) position.anchoredPosition = recommencer.GetComponent<RectTransform>().anchoredPosition;
            else position.anchoredPosition += new Vector2(0f, -50f);

            TMPro.TMP_Text etiquette = copie.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (etiquette != null) etiquette.text = "MODE EXAMEN";
            var image = copie.GetComponent<Image>();
            if (image != null) image.color = new Color(0.85f, 0.45f, 0.1f);
            rapport.AppendLine("- Mode Examen : bouton ajouté dans le menu au poignet (à côté de COMMENCER).");
        }

        // Bouton « GIFLES : OUI / NON » (option pour s'amuser) : à droite de « Répéter la consigne », sur la même ligne
        private static void AjouterBoutonGifles(Scene scene, StringBuilder rapport)
        {
            WristMenuController menu = MenuPoignet(scene);
            if (menu == null || menu.wristMenu == null) return;

            Button repeter = null, gifles = null;
            foreach (Button bouton in menu.wristMenu.GetComponentsInChildren<Button>(true))
            {
                if (bouton.name == "BoutonRepeter") repeter = bouton;
                if (bouton.name == "BoutonGifles") gifles = bouton;
            }
            if (repeter == null) return;

            bool nouveau = gifles == null;
            if (nouveau)
            {
                GameObject copie = Object.Instantiate(repeter.gameObject, repeter.transform.parent);
                copie.name = "BoutonGifles";
                Undo.RegisterCreatedObjectUndo(copie, "Bouton Gifles");
                gifles = copie.GetComponent<Button>();
            }

            // Deux demi-boutons sur la ligne de « Répéter la consigne »
            var placeRepeter = repeter.GetComponent<RectTransform>();
            var placeGifles = gifles.GetComponent<RectTransform>();
            float y = placeRepeter.anchoredPosition.y;
            float largeur = 174f, ecart = 93f;
            Undo.RecordObject(placeRepeter, "Bouton Répéter à gauche");
            placeRepeter.anchoredPosition = new Vector2(-ecart, y);
            placeRepeter.sizeDelta = new Vector2(largeur, placeRepeter.sizeDelta.y);
            PrefabUtility.RecordPrefabInstancePropertyModifications(placeRepeter);
            Undo.RecordObject(placeGifles, "Bouton Gifles à droite");
            placeGifles.anchoredPosition = new Vector2(ecart, y);
            placeGifles.sizeDelta = new Vector2(largeur, placeRepeter.sizeDelta.y);

            foreach (Button bouton in new[] { repeter, gifles })
            {
                TMPro.TMP_Text etiquette = bouton.GetComponentInChildren<TMPro.TMP_Text>(true);
                if (etiquette == null) continue;
                Undo.RecordObject(etiquette, "Texte du bouton");
                if (!etiquette.enableAutoSizing)
                {
                    etiquette.fontSizeMax = etiquette.fontSize;
                    etiquette.fontSizeMin = etiquette.fontSize * 0.5f;
                    etiquette.enableAutoSizing = true; // Demi-bouton : le texte se réduit s'il est trop long
                }
                if (bouton == gifles) etiquette.text = "GIFLES : NON"; // Le menu l'adapte ensuite à l'option choisie
                PrefabUtility.RecordPrefabInstancePropertyModifications(etiquette);
            }
            var fond = gifles.GetComponent<Image>();
            if (fond != null)
            {
                Undo.RecordObject(fond, "Couleur du bouton Gifles");
                fond.color = new Color(0.38f, 0.4f, 0.45f);
            }
            rapport.AppendLine(nouveau
                ? "- Option « Gifles » : bouton GIFLES : OUI / NON ajouté dans le menu de la montre (à droite de « Répéter la consigne »)."
                : "- Option « Gifles » : bouton déjà présent dans le menu de la montre.");
        }

        private static void NommerApplication(StringBuilder rapport)
        {
            if (PlayerSettings.productName == "Premiers Gestes") return;
            PlayerSettings.productName = "Premiers Gestes";
            AssetDatabase.SaveAssets();
            rapport.AppendLine("- Nom de l'application : « Premiers Gestes ».");
        }

        // La scène rangée en groupes clairs, pour l'équipe et pour la professeure
        private static void RangerScene(Scene scene, StringBuilder rapport)
        {
            var groupes = new (string nom, string[] objets)[]
            {
                ("Joueur", new[] { "XR Origin (XR Rig)", "XR Interaction Manager", "EventSystem" }),
                ("Scenario", new[] { "ScenarioManager", "GuideVocal", "SystemesJeu" }),
                ("Interface", new[] { "PanneauConsignes", "PanneauBilan", "PanneauRCR" }),
                ("Gestes", new[] { "VerifierZone", "DEAInteractif", "PointsTeleportation", "PositionDEA", "PointsScenario" }),
                ("Environnement", new[] { "Directional Light", "Decor", "SolProvisoire", "ZoneEntrainement" }),
            };

            int ranges = 0;
            foreach (var (nom, objets) in groupes)
            {
                GameObject groupe = null;
                foreach (GameObject racine in scene.GetRootGameObjects())
                {
                    if (racine.name == nom) groupe = racine;
                }

                foreach (string nomObjet in objets)
                {
                    foreach (GameObject racine in scene.GetRootGameObjects())
                    {
                        if (racine.name != nomObjet) continue;
                        if (groupe == null) groupe = CreerObjet(nom, null, Vector3.zero);
                        Undo.SetTransformParent(racine.transform, groupe.transform, "Ranger " + nomObjet);
                        ranges++;
                        break;
                    }
                }
            }
            rapport.AppendLine(ranges > 0
                ? $"- Scène rangée : {ranges} objet(s) dans les groupes Joueur, Scenario, Interface, Gestes et Environnement."
                : "- Scène : déjà rangée.");
        }

        // --- 11. Mains réalistes pour la RCR ---

        private const string DossierMains = "Assets/ThirdParty/Models/Mains";
        private const string CheminPeau = "Assets/_Project/Materials/Mains/PeauMains.mat";
        private const string ConsigneRCR =
            "Pose tes deux mains l'une sur l'autre au centre de la poitrine, doigts croisés, bras tendus. " +
            "Appuie fort et vite. Astuce : pose tes manettes pour le faire avec tes vraies mains.";

        // Deux façons de faire la RCR avec des mains :
        // - manettes en main : deux mains croisées apparaissent sur la poitrine à la place des manettes (MainsRCR) ;
        // - manettes posées : le Quest suit les vraies mains du joueur, affichées avec le même modèle.
        private static void InstallerMains(Scene scene, StringBuilder rapport)
        {
            rapport.AppendLine().AppendLine("Mains :");
            ActiverSuiviDesMains(rapport);

            var gauche = AssetDatabase.LoadAssetAtPath<GameObject>(DossierMains + "/LeftHand.fbx");
            var droite = AssetDatabase.LoadAssetAtPath<GameObject>(DossierMains + "/RightHand.fbx");
            if (gauche == null || droite == null)
            {
                rapport.AppendLine($"- Modèles de mains introuvables dans {DossierMains} : mains non installées.");
                return;
            }
            Material peau = MateriauPeau();

            // Vraies mains suivies par le casque : sous Camera Offset, comme les manettes
            var origine = Trouver<Unity.XR.CoreUtils.XROrigin>(scene);
            Transform decalage = origine != null && origine.CameraFloorOffsetObject != null ? origine.CameraFloorOffsetObject.transform : null;
            var suivies = new List<XRHandTrackingEvents>();
            if (decalage != null)
            {
                suivies.Add(InstallerMainSuivie(decalage, "Main gauche (suivi)", gauche, Handedness.Left, peau, rapport));
                suivies.Add(InstallerMainSuivie(decalage, "Main droite (suivi)", droite, Handedness.Right, peau, rapport));
            }
            else
            {
                rapport.AppendLine("- Camera Offset introuvable : vraies mains non installées.");
            }

            CompteurCompressions compteur = Trouver<CompteurCompressions>(scene);
            if (compteur != null)
            {
                Undo.RecordObject(compteur, "Mains de la RCR");
                compteur.mainsSuivies = suivies.ToArray();
                EditorUtility.SetDirty(compteur);
            }

            // Mains croisées sur la poitrine quand on joue avec les manettes
            GameObject systemes = TrouverParNom(scene, "SystemesJeu");
            if (systemes == null) systemes = CreerObjet("SystemesJeu", null, Vector3.zero);
            Transform existant = systemes.transform.Find("MainsRCR");
            GameObject objet = existant != null ? existant.gameObject : CreerObjet("MainsRCR", systemes.transform, Vector3.zero);
            var mains = Ajouter<MainsRCR>(objet);
            Undo.RecordObject(mains, "Mains croisées");
            mains.compteur = compteur;
            mains.mainDuDessous = ModeleMain(objet.transform, "MainDuDessous", droite, peau);
            mains.mainDuDessus = ModeleMain(objet.transform, "MainDuDessus", gauche, peau);
            mains.avantBrasDessous = AvantBras(objet.transform, "AvantBrasDessous", peau);
            mains.avantBrasDessus = AvantBras(objet.transform, "AvantBrasDessus", peau);
            mains.tete =origine != null && origine.Camera != null ? origine.Camera.transform : null;
            var visuels = new List<GameObject>();
            foreach (string nom in new[] { "Left Controller Visual", "Right Controller Visual" })
            {
                GameObject visuel = TrouverParNom(scene, nom);
                if (visuel != null) visuels.Add(visuel);
            }
            mains.visuelsManettes = visuels.ToArray();
            EditorUtility.SetDirty(mains);
            foreach (Renderer rendu in objet.GetComponentsInChildren<Renderer>(true))
            {
                Undo.RecordObject(rendu, "Mains cachées");
                rendu.enabled = false; // Elles n'apparaissent que pendant la RCR
            }
            rapport.AppendLine($"- Mains croisées sur la poitrine pendant la RCR, avec leurs avant-bras et les manches du joueur (à la place des manettes, {visuels.Count} modèle(s) de manette caché(s) à ce moment).");

            // La consigne de la RCR explique le geste des deux mains
            var panneau = Trouver<PanneauConsignesController>(scene);
            int rcr = (int)ScenarioStepId.Cpr;
            if (panneau != null && panneau.consignesParEtape != null && panneau.consignesParEtape.Length > rcr
                && panneau.consignesParEtape[rcr] != ConsigneRCR)
            {
                Undo.RecordObject(panneau, "Consigne de la RCR");
                panneau.consignesParEtape[rcr] = ConsigneRCR;
                EditorUtility.SetDirty(panneau);
                rapport.AppendLine("- Consigne de la RCR : les deux mains l'une sur l'autre, doigts croisés.");
            }
        }

        // Le suivi des mains du Quest (OpenXR « Hand Tracking Subsystem ») : il ajoute aussi la permission dans le build
        private static void ActiverSuiviDesMains(StringBuilder rapport)
        {
            int activees = 0;
            foreach (BuildTargetGroup groupe in new[] { BuildTargetGroup.Android, BuildTargetGroup.Standalone })
            {
                var reglages = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(groupe);
                var suivi = reglages != null ? reglages.GetFeature<UnityEngine.XR.Hands.OpenXR.HandTracking>() : null;
                if (suivi == null || suivi.enabled) continue;
                suivi.enabled = true;
                EditorUtility.SetDirty(suivi);
                EditorUtility.SetDirty(reglages);
                activees++;
            }
            if (activees > 0) AssetDatabase.SaveAssets();
            rapport.AppendLine(activees > 0
                ? "- Suivi des mains du Quest activé (OpenXR : Hand Tracking Subsystem)."
                : "- Suivi des mains du Quest : déjà activé.");
        }

        private static Material MateriauPeau()
        {
            var peau = AssetDatabase.LoadAssetAtPath<Material>(CheminPeau);
            if (peau != null) return peau;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            peau = new Material(shader) { name = "PeauMains" };
            var couleur = new Color(0.86f, 0.65f, 0.53f);
            if (peau.HasProperty("_BaseColor")) peau.SetColor("_BaseColor", couleur);
            if (peau.HasProperty("_Color")) peau.SetColor("_Color", couleur);
            if (peau.HasProperty("_Smoothness")) peau.SetFloat("_Smoothness", 0.38f);
            if (peau.HasProperty("_Metallic")) peau.SetFloat("_Metallic", 0f);

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(CheminPeau));
            AssetDatabase.CreateAsset(peau, CheminPeau);
            AssetDatabase.SaveAssets();
            return peau;
        }

        // Une vraie main : le modèle suit les articulations données par le casque (XR Hands)
        private static XRHandTrackingEvents InstallerMainSuivie(Transform decalage, string nom, GameObject modele, Handedness cote, Material peau, StringBuilder rapport)
        {
            Transform racine = decalage.Find(nom);
            GameObject objet = racine != null ? racine.gameObject : CreerObjet(nom, decalage, Vector3.zero);
            objet.transform.localPosition = Vector3.zero;
            objet.transform.localRotation = Quaternion.identity;
            Transform modeleMain = ModeleMain(objet.transform, "Modele", modele, peau);

            var evenements = Ajouter<XRHandTrackingEvents>(objet);
            Undo.RecordObject(evenements, "Suivi de la main");
            evenements.handedness = cote;
            evenements.updateType = XRHandTrackingEvents.UpdateTypes.BeforeRender;
            EditorUtility.SetDirty(evenements);

            var pilote = Ajouter<XRHandSkeletonDriver>(objet);
            Undo.RecordObject(pilote, "Os de la main");
            pilote.handTrackingEvents = evenements;
            pilote.rootTransform = OsMain(modeleMain, "Wrist");
            var manquants = new List<string>();
            // Ajouté par le code, le composant n'a pas encore de liste d'articulations (null) : on la crée
            if (pilote.jointTransformReferences == null)
                pilote.jointTransformReferences = new List<JointToTransformReference>();
            if (pilote.rootTransform != null)
            {
                pilote.FindJointsFromRoot(manquants);
                pilote.InitializeFromSerializedReferences();
            }
            EditorUtility.SetDirty(pilote);

            var affichage = Ajouter<XRHandMeshController>(objet);
            Undo.RecordObject(affichage, "Affichage de la main");
            affichage.handTrackingEvents = evenements;
            affichage.handMeshRenderer = modeleMain.GetComponentInChildren<SkinnedMeshRenderer>(true);
            affichage.showMeshWhenTrackingIsAcquired = true;
            affichage.hideMeshWhenTrackingIsLost = true;
            EditorUtility.SetDirty(affichage);
            if (affichage.handMeshRenderer != null)
            {
                Undo.RecordObject(affichage.handMeshRenderer, "Main cachée");
                affichage.handMeshRenderer.enabled = false; // Visible seulement quand le casque voit la main
            }

            int os = pilote.jointTransformReferences.Count;
            rapport.AppendLine(manquants.Count == 0 && pilote.rootTransform != null
                ? $"- {nom} : prête ({os} articulations suivies)."
                : $"- {nom} : {os} articulations, manquantes : {(pilote.rootTransform == null ? "poignet" : string.Join(", ", manquants))}.");
            return evenements;
        }

        // Le modèle de main (LeftHand.fbx ou RightHand.fbx), à la peau couleur chair
        private static Transform ModeleMain(Transform parent, string nom, GameObject modele, Material peau)
        {
            Transform t = parent.Find(nom);
            if (t == null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(modele, parent);
                Undo.RegisterCreatedObjectUndo(instance, "Créer " + nom);
                instance.name = nom;
                t = instance.transform;
            }
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            foreach (SkinnedMeshRenderer rendu in t.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Undo.RecordObject(rendu, "Peau de la main");
                rendu.sharedMaterial = peau;
                rendu.updateWhenOffscreen = true;
                rendu.shadowCastingMode = ShadowCastingMode.Off;
                EditorUtility.SetDirty(rendu);
            }
            return t;
        }

        // Un avant-bras simple : la peau au-dessus du poignet (cylindre « Bras » et boule « Poignet »),
        // puis la manche du joueur jusqu'à l'épaule (cylindre « Manche ») : on dirait un vrai bras, pas un long tuyau.
        // MainsRCR le place à chaque image, du poignet vers l'épaule du joueur.
        private static Transform AvantBras(Transform parent, string nom, Material peau)
        {
            Transform bras = parent.Find(nom);
            if (bras == null)
            {
                var objet = new GameObject(nom);
                Undo.RegisterCreatedObjectUndo(objet, "Créer " + nom);
                objet.transform.SetParent(parent, false);
                bras = objet.transform;
            }
            MorceauDeBras(bras, "Bras", PrimitiveType.Cylinder, peau);
            MorceauDeBras(bras, "Poignet", PrimitiveType.Sphere, peau);
            MorceauDeBras(bras, "Manche", PrimitiveType.Cylinder, MateriauManche());
            return bras;
        }

        private const string CheminManche = "Assets/_Project/Materials/Mains/MancheJoueur.mat";

        // Tissu bleu marine, mat : la manche d'un pull
        private static Material MateriauManche()
        {
            var manche = AssetDatabase.LoadAssetAtPath<Material>(CheminManche);
            if (manche != null) return manche;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            manche = new Material(shader) { name = "MancheJoueur" };
            var couleur = new Color(0.13f, 0.18f, 0.30f);
            if (manche.HasProperty("_BaseColor")) manche.SetColor("_BaseColor", couleur);
            if (manche.HasProperty("_Color")) manche.SetColor("_Color", couleur);
            if (manche.HasProperty("_Smoothness")) manche.SetFloat("_Smoothness", 0.12f);
            if (manche.HasProperty("_Metallic")) manche.SetFloat("_Metallic", 0f);

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(CheminManche));
            AssetDatabase.CreateAsset(manche, CheminManche);
            AssetDatabase.SaveAssets();
            return manche;
        }

        private static void MorceauDeBras(Transform bras, string nom, PrimitiveType forme, Material peau)
        {
            Transform morceau = bras.Find(nom);
            if (morceau == null)
            {
                GameObject objet = GameObject.CreatePrimitive(forme);
                Undo.RegisterCreatedObjectUndo(objet, "Créer " + nom);
                objet.name = nom;
                objet.transform.SetParent(bras, false);
                morceau = objet.transform;
            }
            foreach (Collider collision in morceau.GetComponents<Collider>())
                Undo.DestroyObjectImmediate(collision); // Purement visuel : rien ne doit le toucher ni le viser
            var rendu = morceau.GetComponent<MeshRenderer>();
            if (rendu == null) return;
            Undo.RecordObject(rendu, "Peau du bras");
            rendu.sharedMaterial = peau;
            rendu.enabled = false; // Comme les mains : visible seulement pendant la RCR (MainsRCR l'affiche)
            rendu.shadowCastingMode = ShadowCastingMode.Off;
            EditorUtility.SetDirty(rendu);
        }

        private static Transform OsMain(Transform racine, string fin)
        {
            foreach (Transform t in racine.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith(fin)) return t;
            }
            return null;
        }

        // --- 12. Le téléphone dans la poche du joueur ---

        private const string ConsigneAlerter =
            "Regarde ta montre et touche le bouton vert APPELER LE 911, puis écoute le répartiteur. " +
            "Fais apporter le DEA : envoie un passant (vise-le et appuie sur la gâchette, ou montre-le du doigt et pince), " +
            "ou va le prendre toi-même dans la borne verte, sous la flèche verte (poignée verte), et pose-le dans le cercle vert, à côté de la victime.";

        // Le joueur a son téléphone sur lui, comme dans la vraie vie : il le sort de sa poche pour appeler le 911
        private static void InstallerPocheTelephone(Scene scene, StringBuilder rapport)
        {
            TelephoneAppel appel = Trouver<TelephoneAppel>(scene);
            if (appel == null)
            {
                rapport.AppendLine("- Téléphone dans la poche : téléphone introuvable.");
                return;
            }

            var poche = Ajouter<TelephonePoche>(appel.gameObject);
            Undo.RecordObject(poche, "Téléphone dans la poche");
            var origine = Trouver<Unity.XR.CoreUtils.XROrigin>(scene);
            poche.origine = origine != null ? origine.transform : null;
            poche.tete = origine != null && origine.Camera != null ? origine.Camera.transform : null;
            // Ancienne poche de pantalon (trop loin des yeux) → poche de poitrine. Des réglages faits à la main sont gardés.
            if (Mathf.Approximately(poche.ecartCote, 0.2f) && Mathf.Approximately(poche.versAvant, 0.05f))
            {
                poche.ecartCote = 0.12f;
                poche.versAvant = 0.14f;
                poche.sousLesYeux = 0.32f;
            }
            EditorUtility.SetDirty(poche);

            // Il ne tombe pas et reste où la poche le met
            var corps = appel.GetComponent<Rigidbody>();
            if (corps != null && (!corps.isKinematic || corps.useGravity))
            {
                Undo.RecordObject(corps, "Téléphone sans gravité");
                corps.isKinematic = true;
                corps.useGravity = false;
            }

            // Plus de remise au sol près de la victime : c'est la poche qui le range
            var remise = appel.GetComponent<ObjetReinitialisable>();
            if (remise != null) Undo.DestroyObjectImmediate(remise);

            var panneau = Trouver<PanneauConsignesController>(scene);
            int alerter = (int)ScenarioStepId.CallForHelp;
            if (panneau != null && panneau.consignesParEtape != null && panneau.consignesParEtape.Length > alerter
                && panneau.consignesParEtape[alerter] != ConsigneAlerter)
            {
                Undo.RecordObject(panneau, "Consigne Alerter");
                panneau.consignesParEtape[alerter] = ConsigneAlerter;
                EditorUtility.SetDirty(panneau);
            }
            rapport.AppendLine("- Téléphone dans la montre : bouton vert APPELER LE 911 à l'étape Alerter (F9 dans Unity) ; le téléphone de poche reste caché.");
        }

        // --- 16. Des panneaux dégagés : aucun en travers du regard ---

        private const float HauteurConsignes = 1.75f; // Milieu du panneau de consignes, au-dessus du trottoir
        private const float DistanceConsignesDuMur = 1.6f; // Sur le trottoir, loin du mur du parc (à 0,6 m, il collait au mur)

        private static void DegagerPanneaux(Scene scene, StringBuilder rapport)
        {
            var origine = Trouver<Unity.XR.CoreUtils.XROrigin>(scene);
            if (origine == null) return;
            Vector3 depart = origine.transform.position;
            Vector3 avant = Vector3.ProjectOnPlane(origine.transform.forward, Vector3.up).normalized;
            Vector3 droite = Vector3.Cross(Vector3.up, avant);
            Vector3 yeux = depart + Vector3.up * 1.6f;
            var faits = new List<string>();

            // Zone d'entraînement : bien sur le côté gauche de l'allée (à 45°), tournée vers le joueur.
            // Son fond gris (SupportEntrainement, 2,5 m de large) la suit : resté seul au milieu, il bouchait la vue.
            GameObject entrainement = TrouverParNom(scene, "CanvasEntrainement");
            if (entrainement != null)
            {
                Transform t = entrainement.transform;
                Vector3 place = depart + avant * 2.9f - droite * 2.9f;
                place.y = t.position.y;
                Vector3 regard = Vector3.ProjectOnPlane(place - yeux, Vector3.up); // Un canvas se lit en regardant dans le sens de son axe Z
                Quaternion rotation = Quaternion.LookRotation(regard.normalized);
                if (Vector3.Distance(t.position, place) > 0.05f || Quaternion.Angle(t.rotation, rotation) > 1f)
                {
                    Undo.RecordObject(t, "Panneau d'entraînement sur le côté");
                    t.SetPositionAndRotation(place, rotation);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                    faits.Add("panneau d'entraînement à 45° sur la gauche");
                }
                Transform fond = t.parent != null ? t.parent.Find("SupportEntrainement") : null;
                if (fond != null)
                {
                    Vector3 placeFond = place + rotation * new Vector3(0f, 0f, 0.15f); // Juste derrière le texte, comme dans le prefab
                    if (Vector3.Distance(fond.position, placeFond) > 0.02f || Quaternion.Angle(fond.rotation, rotation) > 1f)
                    {
                        Undo.RecordObject(fond, "Fond du panneau d'entraînement");
                        fond.SetPositionAndRotation(placeFond, rotation);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(fond);
                        faits.Add("son fond gris le suit (il n'est plus au milieu de l'allée)");
                    }
                }
            }

            // Consignes : cachées à l'accueil (le panneau d'entraînement dit déjà quoi faire) ;
            // à partir de Sécuriser, sur le trottoir à côté de l'accident. Dans la scène, il est déjà rangé là-bas.
            PanneauConsignesController consignes = Trouver<PanneauConsignesController>(scene);
            GameObject ancre = TrouverParNom(scene, "PresDeLaVictime");
            Rue? rue = TrouverRue(scene);
            if (consignes != null && ancre != null && rue != null)
            {
                Transform racine = consignes.transform;
                Transform support = racine.Find("SupportPanneau");
                if (support == null) support = racine;
                // Le panneau se lit face à son axe Z tourné vers l'arrière : il « regarde » à l'opposé du joueur
                Vector3 cible = rue.Value.Bord(DistanceConsignesDuMur) - rue.Value.sens * 4.6f;
                cible.y = rue.Value.sol + HauteurConsignes;
                Quaternion rotationSupport = Quaternion.LookRotation(Vector3.ProjectOnPlane(cible - ancre.transform.position, Vector3.up).normalized);
                // La racine du panneau est décalée de son support : on la place pour que le support tombe au bon endroit
                Quaternion relative = Quaternion.Inverse(racine.rotation) * support.rotation;
                Vector3 decalage = Quaternion.Inverse(racine.rotation) * (support.position - racine.position);
                Quaternion rotationRacine = rotationSupport * Quaternion.Inverse(relative);
                Vector3 positionRacine = cible - rotationRacine * decalage;
                Transform point = PointRue(scene, "ConsignesPendantLeScenario", positionRacine, rotationRacine, positionRacine.y);
                var deplacer = Ajouter<DeplacerSelonEtape>(racine.gameObject);
                Undo.RecordObject(deplacer, "Consignes près de l'accident");
                deplacer.placeScenario = point;
                deplacer.cacherALAccueil = true;

                // Pendant Sécuriser, le joueur regarde l'accident depuis le parc (VueAccident) : le panneau est à sa droite,
                // à 3 m et à 75° de son regard. Il le lit en tournant la tête ; il ne cache ni la rue, ni la voiture, ni les dangers.
                GameObject vue = TrouverParNom(scene, "VueAccident");
                deplacer.placeSecuriser = null;
                if (vue != null)
                {
                    Vector3 joueur = vue.transform.position;
                    Vector3 cote = Quaternion.AngleAxis(75f, Vector3.up) * Vector3.ProjectOnPlane(vue.transform.forward, Vector3.up).normalized;
                    Vector3 cibleSecuriser = joueur + cote * 3f;
                    float solSecuriser = HauteurParc(cibleSecuriser.x, cibleSecuriser.z, joueur.y + 2f) ?? joueur.y;
                    cibleSecuriser.y = Mathf.Max(joueur.y + HauteurConsignes, solSecuriser + 1.3f); // Au-dessus de la pelouse si elle monte
                    Quaternion rotationSecuriser = Quaternion.LookRotation(cote) * Quaternion.Inverse(relative); // Se lit en regardant dans le sens de son axe Z
                    Vector3 positionSecuriser = cibleSecuriser - rotationSecuriser * decalage;
                    deplacer.placeSecuriser = PointRue(scene, "ConsignesPendantSecuriser", positionSecuriser, rotationSecuriser, positionSecuriser.y);
                    faits.Add("pendant Sécuriser, consignes sur ta droite (à 75°), la rue reste dégagée");
                }
                EditorUtility.SetDirty(deplacer);
                if (Vector3.Distance(racine.position, positionRacine) > 0.02f || Quaternion.Angle(racine.rotation, rotationRacine) > 1f)
                {
                    Undo.RecordObject(racine, "Consignes rangées près de l'accident");
                    racine.SetPositionAndRotation(positionRacine, rotationRacine);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(racine);
                }
                faits.Add("consignes cachées à l'accueil, puis sur le trottoir à côté de l'accident");
            }
            rapport.AppendLine(faits.Count > 0 ? "- Panneaux dégagés : " + string.Join(", ", faits) + "." : "- Panneaux : déjà dégagés.");
        }

        // --- 17. « Commencer » : le joueur près du portail, face à l'accident ---

        // Places essayées, de la meilleure à la moins bonne : (recul dans le parc depuis le portail, décalage sur le côté de l'allée).
        // À ~5,5 m du portail, on voit le passage piéton à ~9 m, sans être sur la route. Sur le côté : le piéton passe à côté du joueur,
        // pas à travers lui ; les passants (à gauche et à droite de l'allée) non plus.
        private static readonly Vector2[] PlacesVueAccident =
        {
            new Vector2(5.5f, 0.9f), new Vector2(5.5f, -0.9f), new Vector2(6f, 1.2f), new Vector2(5f, 1.2f),
            new Vector2(6.5f, 0.9f), new Vector2(4.5f, 0.9f), new Vector2(6f, -1.2f), new Vector2(7f, 0.9f)
        };

        private static void InstallerVueAccident(Scene scene, StringBuilder rapport)
        {
            Rue? trouvee = TrouverRue(scene);
            var origine = Trouver<Unity.XR.CoreUtils.XROrigin>(scene);
            GameObject systemes = TrouverParNom(scene, "SystemesJeu");
            if (trouvee == null || origine == null || systemes == null)
            {
                rapport.AppendLine("- Commencer près de l'accident : rue, joueur ou SystemesJeu introuvable.");
                return;
            }
            Rue rue = trouvee.Value;
            PreparerParc(scene);
            Physics.SyncTransforms();
            float solDepart = origine.transform.position.y;

            Vector3 place = Vector3.zero;
            bool libre = false;
            foreach (Vector2 essai in PlacesVueAccident)
            {
                Vector3 p = rue.portail - rue.dehors * essai.x + rue.sens * essai.y;
                p.y = HauteurParc(p.x, p.z, solDepart + 1f) ?? solDepart;
                if (place == Vector3.zero) place = p; // Au pire, la première (le rapport le signale)
                if (Encombre(scene, p)) continue;
                place = p;
                libre = true;
                break;
            }

            Vector3 regard = Vector3.ProjectOnPlane(rue.Pieds - place, Vector3.up).normalized;
            Transform point = PointRue(scene, "VueAccident", place, Quaternion.LookRotation(regard), place.y);
            var placer = Ajouter<PlacerJoueur>(systemes);
            Undo.RecordObject(placer, "Commencer près de l'accident");
            placer.origine = origine;
            placer.pointScenario = point;
            EditorUtility.SetDirty(placer);

            float distance = Vector3.ProjectOnPlane(rue.Pieds - place, Vector3.up).magnitude;
            rapport.AppendLine($"- Commencer : un fondu au noir, et le joueur est dans le parc près du portail, face à la rue, " +
                               $"à {distance:0.0} m de l'endroit de l'accident (au lieu de {Vector3.ProjectOnPlane(rue.Pieds - origine.transform.position, Vector3.up).magnitude:0} m)" +
                               (libre ? "." : " — attention : un obstacle est peut-être à cette place, à vérifier sur la photo 20."));
        }

        // --- 20. Le joueur reste au sol en marchant, la victime bouge sous le massage ---

        private const float MarcheMax = 0.1f; // Hauteur maximale d'une marche que le joueur peut monter (en mètres)

        private static void InstallerSolEtVictime(Scene scene, StringBuilder rapport)
        {
            rapport.AppendLine().AppendLine("Sol et victime :");

            // Marcher au joystick gauche ne fait plus monter le joueur sur les obstacles (sans gravité, il y restait)
            var origine = Trouver<Unity.XR.CoreUtils.XROrigin>(scene);
            if (origine != null)
            {
                var sol = Ajouter<GarderAuSol>(origine.gameObject);
                Undo.RecordObject(sol, "Garder au sol");
                sol.origine = origine;
                var marche = new List<UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider>();
                foreach (var p in origine.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider>(true))
                {
                    string nom = p.GetType().Name;
                    if (nom == "DynamicMoveProvider" || nom == "ContinuousMoveProvider") marche.Add(p);
                }
                sol.marche = marche.ToArray();
                EditorUtility.SetDirty(sol);

                var corps = origine.GetComponent<CharacterController>();
                if (corps != null && corps.stepOffset > MarcheMax)
                {
                    Undo.RecordObject(corps, "Petites marches seulement");
                    corps.stepOffset = MarcheMax;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(corps);
                }
                rapport.AppendLine($"- Marche : les pieds restent au sol ({marche.Count} déplacement(s) suivi(s)), marches de {MarcheMax * 100f:0} cm au plus (avant : 50 cm, on montait sur la victime et on s'envolait).");
            }

            // La victime bouge sous les compressions (poitrine, tête, bras)
            GameObject victime = TrouverParNom(scene, "Victime");
            if (victime == null)
            {
                rapport.AppendLine("- Victime introuvable : pas de mouvement pendant le massage.");
                return;
            }
            GameObject systemes = TrouverParNom(scene, "SystemesJeu");
            if (systemes == null) systemes = CreerObjet("SystemesJeu", null, Vector3.zero);
            Transform existant = systemes.transform.Find("VictimeRCR");
            GameObject objet = existant != null ? existant.gameObject : CreerObjet("VictimeRCR", systemes.transform, Vector3.zero);
            var reaction = Ajouter<VictimeRCR>(objet);
            Undo.RecordObject(reaction, "La victime bouge sous le massage");
            reaction.hanches = Os(victime, HumanBodyBones.Hips, "Hips");
            reaction.basDuDos = Os(victime, HumanBodyBones.Spine, "Spine");
            reaction.poitrine = Os(victime, HumanBodyBones.Chest, "Spine1");
            reaction.hautPoitrine = Os(victime, HumanBodyBones.UpperChest, "Spine2");
            reaction.tete = Os(victime, HumanBodyBones.Head, "Head");
            reaction.brasGauche = Os(victime, HumanBodyBones.LeftUpperArm, "LeftArm");
            reaction.brasDroit = Os(victime, HumanBodyBones.RightUpperArm, "RightArm");
            reaction.compteur = Trouver<CompteurCompressions>(scene);
            reaction.mainsCroisees = Trouver<MainsRCR>(scene);
            reaction.ambulancier = Trouver<Ambulancier>(scene);
            EditorUtility.SetDirty(reaction);
            bool complet = reaction.poitrine != null && reaction.tete != null && reaction.compteur != null;
            rapport.AppendLine(complet
                ? "- Victime : sa poitrine s'enfonce sous les mains, sa tête et ses bras bougent à chaque compression (aussi sous les mains de l'ambulancier)."
                : "- Victime : os ou compteur introuvable, le mouvement pendant le massage sera incomplet.");
        }

        // --- 19. Montre connectée au poignet gauche, gestes avec les vraies mains, électrodes bien visibles ---

        private const string ConsigneDEA =
            "Pas encore de DEA ? Va le chercher à la borne verte (flèche verte), ou laisse le passant y aller. " +
            "Prends une électrode orange sur le DEA (bouton de prise sur le côté de la manette, ou pince avec le pouce et l'index) " +
            "et pose-la sur un rond vert de la poitrine. Pose la 2e, attends l'analyse, puis touche le bouton rouge.";

        private static void InstallerMontreEtMains(Scene scene, StringBuilder rapport)
        {
            rapport.AppendLine().AppendLine("Montre et vraies mains :");
            GameObject systemes = TrouverParNom(scene, "SystemesJeu");
            if (systemes == null) systemes = CreerObjet("SystemesJeu", null, Vector3.zero);
            var origine = Trouver<Unity.XR.CoreUtils.XROrigin>(scene);
            Transform tete = origine != null && origine.Camera != null ? origine.Camera.transform : null;
            CompteurCompressions compteur = Trouver<CompteurCompressions>(scene);

            // Les vraies mains : pincer (pouce + index), toucher, montrer du doigt
            var mains = Ajouter<MainsJoueur>(systemes);
            Undo.RecordObject(mains, "Vraies mains");
            mains.mains = compteur != null && compteur.mainsSuivies != null ? compteur.mainsSuivies : new XRHandTrackingEvents[2];
            EditorUtility.SetDirty(mains);

            var gestes = Ajouter<InteractionsMains>(systemes);
            Undo.RecordObject(gestes, "Gestes des vraies mains");
            gestes.mains = mains;
            gestes.compteur = compteur;
            gestes.dea = Trouver<DeaController>(scene);
            gestes.telephone = Trouver<TelephonePoche>(scene);
            gestes.tete = tete;
            gestes.epaule = null;
            foreach (ValiderEtapeInteraction v in TrouverTous<ValiderEtapeInteraction>(scene))
                if (v.etape == ScenarioStepId.CheckVictim) gestes.epaule = v;
            EditorUtility.SetDirty(gestes);
            bool toutRelie = gestes.epaule != null && gestes.dea != null && gestes.telephone != null;
            rapport.AppendLine("- Vraies mains : toucher l'épaule, pincer le téléphone et les électrodes, montrer le passant du doigt, toucher le bouton rouge"
                               + (toutRelie ? "." : " (attention : un geste n'a pas trouvé son objet)."));

            // La montre connectée : petit cadran + grand écran à pages quand on la regarde
            Transform existant = systemes.transform.Find("Montre");
            GameObject objet = existant != null ? existant.gameObject : CreerObjet("Montre", systemes.transform, Vector3.zero);
            var montre = Ajouter<MontreConnectee>(objet);
            Undo.RecordObject(montre, "Montre connectée");
            montre.manetteGauche = TrouverParNom(scene, "Left Controller")?.transform;
            montre.manetteDroite = TrouverParNom(scene, "Right Controller")?.transform;
            montre.mains = mains;
            montre.tete = tete;
            montre.ancienMenu = MenuPoignet(scene);
            montre.consignes = Trouver<PanneauConsignesController>(scene);
            montre.placer = Trouver<PlacerJoueur>(scene);
            montre.materiauBoitier = MateriauMontre("MontreBoitier", new Color(0.13f, 0.14f, 0.16f), 0.75f);
            montre.materiauBracelet = MateriauMontre("MontreBracelet", new Color(0.07f, 0.08f, 0.09f), 0.25f);
            EditorUtility.SetDirty(montre);
            rapport.AppendLine("- Montre connectée au poignet gauche (manette gauche ou vraie main) : pages À FAIRE, ÉTAPES et MENU ; elle remplace l'ancien menu au poignet"
                               + (montre.manetteGauche == null ? " (attention : Left Controller introuvable)." : "."));

            // Bouton « Près de la victime » de la montre
            var placer = Trouver<PlacerJoueur>(scene);
            GameObject ancre = TrouverParNom(scene, "PresDeLaVictime");
            if (placer != null)
            {
                Undo.RecordObject(placer, "Près de la victime");
                placer.pointVictime = ancre != null ? ancre.transform : null;
                placer.poitrine = compteur != null ? compteur.pointCompression : null;
                EditorUtility.SetDirty(placer);
            }

            // Le disque bleu de téléportation disparaît quand on est dessus (il cachait la vue vers la victime)
            if (ancre != null)
            {
                Ajouter<CacherSousLeJoueur>(ancre);
                rapport.AppendLine("- Disque « Près de la victime » : caché quand le joueur est dessus.");
            }

            // Électrodes orange, bien visibles sur le dessus du DEA
            Material orange = MateriauRepere("Orange", new Color(1f, 0.55f, 0.1f));
            int electrodes = 0;
            foreach (string nom in new[] { "Electrode_1", "Electrode_2" })
            {
                GameObject electrode = TrouverParNom(scene, nom);
                if (electrode == null) continue;
                Transform t = electrode.transform;
                float cote = nom.EndsWith("1") ? -0.055f : 0.055f;
                Undo.RecordObject(t, "Électrode visible");
                t.localPosition = new Vector3(cote, 0.006f, -0.01f);
                t.localScale = new Vector3(0.09f, 0.008f, 0.12f);
                var rendu = electrode.GetComponent<Renderer>();
                if (rendu != null)
                {
                    Undo.RecordObject(rendu, "Électrode orange");
                    rendu.sharedMaterial = orange;
                }
                electrodes++;
            }
            rapport.AppendLine($"- DEA : {electrodes} électrode(s) orange sur le dessus ; en mode Guidé, elles grossissent doucement pour montrer quoi prendre.");

            // Consigne du DEA : comment prendre et poser les électrodes
            var panneau = Trouver<PanneauConsignesController>(scene);
            int aed = (int)ScenarioStepId.Aed;
            if (panneau != null && panneau.consignesParEtape != null && panneau.consignesParEtape.Length > aed
                && panneau.consignesParEtape[aed] != ConsigneDEA)
            {
                Undo.RecordObject(panneau, "Consigne du DEA");
                panneau.consignesParEtape[aed] = ConsigneDEA;
                EditorUtility.SetDirty(panneau);
                rapport.AppendLine("- Consigne du DEA : prendre une électrode orange, la poser sur un rond vert, puis le bouton rouge.");
            }
        }

        private static Material MateriauMontre(string nom, Color couleur, float brillance)
        {
            const string dossier = "Assets/_Project/Materials/Montre";
            string chemin = dossier + "/" + nom + ".mat";
            var materiau = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (materiau != null) return materiau;
            if (!AssetDatabase.IsValidFolder(dossier)) AssetDatabase.CreateFolder("Assets/_Project/Materials", "Montre");
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            materiau = new Material(shader) { name = nom };
            if (materiau.HasProperty("_BaseColor")) materiau.SetColor("_BaseColor", couleur);
            materiau.color = couleur;
            if (materiau.HasProperty("_Smoothness")) materiau.SetFloat("_Smoothness", brillance);
            AssetDatabase.CreateAsset(materiau, chemin);
            return materiau;
        }

        // --- 18. Option pour s'amuser : gifler la victime ---

        private static void InstallerGifle(Scene scene, StringBuilder rapport)
        {
            GameObject victime = TrouverParNom(scene, "Victime");
            GameObject systemes = TrouverParNom(scene, "SystemesJeu");
            CompteurCompressions compteur = Trouver<CompteurCompressions>(scene);
            if (victime == null || systemes == null || compteur == null)
            {
                rapport.AppendLine("- Option « Gifles » : victime, SystemesJeu ou compteur de RCR introuvable.");
                return;
            }

            // L'os de la tête : par l'avatar humanoïde, sinon par son nom (mixamorig:Head)
            Animator animateur = victime.GetComponentInChildren<Animator>(true);
            Transform tete = animateur != null && animateur.avatar != null && animateur.avatar.isHuman ? animateur.GetBoneTransform(HumanBodyBones.Head) : null;
            Transform hautDuCrane = null;
            foreach (Transform t in victime.GetComponentsInChildren<Transform>(true))
            {
                if (tete == null && t.name.EndsWith("Head")) tete = t;
                if (t.name.EndsWith("HeadTop_End")) hautDuCrane = t;
            }
            if (tete == null)
            {
                rapport.AppendLine("- Option « Gifles » : tête de la victime introuvable.");
                return;
            }

            Transform existant = systemes.transform.Find("Gifle");
            GameObject objet = existant != null ? existant.gameObject : CreerObjet("Gifle", systemes.transform, Vector3.zero);
            var gifle = Ajouter<GifleVisage>(objet);
            Undo.RecordObject(gifle, "Option gifles");
            gifle.tete = tete;
            gifle.compteur = compteur;
            // Le visage : au milieu de la tête (entre la base du crâne et son sommet), un peu vers le nez.
            // Dans la scène, la victime est couchée sur le dos : le nez regarde vers le ciel.
            Vector3 centre = hautDuCrane != null ? Vector3.Lerp(tete.position, hautDuCrane.position, 0.45f) : tete.position + tete.up * 0.09f;
            centre += Vector3.up * 0.04f;
            gifle.centreVisage = Quaternion.Inverse(tete.rotation) * (centre - tete.position);
            gifle.son = Haut_Parleur(objet, 1f);
            gifle.son.minDistance = 1f;
            gifle.son.maxDistance = 25f;
            gifle.temoins = new[] { "BulleConductrice", "BullePassant" }
                .Select(nom => TrouverParNom(scene, nom))
                .Where(o => o != null)
                .Select(o => o.GetComponent<SousTitres>())
                .Where(b => b != null)
                .ToArray();
            EditorUtility.SetDirty(gifle);
            rapport.AppendLine($"- Option « Gifles » : zone du visage sur la tête de la victime, {gifle.temoins.Length} témoin(s) qui réagissent " +
                               "(désactivée au départ : bouton GIFLES de la montre).");
        }

        // Un obstacle à hauteur du corps (de 25 cm à 1,9 m) à moins de 50 cm : banc, lampadaire, tronc, buisson, pente de pelouse…
        private static bool Encombre(Scene scene, Vector3 pied)
        {
            const float rayon = 0.5f;
            if (maillagesParc != null)
            {
                foreach (MaillageParc m in maillagesParc)
                {
                    if (pied.x < m.limites.min.x - rayon || pied.x > m.limites.max.x + rayon || pied.z < m.limites.min.z - rayon || pied.z > m.limites.max.z + rayon) continue;
                    foreach (Vector3 s in m.sommets)
                    {
                        float h = s.y - pied.y;
                        if (h < 0.25f || h > 1.9f) continue;
                        float dx = s.x - pied.x, dz = s.z - pied.z;
                        if (dx * dx + dz * dz < rayon * rayon) return true;
                    }
                }
            }
            foreach (GameObject racine in scene.GetRootGameObjects())
            {
                foreach (Renderer r in racine.GetComponentsInChildren<Renderer>())
                {
                    if (r is SkinnedMeshRenderer || r.GetComponentInParent<Animator>() != null) continue; // Les personnages bougent
                    if (r.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) continue;           // Le joueur lui-même
                    Bounds b = r.bounds;
                    if (Mathf.Max(b.size.x, b.size.z) > 12f) continue;                                      // Le parc, la rue, le sol
                    if (b.max.y < pied.y + 0.25f || b.min.y > pied.y + 1.9f) continue;
                    Vector3 proche = b.ClosestPoint(new Vector3(pied.x, b.center.y, pied.z));
                    if (Vector3.ProjectOnPlane(proche - pied, Vector3.up).sqrMagnitude < rayon * rayon) return true;
                }
            }
            return false;
        }

        // --- 15. L'accident de la route devant le parc ---

        private const float LargeurTrottoir = 2.5f;
        private const float LargeurVoie = 3.5f;
        private const float LongueurRue = 90f;
        private const string ConsigneSecuriser =
            "Un piéton vient d'être renversé devant le parc. Avant d'approcher, vérifie que la zone est sûre : regarde la voiture et la circulation des deux côtés.";
        private const string ConsigneVerifier =
            "Approche-toi sans déplacer la victime (disque bleu). Tape sur ses épaules (rond bleu) avec ta main ou ta manette " +
            "et parle-lui fort : réagit-elle ? Respire-t-elle normalement ?";

        // La rue : devant le portail du parc qui fait face au joueur au départ
        private struct Rue
        {
            public Vector3 portail; // Au pied du mur d'enceinte, au milieu du portail, côté rue
            public Vector3 dehors;  // Du parc vers la rue
            public Vector3 sens;    // Le long de la rue : sens de circulation de la voie côté parc
            public float sol;
            public Vector3 Bord(float distance) => portail + dehors * distance;
            public Vector3 Pieds => Bord(LargeurTrottoir + 0.8f);       // Les pieds du piéton renversé
            public Vector3 CentreVoie => Bord(LargeurTrottoir + 1.9f);  // Le milieu de la voiture sur sa voie
            public Vector3 ArretVoiture => CentreVoie + sens * 4.5f;
        }

        // Les 4 portails du parc sont les « barre verticali » ; le mur d'enceinte (« MURO ») donne le bord du parc
        private static Rue? TrouverRue(Scene scene)
        {
            GameObject parc = TrouverParNom(scene, "parco con fontana");
            var origine = Trouver<Unity.XR.CoreUtils.XROrigin>(scene);
            if (parc == null || origine == null) return null;
            Vector3 depart = origine.transform.position;
            Vector3 avant = Vector3.ProjectOnPlane(origine.transform.forward, Vector3.up).normalized;

            Renderer portail = null;
            Bounds mur = default;
            bool murTrouve = false;
            float meilleurAngle = 45f;
            foreach (Renderer rendu in parc.GetComponentsInChildren<Renderer>(true))
            {
                if (rendu.name.StartsWith("MURO", System.StringComparison.OrdinalIgnoreCase))
                {
                    if (!murTrouve) { mur = rendu.bounds; murTrouve = true; }
                    else mur.Encapsulate(rendu.bounds);
                }
                if (!rendu.name.StartsWith("barre", System.StringComparison.OrdinalIgnoreCase)) continue;
                Vector3 vers = Vector3.ProjectOnPlane(rendu.bounds.center - depart, Vector3.up);
                float angle = Vector3.Angle(avant, vers);
                if (vers.magnitude < 80f && angle < meilleurAngle)
                {
                    meilleurAngle = angle;
                    portail = rendu;
                }
            }
            if (portail == null) return null;

            Bounds grille = portail.bounds;
            Vector3 dehors = grille.size.x >= grille.size.z
                ? new Vector3(0f, 0f, Mathf.Sign(grille.center.z - depart.z))
                : new Vector3(Mathf.Sign(grille.center.x - depart.x), 0f, 0f);
            // Le bord extérieur du parc : la face du mur côté rue (sinon, le portail lui-même)
            Bounds bord = murTrouve ? mur : grille;
            float distanceBord = Vector3.Dot(bord.center, dehors) + Vector3.Dot(bord.extents, new Vector3(Mathf.Abs(dehors.x), 0f, Mathf.Abs(dehors.z)));
            Vector3 milieu = grille.center - dehors * (Vector3.Dot(grille.center, dehors) - distanceBord);
            Vector3 dedans = milieu - dehors * 1.5f;
            float sol = HauteurParc(dedans.x, dedans.z, grille.min.y + 1f) ?? grille.min.y;
            return new Rue
            {
                portail = new Vector3(milieu.x, sol, milieu.z),
                dehors = dehors,
                sens = Vector3.Cross(Vector3.up, dehors), // Conduite à droite : la voie côté parc va de la gauche vers la droite
                sol = sol
            };
        }

        // Partie 1 (avant les placements autour de la victime) : la rue, la victime sur le passage piéton, les dangers
        private static void PlacerSceneAccident(Scene scene, StringBuilder rapport)
        {
            PreparerParc(scene);
            Rue? trouvee = TrouverRue(scene);
            if (trouvee == null)
            {
                rapport.AppendLine("- Accident : portail du parc introuvable (« barre verticali »), la scène reste dans le parc.");
                return;
            }
            Rue rue = trouvee.Value;
            ConstruireRue(scene, rue);

            // Couchée après l'accident : les pieds sur la chaussée au passage piéton, la tête vers le trottoir
            GameObject victime = TrouverParNom(scene, "Victime");
            if (victime != null)
            {
                Transform t = victime.transform;
                Vector3 tete = Vector3.ProjectOnPlane(t.rotation * Vector3.up, Vector3.up);
                float angle = tete.sqrMagnitude > 0.0001f ? Vector3.SignedAngle(tete.normalized, -rue.dehors, Vector3.up) : 0f;
                Vector3 cible = new Vector3(rue.Pieds.x, t.position.y, rue.Pieds.z); // La hauteur est réglée ensuite (posée sur la chaussée)
                if (Mathf.Abs(angle) > 1f || Vector3.Distance(t.position, cible) > 0.05f)
                {
                    Undo.RecordObject(t, "Victime sur la chaussée");
                    t.rotation = Quaternion.AngleAxis(angle, Vector3.up) * t.rotation;
                    t.position = cible;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                }
                Physics.SyncTransforms();
            }

            // Sécuriser : la voiture arrêtée, et la circulation des deux côtés
            PlacerMondeSiTrouve(scene, "Danger_1", rue.ArretVoiture + Vector3.up * 1.0f);
            PlacerMondeSiTrouve(scene, "Danger_2", rue.CentreVoie - rue.sens * 16f + Vector3.up * 1.0f);
            PlacerMondeSiTrouve(scene, "Danger_3", rue.CentreVoie + rue.dehors * LargeurVoie + rue.sens * 16f + Vector3.up * 1.0f);

            var panneau = Trouver<PanneauConsignesController>(scene);
            if (panneau != null && panneau.consignesParEtape != null && panneau.consignesParEtape.Length > (int)ScenarioStepId.CheckVictim)
            {
                Undo.RecordObject(panneau, "Consignes de l'accident");
                panneau.consignesParEtape[(int)ScenarioStepId.SecureArea] = ConsigneSecuriser;
                panneau.consignesParEtape[(int)ScenarioStepId.CheckVictim] = ConsigneVerifier;
                EditorUtility.SetDirty(panneau);
            }
            rapport.AppendLine("- Accident : rue devant le portail (trottoir, chaussée, passage piéton, immeubles en face) ; victime couchée sur le passage piéton ; dangers = voiture et circulation.");
        }

        private static void PlacerMondeSiTrouve(Scene scene, string nom, Vector3 position)
        {
            GameObject objet = TrouverParNom(scene, nom);
            if (objet == null || Vector3.Distance(objet.transform.position, position) < 0.01f) return;
            Undo.RecordObject(objet.transform, "Placer " + nom);
            objet.transform.position = position;
        }

        // Trottoir, chaussée (ligne jaune au milieu, comme au Canada), passage piéton devant le portail, trottoir d'en face
        // et quelques immeubles. Tout au même niveau que le parc : la victime ne chevauche pas de bordure.
        private static void ConstruireRue(Scene scene, Rue rue)
        {
            GameObject environnement = TrouverParNom(scene, "Environnement");
            GameObject existante = TrouverParNom(scene, "Rue");
            if (existante != null) Undo.DestroyObjectImmediate(existante); // Reconstruite à chaque installation (le parc a pu bouger)
            GameObject racine = CreerObjet("Rue", environnement != null ? environnement.transform : null, Vector3.zero);
            Transform r = racine.transform;
            r.SetPositionAndRotation(new Vector3(rue.portail.x, rue.sol, rue.portail.z), Quaternion.LookRotation(rue.sens, Vector3.up));
            // Dans le repère de la rue : X = vers l'intérieur du parc (−dehors), Z = le long de la rue

            Material asphalte = MateriauDecor("Asphalte", new Color(0.17f, 0.17f, 0.18f));
            Material trottoir = MateriauDecor("Trottoir", new Color(0.56f, 0.56f, 0.54f));
            Material blanc = MateriauDecor("MarquageBlanc", new Color(0.93f, 0.93f, 0.9f));
            Material jaune = MateriauDecor("MarquageJaune", new Color(0.95f, 0.75f, 0.1f));
            Material bordure = MateriauDecor("Bordure", new Color(0.72f, 0.72f, 0.7f));
            float x(float distanceDehors) => -distanceDehors; // Distance vers la rue → coordonnée X locale

            float route = LargeurTrottoir + LargeurVoie;              // Milieu de la chaussée
            float enFace = LargeurTrottoir + 2f * LargeurVoie;        // Début du trottoir d'en face
            Bloc(r, "Trottoir", trottoir, new Vector3(x(LargeurTrottoir * 0.5f), -0.05f, 0f), new Vector3(LargeurTrottoir, 0.1f, LongueurRue));
            Bloc(r, "Chaussee", asphalte, new Vector3(x(route), -0.05f, 0f), new Vector3(2f * LargeurVoie, 0.1f, LongueurRue));
            Bloc(r, "TrottoirEnFace", trottoir, new Vector3(x(enFace + LargeurTrottoir * 0.5f), -0.05f, 0f), new Vector3(LargeurTrottoir, 0.1f, LongueurRue));
            Marquage(r, "Bordure", bordure, new Vector3(x(LargeurTrottoir), 0.004f, 0f), new Vector3(0.18f, 0.01f, LongueurRue));
            Marquage(r, "BordureEnFace", bordure, new Vector3(x(enFace), 0.004f, 0f), new Vector3(0.18f, 0.01f, LongueurRue));
            // Ligne jaune pointillée au milieu, sauf sur le passage piéton
            for (float z = -LongueurRue * 0.5f + 2f; z < LongueurRue * 0.5f; z += 6f)
            {
                if (Mathf.Abs(z) < 3.5f) continue;
                Marquage(r, "LigneJaune", jaune, new Vector3(x(route), 0.004f, z), new Vector3(0.14f, 0.01f, 3f));
            }
            // Passage piéton : bandes blanches parallèles à la circulation, sur toute la largeur de la chaussée
            for (float d = LargeurTrottoir + 0.5f; d < enFace - 0.2f; d += 1f)
                Marquage(r, "PassagePieton", blanc, new Vector3(x(d), 0.005f, 0f), new Vector3(0.5f, 0.01f, 3f));

            // Immeubles en face : pour qu'on se sente en ville, pas au bord du vide
            Color[] couleurs = { new Color(0.78f, 0.7f, 0.58f), new Color(0.6f, 0.36f, 0.3f), new Color(0.62f, 0.64f, 0.66f), new Color(0.82f, 0.78f, 0.7f) };
            float[] largeurs = { 12f, 9f, 14f, 10f, 13f, 11f, 9f };
            float[] hauteurs = { 9f, 12f, 7f, 10f, 8f, 13f, 9f };
            float debut = -LongueurRue * 0.5f + 4f;
            for (int i = 0; i < largeurs.Length && debut < LongueurRue * 0.5f; i++)
            {
                Material facade = MateriauDecor("Immeuble" + (i % couleurs.Length), couleurs[i % couleurs.Length]);
                Bloc(r, "Immeuble", facade, new Vector3(x(enFace + LargeurTrottoir + 5f), hauteurs[i] * 0.5f, debut + largeurs[i] * 0.5f),
                     new Vector3(10f, hauteurs[i], largeurs[i] - 0.6f));
                debut += largeurs[i] + 1.5f;
            }

            // On peut s'y téléporter, comme sur le sol du parc
            var sol = Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea>(FindObjectsInactive.Include)
                .FirstOrDefault(a => a.gameObject.scene == scene && a.name != "Rue");
            var zone = racine.AddComponent<UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea>();
            if (sol != null) zone.interactionLayers = sol.interactionLayers;
            // Seulement le sol (pas le toit de la voiture ni des immeubles)
            zone.colliders.Clear();
            foreach (string nom in new[] { "Trottoir", "Chaussee", "TrottoirEnFace" })
            {
                Collider forme = r.Find(nom) != null ? r.Find(nom).GetComponent<Collider>() : null;
                if (forme != null) zone.colliders.Add(forme);
            }
        }

        // Un marquage au sol : visuel seulement (pas de collision)
        private static void Marquage(Transform parent, string nom, Material materiau, Vector3 position, Vector3 taille)
        {
            GameObject bande = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bande.name = nom;
            Object.DestroyImmediate(bande.GetComponent<Collider>());
            bande.transform.SetParent(parent, false);
            bande.transform.localPosition = position;
            bande.transform.localScale = taille;
            Renderer rendu = bande.GetComponent<Renderer>();
            rendu.sharedMaterial = materiau;
            rendu.shadowCastingMode = ShadowCastingMode.Off;
        }

        // Partie 2 (à la fin) : la voiture, la conductrice, les passants, le déroulement de l'accident
        private const string ModeleConductrice = "Assets/_Project/Prefabs/Personnages/Ch22_nonPBR@Start Walking.fbx";
        // Couché dans son fichier, mais l'animation « debout » le redresse en jeu (Remy, lui, n'a pas ses textures : il est blanc)
        private const string ModeleBadaud1 = "Assets/_Project/Prefabs/Personnages/Ch23_nonPBR@Receiving Cpr.fbx";
        private const string ModeleBadaud2 = "Assets/_Project/Prefabs/Personnages/Jumping Jacks.fbx";

        private static void InstallerAccident(Scene scene, StringBuilder rapport)
        {
            Rue? trouvee = TrouverRue(scene);
            GameObject victime = TrouverParNom(scene, "Victime");
            GameObject rueObjet = TrouverParNom(scene, "Rue");
            GameObject systemes = TrouverParNom(scene, "SystemesJeu");
            if (trouvee == null || victime == null || rueObjet == null || systemes == null) return;
            Rue rue = trouvee.Value;
            Quaternion roule = Quaternion.LookRotation(rue.sens, Vector3.up);
            Vector3 couchee = rue.Pieds;

            // Les points de la scène
            Transform departVictime = PointRue(scene, "DepartVictime", rue.portail - rue.dehors * 3f, Quaternion.LookRotation(rue.dehors), rue.sol);
            Transform departVoiture = PointRue(scene, "DepartVoiture", rue.CentreVoie - rue.sens * 40f, roule, rue.sol);
            Transform arretVoiture = PointRue(scene, "ArretVoiture", rue.ArretVoiture, roule, rue.sol);
            Vector3 porte = rue.ArretVoiture + rue.dehors * 1.5f - rue.sens * 0.4f; // Portière du conducteur, côté chaussée
            Transform placeConducteur = PointRue(scene, "PlaceConducteur", porte, Quaternion.LookRotation(Vector3.ProjectOnPlane(couchee - porte, Vector3.up)), rue.sol);
            Vector3[] places =
            {
                rue.Bord(0.7f) - rue.sens * 2.6f,   // Sur le trottoir, à gauche
                rue.Bord(0.9f) + rue.sens * 2.8f,   // Sur le trottoir, à droite
            };
            var placesBadauds = new Transform[places.Length];
            for (int i = 0; i < places.Length; i++)
                placesBadauds[i] = PointRue(scene, "PlaceBadaud" + (i + 1), places[i], Quaternion.LookRotation(Vector3.ProjectOnPlane(couchee - places[i], Vector3.up)), rue.sol);

            // La voiture (et ses bruits)
            Transform voiture = Voiture(rueObjet.transform, out float demiLongueur);
            voiture.SetPositionAndRotation(departVoiture.position, departVoiture.rotation);
            AudioSource sonVoiture = Haut_Parleur(voiture.gameObject, 0.8f);
            Transform impact = rueObjet.transform.Find("SonImpact");
            if (impact == null)
            {
                impact = new GameObject("SonImpact").transform;
                Undo.RegisterCreatedObjectUndo(impact.gameObject, "Créer SonImpact");
                impact.SetParent(rueObjet.transform, false);
            }
            impact.position = couchee + Vector3.up * 0.6f;
            AudioSource sonImpact = Haut_Parleur(impact.gameObject, 1f);

            // Les personnages apportés par Yohann : la conductrice et deux passants du parc
            GameObject decor = TrouverParNom(scene, "Decor");
            Transform parent = decor != null ? decor.transform : null;
            ProceduralWalker conductrice = Personnage(scene, "Conductrice", ModeleConductrice, parent, porte, couchee);
            ProceduralWalker badaud1 = Personnage(scene, "Badaud1", ModeleBadaud1, parent, rue.portail - rue.dehors * 8f - rue.sens * 2.5f, rue.portail - rue.dehors * 8f);
            // Badaud2 un peu sur la droite de l'allée : en allant vers la victime, il ne passe pas sur la place du joueur (VueAccident)
            ProceduralWalker badaud2 = Personnage(scene, "Badaud2", ModeleBadaud2, parent, rue.portail - rue.dehors * 8.5f + rue.sens * 2.4f, rue.portail - rue.dehors * 8f - rue.sens * 2.5f);
            SousTitres bulle = conductrice != null ? CreerBulle(conductrice.transform, "BulleConductrice", "Conductrice") : null;

            // La victime marche avant l'accident
            ProceduralWalker marche = Ajouter<ProceduralWalker>(victime);

            Transform existant = systemes.transform.Find("Accident");
            GameObject objet = existant != null ? existant.gameObject : CreerObjet("Accident", systemes.transform, Vector3.zero);
            var accident = Ajouter<AccidentVoiture>(objet);
            Undo.RecordObject(accident, "Accident de la route");
            accident.victime = victime.transform;
            accident.marcheVictime = marche;
            accident.departVictime = departVictime;
            accident.voiture = voiture;
            accident.demiLongueurVoiture = demiLongueur;
            accident.departVoiture = departVoiture;
            accident.arretVoiture = arretVoiture;
            accident.feuxDetresse = voiture.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Detresse")).Select(t => t.gameObject).ToArray();
            accident.sonVoiture = sonVoiture;
            accident.sonImpact = sonImpact;
            accident.conducteur = conductrice;
            accident.bulleConducteur = bulle;
            accident.placeConducteur = placeConducteur;
            // Le panneau d'entraînement et son fond gris disparaissent dès qu'on commence le scénario
            accident.seulementALAccueil = new[] { TrouverParNom(scene, "CanvasEntrainement"), TrouverParNom(scene, "SupportEntrainement") }
                .Where(o => o != null).ToArray();
            accident.badauds = new[] { badaud1, badaud2 }.Where(b => b != null).ToArray();
            accident.placesBadauds = placesBadauds.Take(accident.badauds.Length).ToArray();
            // Les passants du parc sortent par le milieu du portail (vidéo du 7 décembre : ils traversaient la grille)
            accident.entreePortail = PointRue(scene, "PortailCoteParc", rue.portail - rue.dehors * 1.2f, Quaternion.LookRotation(rue.dehors), rue.sol);
            accident.sortiePortail = PointRue(scene, "PortailCoteRue", rue.portail + rue.dehors * 0.9f, Quaternion.LookRotation(rue.dehors), rue.sol);
            EditorUtility.SetDirty(accident);

            // L'ambulance se gare sur l'autre voie, un peu plus loin ; l'ambulancier en descend par l'arrière et contourne la victime
            var ambulancier = Trouver<Ambulancier>(scene);
            Transform ambulance = rueObjet.transform.Find("Ambulance");
            float demiAmbulance = 2.2f;
            if (ambulance == null) ambulance = Vehicule(rueObjet.transform, "Ambulance", ModeleAmbulance, out demiAmbulance);
            Vector3 placeAmbulance = rue.CentreVoie + rue.dehors * LargeurVoie + rue.sens * 24f;
            var gyrophares = new List<GameObject>();
            if (ambulance != null)
            {
                ambulance.SetPositionAndRotation(new Vector3(placeAmbulance.x, rue.sol, placeAmbulance.z), Quaternion.LookRotation(-rue.sens));
                var caisse = ambulance.GetComponent<BoxCollider>();
                float toit = caisse != null ? caisse.center.y + caisse.size.y * 0.5f : 2.2f;
                Material rouge = MateriauRepere("GyrophareRouge", new Color(1f, 0.1f, 0.1f));
                Material bleu = MateriauRepere("GyrophareBleu", new Color(0.15f, 0.35f, 1f));
                foreach (float cote in new[] { -1f, 1f })
                {
                    Marquage(ambulance, "Gyrophare", cote < 0f ? rouge : bleu, new Vector3(cote * 0.45f, toit + 0.07f, demiAmbulance * 0.55f), new Vector3(0.3f, 0.14f, 0.22f));
                }
                foreach (Transform enfant in ambulance)
                    if (enfant.name == "Gyrophare") gyrophares.Add(enfant.gameObject);
            }
            if (ambulancier != null && ambulancier.pointArrivee != null && Limites(victime, out Bounds corps))
            {
                Vector3 portesArriere = placeAmbulance + rue.sens * (demiAmbulance + 0.8f);
                Transform departAmbulancier = PointRue(scene, "DepartAmbulancier", portesArriere, Quaternion.LookRotation(-rue.sens), rue.sol);
                Undo.RecordObject(ambulancier, "Ambulancier : arrivée par la rue");
                ambulancier.pointDepart = departAmbulancier;
                ambulancier.chemin = Detour(departAmbulancier.position, ambulancier.pointArrivee.position, corps);
                ambulancier.ambulance = ambulance != null ? ambulance.gameObject : null;
                ambulancier.gyrophares = gyrophares.ToArray();
                EditorUtility.SetDirty(ambulancier);
            }
            bool vraieVoiture = AssetDatabase.LoadAssetAtPath<GameObject>(ModeleVoiture) != null;
            rapport.AppendLine($"- Accident : {(vraieVoiture ? "voiture de Kenney" : "voiture en formes simples")}, conductrice et {accident.badauds.Length} passant(s) ; " +
                               $"au bouton Commencer, le piéton est renversé. Ambulance garée dans la rue à l'arrivée des secours{(ambulance != null ? "" : " (modèle introuvable)")}.");
        }

        // Un point de la scène posé exactement sur la rue (le parc n'a pas de sol à cet endroit)
        private static Transform PointRue(Scene scene, string nom, Vector3 position, Quaternion rotation, float sol)
        {
            GameObject racine = TrouverParNom(scene, "PointsScenario");
            if (racine == null) racine = CreerObjet("PointsScenario", null, Vector3.zero);
            Transform existant = racine.transform.Find(nom);
            GameObject point = existant != null ? existant.gameObject : CreerObjet(nom, racine.transform, Vector3.zero);
            Undo.RecordObject(point.transform, "Placer " + nom);
            point.transform.SetPositionAndRotation(new Vector3(position.x, sol, position.z), rotation);
            return point.transform;
        }

        private static AudioSource Haut_Parleur(GameObject objet, float volume)
        {
            AudioSource source = objet.GetComponent<AudioSource>();
            if (source == null) source = Undo.AddComponent<AudioSource>(objet);
            source.playOnAwake = false;
            source.spatialBlend = 1f; // Son 3D : on entend d'où vient la voiture
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 3f;
            source.maxDistance = 70f;
            source.volume = volume;
            return source;
        }

        private const string ModeleVoiture = "Assets/ThirdParty/Models/Voiture/sedan.fbx";
        private const string ModeleAmbulance = "Assets/ThirdParty/Models/Voiture/ambulance.fbx";
        private const float EchelleVehicules = 1.35f; // Les véhicules de Kenney sont petits et trapus : un peu agrandis

        // Un véhicule de Kenney (licence CC0), posé au sol et centré, avant = +Z, avec 4 feux orange (détresse) aux coins.
        // Renvoie null si le modèle n'est pas dans le projet.
        private static Transform Vehicule(Transform parent, string nom, string chemin, out float demiLongueur)
        {
            demiLongueur = 2.1f;
            var modele = AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
            if (modele == null) return null;

            var racine = new GameObject(nom); // Construit à l'origine, sans rotation : ses limites sont dans son propre repère
            Undo.RegisterCreatedObjectUndo(racine, "Créer " + nom);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(modele, racine.transform);
            instance.name = "Modele";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one * EchelleVehicules;
            if (Limites(instance, out Bounds forme))
            {
                instance.transform.position += new Vector3(-forme.center.x, -forme.min.y, -forme.center.z);
                Limites(instance, out forme);
                demiLongueur = forme.extents.z;
                var caisse = racine.AddComponent<BoxCollider>();
                caisse.center = forme.center;
                caisse.size = forme.size;
                Material orange = MateriauRepere("Detresse", new Color(1f, 0.55f, 0.05f));
                foreach (float cote in new[] { -1f, 1f })
                foreach (float bout in new[] { -1f, 1f })
                    Marquage(racine.transform, "Detresse", orange,
                        new Vector3(cote * (forme.extents.x - 0.12f), forme.min.y + forme.size.y * 0.42f, bout * (forme.extents.z + 0.01f)),
                        new Vector3(0.14f, 0.1f, 0.05f));
                foreach (Transform enfant in racine.transform)
                    if (enfant.name == "Detresse") enfant.gameObject.SetActive(false);
            }
            racine.transform.SetParent(parent, false);
            return racine.transform;
        }

        // La voiture de l'accident : la berline de Kenney, sinon une voiture faite de formes simples
        private static Transform Voiture(Transform rue, out float demiLongueur)
        {
            Transform existante = rue.Find("Voiture");
            if (existante != null)
            {
                demiLongueur = existante.GetComponent<BoxCollider>() != null ? existante.GetComponent<BoxCollider>().size.z * 0.5f : 2.15f;
                return existante;
            }
            Transform modele = Vehicule(rue, "Voiture", ModeleVoiture, out demiLongueur);
            if (modele != null) return modele;
            demiLongueur = 2.15f;
            return VoitureProvisoire(rue);
        }

        // Voiture faite de formes simples (si le modèle de Kenney manque) : caisse, vitres, roues,
        // phares, feux arrière et 4 feux de détresse orange (éteints au départ). Avant = +Z.
        private static Transform VoitureProvisoire(Transform rue)
        {
            Transform existante = rue.Find("Voiture");
            if (existante != null) return existante;
            var voiture = new GameObject("Voiture");
            Undo.RegisterCreatedObjectUndo(voiture, "Créer la voiture");
            voiture.transform.SetParent(rue, false);
            Transform v = voiture.transform;

            Material carrosserie = MateriauDecor("VoitureCarrosserie", new Color(0.62f, 0.07f, 0.07f));
            Material vitres = MateriauDecor("VoitureVitres", new Color(0.1f, 0.13f, 0.18f));
            Material pneus = MateriauDecor("VoiturePneus", new Color(0.05f, 0.05f, 0.05f));
            Bloc(v, "Caisse", carrosserie, new Vector3(0f, 0.62f, 0f), new Vector3(1.8f, 0.6f, 4.3f));
            Bloc(v, "Habitacle", vitres, new Vector3(0f, 1.15f, -0.25f), new Vector3(1.6f, 0.5f, 2.2f));
            Bloc(v, "Toit", carrosserie, new Vector3(0f, 1.42f, -0.25f), new Vector3(1.62f, 0.06f, 2.1f));
            foreach (Transform piece in new[] { v.Find("Habitacle"), v.Find("Toit") })
                if (piece != null) Object.DestroyImmediate(piece.GetComponent<Collider>()); // Une seule collision : la caisse
            foreach (float cote in new[] { -1f, 1f })
            foreach (float bout in new[] { -1f, 1f })
            {
                GameObject roue = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                roue.name = "Roue";
                Object.DestroyImmediate(roue.GetComponent<Collider>());
                roue.transform.SetParent(v, false);
                roue.transform.localPosition = new Vector3(cote * 0.86f, 0.33f, bout * 1.38f);
                roue.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                roue.transform.localScale = new Vector3(0.66f, 0.12f, 0.66f);
                roue.GetComponent<Renderer>().sharedMaterial = pneus;
            }
            foreach (float cote in new[] { -1f, 1f })
            {
                Marquage(v, "Phare", MateriauRepere("PhareBlanc", new Color(1f, 0.97f, 0.85f)), new Vector3(cote * 0.6f, 0.74f, 2.16f), new Vector3(0.32f, 0.12f, 0.03f));
                Marquage(v, "FeuArriere", MateriauRepere("FeuRouge", new Color(0.85f, 0.05f, 0.05f)), new Vector3(cote * 0.6f, 0.74f, -2.16f), new Vector3(0.32f, 0.12f, 0.03f));
                foreach (float bout in new[] { -1f, 1f })
                {
                    Marquage(v, "Detresse", MateriauRepere("Detresse", new Color(1f, 0.55f, 0.05f)), new Vector3(cote * 0.84f, 0.8f, bout * 2.1f), new Vector3(0.1f, 0.08f, 0.12f));
                }
            }
            foreach (Transform enfant in v)
                if (enfant.name == "Detresse") enfant.gameObject.SetActive(false);
            return v;
        }

        // Un personnage Mixamo apporté par Yohann : animation « debout » des témoins, marche, textures allégées pour le Quest
        private static ProceduralWalker Personnage(Scene scene, string nom, string chemin, Transform parent, Vector3 position, Vector3 regarde)
        {
            GameObject perso = TrouverParNom(scene, nom);
            if (perso != null && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(perso) != chemin)
            {
                Undo.DestroyObjectImmediate(perso); // Le modèle de ce rôle a changé : on le remplace
                perso = null;
            }
            if (perso == null)
            {
                var modele = AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
                if (modele == null) return null;
                perso = (GameObject)PrefabUtility.InstantiatePrefab(modele, scene);
                Undo.RegisterCreatedObjectUndo(perso, "Créer " + nom);
                perso.name = nom;
                if (parent != null) perso.transform.SetParent(parent, true);
            }
            Vector3 direction = Vector3.ProjectOnPlane(regarde - position, Vector3.up);
            Undo.RecordObject(perso.transform, "Placer " + nom);
            perso.transform.SetPositionAndRotation(new Vector3(position.x, HauteurParc(position.x, position.z, position.y + 1f) ?? position.y, position.z),
                direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction) : perso.transform.rotation);

            // Taille humaine (certains modèles Mixamo sont importés géants) : mesurée sur le squelette, de la tête au pied,
            // quelle que soit la pose du modèle dans son fichier
            Animator animateur = perso.GetComponent<Animator>();
            if (animateur != null && animateur.avatar != null && animateur.avatar.isHuman)
            {
                Transform tete = animateur.GetBoneTransform(HumanBodyBones.Head), pied = animateur.GetBoneTransform(HumanBodyBones.LeftFoot);
                float corps = tete != null && pied != null ? Vector3.Distance(tete.position, pied.position) : 1.5f;
                if (corps < 1.25f || corps > 1.85f) perso.transform.localScale *= 1.5f / corps;
            }

            var attente = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Project/Animation/Temoin1.controller");
            if (animateur != null && attente != null && animateur.runtimeAnimatorController != attente)
            {
                Undo.RecordObject(animateur, "Animer " + nom);
                animateur.runtimeAnimatorController = attente;
                animateur.applyRootMotion = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(animateur);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(perso.transform);
            LimiterTextures(perso);
            return Ajouter<ProceduralWalker>(perso);
        }

        // Textures 4096 × 4096 des personnages Mixamo : 1024 sur le Quest (même rendu dans le casque, 16 fois moins de mémoire)
        private static void LimiterTextures(GameObject perso, int taille = 1024)
        {
            var faites = new HashSet<string>();
            foreach (Renderer rendu in perso.GetComponentsInChildren<Renderer>(true))
            foreach (Material materiau in rendu.sharedMaterials)
            {
                if (materiau == null) continue;
                foreach (string propriete in materiau.GetTexturePropertyNames())
                {
                    Texture texture = materiau.GetTexture(propriete);
                    string chemin = texture != null ? AssetDatabase.GetAssetPath(texture) : null;
                    if (string.IsNullOrEmpty(chemin) || !faites.Add(chemin)) continue;
                    if (!(AssetImporter.GetAtPath(chemin) is TextureImporter importeur)) continue; // Texture intégrée au FBX : ignorée
                    TextureImporterPlatformSettings android = importeur.GetPlatformTextureSettings("Android");
                    if (android.overridden && android.maxTextureSize <= taille) continue;
                    android.overridden = true;
                    android.maxTextureSize = taille;
                    importeur.SetPlatformTextureSettings(android);
                    importeur.SaveAndReimport();
                }
            }
        }

        // --- 14. L'ambulancier prend le relais : il s'agenouille et fait le massage (animation apportée par Yohann) ---

        private const string CheminMassage = "Assets/_Project/Prefabs/Personnages/Ch16_nonPBR@Administering Cpr.fbx";
        private const string CheminAttente = "Assets/_Project/Animation/Ch16_nonPBR@Idle.fbx";
        private const string CheminControleurAmbulancier = "Assets/_Project/Animations/Ambulancier.controller";

        private static void InstallerRelaisAmbulancier(Scene scene, StringBuilder rapport)
        {
            var ambulancier = Trouver<Ambulancier>(scene);
            GameObject poitrine = TrouverParNom(scene, "PointCompression");
            GameObject joueur = TrouverParNom(scene, "PresDeLaVictime");
            if (ambulancier == null || ambulancier.personnage == null || poitrine == null || joueur == null
                || Clip(CheminMassage) == null || Clip(CheminAttente) == null)
            {
                rapport.AppendLine("- Ambulancier : personnage ou animation du massage (Yohann) introuvable, relais non installé.");
                return;
            }

            BoucleDouce(CheminMassage); // La fin de l'animation rejoint son début : pas de saut à chaque boucle
            AnimationClip massage = Clip(CheminMassage);
            RuntimeAnimatorController controleur = ControleurAmbulancier(Clip(CheminAttente), massage);

            Animator animateur = ambulancier.personnage.GetComponentInChildren<Animator>();
            if (animateur == null || animateur.avatar == null || !animateur.avatar.isHuman)
            {
                rapport.AppendLine("- Ambulancier : pas d'Animator humanoïde, relais non installé.");
                return;
            }
            if (animateur.runtimeAnimatorController != controleur || animateur.applyRootMotion)
            {
                Undo.RecordObject(animateur, "Animations de l'ambulancier");
                animateur.runtimeAnimatorController = controleur;
                animateur.applyRootMotion = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(animateur);
            }

            // Ses mains pendant le massage, par rapport à ses pieds : sa place à genoux en découle.
            // La mesure en édition n'est pas fiable d'un personnage à l'autre : si elle est absurde, on prend celle de l'animation
            // (mains à ~30 cm devant lui). En jeu, il ajuste de toute façon sa place pour poser les mains sur la poitrine.
            Vector3 mains = MainsPendantLeMassage(ambulancier.personnage.gameObject, massage);
            if (mains.z < 0.15f || mains.z > 0.6f) mains = new Vector3(0f, 0.3f, 0.32f);
            Vector3 point = poitrine.transform.position;
            Vector3 versJoueur = Vector3.ProjectOnPlane(joueur.transform.position - point, Vector3.up);
            if (versJoueur.sqrMagnitude < 0.0001f) versJoueur = Vector3.forward;
            // De l'autre côté de la victime, face au joueur : ses mains tombent sur la poitrine
            Quaternion rotation = Quaternion.LookRotation(versJoueur.normalized);
            Vector3 pieds = point - rotation * new Vector3(mains.x, 0f, mains.z);
            Transform arrivee = Point(scene, "ArriveeAmbulancier", pieds, point);
            Undo.RecordObject(arrivee, "Place de l'ambulancier");
            arrivee.rotation = rotation;

            Undo.RecordObject(ambulancier, "Ambulancier : relais");
            ambulancier.pointArrivee = arrivee;
            ambulancier.regarde = poitrine.transform;
            ambulancier.etatMassage = "Massage";
            EditorUtility.SetDirty(ambulancier);
            rapport.AppendLine($"- Ambulancier : à son arrivée, il s'agenouille et fait le massage (animation de Yohann), mains à {mains.z:0.00} m devant lui.");
        }

        private static AnimationClip Clip(string chemin) =>
            AssetDatabase.LoadAllAssetsAtPath(chemin).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));

        // « Loop Pose » : Unity raccorde la fin de l'animation à son début
        private static void BoucleDouce(string chemin)
        {
            var importeur = AssetImporter.GetAtPath(chemin) as ModelImporter;
            if (importeur == null) return;
            ModelImporterClipAnimation[] clips = importeur.clipAnimations;
            if (clips == null || clips.Length == 0) clips = importeur.defaultClipAnimations;
            bool change = false;
            foreach (ModelImporterClipAnimation c in clips)
            {
                if (c.loopTime && c.loopPose) continue;
                c.loopTime = true;
                c.loopPose = true;
                change = true;
            }
            if (!change) return;
            importeur.clipAnimations = clips;
            importeur.SaveAndReimport();
        }

        // Contrôleur de l'ambulancier : « Attente » (debout, animation des témoins) puis « Massage »
        private static RuntimeAnimatorController ControleurAmbulancier(AnimationClip attente, AnimationClip massage)
        {
            var controleur = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(CheminControleurAmbulancier);
            if (controleur == null)
            {
                controleur = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(CheminControleurAmbulancier);
                UnityEditor.Animations.AnimatorStateMachine machine = controleur.layers[0].stateMachine;
                UnityEditor.Animations.AnimatorState etatAttente = machine.AddState("Attente");
                etatAttente.motion = attente;
                UnityEditor.Animations.AnimatorState etatMassage = machine.AddState("Massage");
                etatMassage.motion = massage;
                machine.defaultState = etatAttente;
                AssetDatabase.SaveAssets();
            }
            return controleur;
        }

        // Position moyenne de ses mains pendant tout le massage (copie temporaire du personnage : la scène ne change pas)
        private static Vector3 MainsPendantLeMassage(GameObject personnage, AnimationClip massage)
        {
            GameObject copie = Object.Instantiate(personnage);
            copie.hideFlags = HideFlags.HideAndDontSave;
            copie.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var graphe = UnityEngine.Playables.PlayableGraph.Create("MesureMassage");
            try
            {
                Animator animateur = copie.GetComponentInChildren<Animator>();
                animateur.applyRootMotion = false;
                animateur.runtimeAnimatorController = null; // Sinon Unity mélange sa pose d'attente avec le massage (corps à l'envers)
                var sortie = UnityEngine.Animations.AnimationPlayableOutput.Create(graphe, "Animation", animateur);
                var lecture = UnityEngine.Animations.AnimationClipPlayable.Create(graphe, massage);
                sortie.SetSourcePlayable(lecture);
                Vector3 somme = Vector3.zero;
                const int mesures = 24;
                for (int i = 0; i < mesures; i++)
                {
                    lecture.SetTime(massage.length * i / mesures);
                    graphe.Evaluate();
                    Vector3 milieu = (animateur.GetBoneTransform(HumanBodyBones.LeftHand).position
                                      + animateur.GetBoneTransform(HumanBodyBones.RightHand).position) * 0.5f;
                    somme += copie.transform.InverseTransformPoint(milieu);
                }
                return somme / mesures;
            }
            finally
            {
                graphe.Destroy();
                Object.DestroyImmediate(copie);
            }
        }

        // --- 13. Le DEA dans sa borne, à l'entrée du parc ---

        // Comme dans la vraie vie, le DEA n'est pas par terre à côté de la victime : il est rangé dans une borne publique,
        // près de l'entrée du parc. Le passant court le chercher, contourne la victime et le pose à côté d'elle.
        private const float DistanceStationDEA = 9f; // Devant le point de départ, dans le parc : à une vingtaine de mètres de l'accident

        private static void InstallerStationDEA(Scene scene, StringBuilder rapport)
        {
            GameObject modeleDEA = TrouverParNom(scene, "DEA");
            GameObject piecesDEA = TrouverParNom(scene, "DEAInteractif");
            GameObject victime = TrouverParNom(scene, "Victime");
            var origine = Trouver<Unity.XR.CoreUtils.XROrigin>(scene);
            if (modeleDEA == null || victime == null || origine == null || !Limites(victime, out Bounds corps))
            {
                rapport.AppendLine("- Borne du DEA : DEA, victime ou joueur introuvable.");
                return;
            }
            PreparerParc(scene);
            Physics.SyncTransforms();

            Vector3 depart = origine.transform.position;
            Vector3 avant = Vector3.ProjectOnPlane(origine.transform.forward, Vector3.up).normalized;
            if (avant.sqrMagnitude < 0.01f) avant = Vector3.forward;
            Vector3 droite = Vector3.Cross(Vector3.up, avant);

            // La borne : créée une seule fois (on peut ensuite la déplacer à la main, elle reste où on la met)
            GameObject station = TrouverParNom(scene, "StationDEA");
            if (station != null && Vector3.Distance(Vector3.ProjectOnPlane(station.transform.position - corps.center, Vector3.up), Vector3.zero) < 10f)
            {
                // Trop près de la victime (l'accident a lieu devant le portail) : la borne va plus loin dans le parc
                Vector3 place = PlaceStationDEA(depart, avant, droite, corps.center);
                Vector3 versVictime = Vector3.ProjectOnPlane(corps.center - place, Vector3.up);
                Undo.RecordObject(station.transform, "Déplacer la borne du DEA");
                station.transform.SetPositionAndRotation(place, Quaternion.LookRotation(versVictime.sqrMagnitude > 0.01f ? versVictime : -avant));
                rapport.AppendLine($"- Borne du DEA déplacée plus loin dans le parc, à {Vector3.Distance(place, corps.center):0} m de la victime.");
            }
            if (station == null)
            {
                Vector3 place = PlaceStationDEA(depart, avant, droite, corps.center);
                Vector3 versVictime = Vector3.ProjectOnPlane(corps.center - place, Vector3.up);
                station = CreerStationDEA(scene, place, Quaternion.LookRotation(versVictime.sqrMagnitude > 0.01f ? versVictime : -avant));
                rapport.AppendLine($"- Borne du DEA créée à l'entrée du parc, à {Vector3.Distance(place, corps.center):0} m de la victime.");
            }

            // Le DEA (et ses électrodes, posées dessus) rangé sur l'étagère de la borne
            Transform etagere = station.transform.Find("Etagere");
            if (etagere != null && Limites(modeleDEA, out Bounds formeDEA))
            {
                float dessus = etagere.position.y + etagere.lossyScale.y * 0.5f;
                Vector3 cible = etagere.position + station.transform.forward * 0.02f;
                cible.y = dessus + formeDEA.extents.y + 0.005f;
                Vector3 deplacement = cible - formeDEA.center;
                if (deplacement.magnitude > 0.03f)
                {
                    foreach (GameObject objet in new[] { modeleDEA, piecesDEA })
                    {
                        if (objet == null) continue;
                        Undo.RecordObject(objet.transform, "DEA dans sa borne");
                        objet.transform.position += deplacement;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(objet.transform);
                    }
                    Physics.SyncTransforms();
                    rapport.AppendLine("- DEA rangé dans sa borne (il n'est plus par terre à côté de la victime).");
                }
            }

            // Le passant court jusqu'à la borne et revient, en contournant la victime
            Transform devant = Point(scene, "DevantStationDEA", station.transform.position + station.transform.forward * 0.6f, station.transform.position);
            var passant = Trouver<PassantDEA>(scene);
            if (passant != null && passant.personnage != null && passant.pointDepot != null)
            {
                Undo.RecordObject(passant, "Passant : chemin vers la borne");
                passant.borne = devant;
                Vector3 attente = passant.personnage.transform.position;
                // Entre la rue et le parc, il passe par le milieu du portail (plus à travers la grille)
                Vector3[] portailAller = ParLePortail(scene, attente, devant.position);
                Vector3[] portailRetour = ParLePortail(scene, devant.position, passant.pointDepot.position);
                passant.cheminAller = portailAller.Length == 2
                    ? Detour(attente, portailAller[0], corps).Concat(portailAller).ToArray()
                    : Detour(attente, devant.position, corps);
                passant.cheminRetour = portailRetour.Length == 2
                    ? portailRetour.Concat(Detour(portailRetour[1], passant.pointDepot.position, corps)).ToArray()
                    : Detour(devant.position, passant.pointDepot.position, corps);
                EditorUtility.SetDirty(passant);
                rapport.AppendLine($"- Passant : il court jusqu'à la borne {(portailAller.Length + portailRetour.Length > 0 ? "en passant par le milieu du portail" : "tout droit")} " +
                                   $"({passant.cheminAller.Length + passant.cheminRetour.Length} point(s) de passage, sans marcher sur la victime).");
            }

            // L'ambulancier arrive par l'entrée du parc (à côté de la borne), lui aussi en contournant la victime
            var ambulancier = Trouver<Ambulancier>(scene);
            if (ambulancier != null && ambulancier.pointArrivee != null)
            {
                Vector3 entree = depart + avant * (DistanceStationDEA + 3f) + Vector3.Project(station.transform.position - depart, droite) * 0.5f;
                Transform departAmbulancier = Point(scene, "DepartAmbulancier", entree, corps.center);
                Undo.RecordObject(ambulancier, "Ambulancier : arrivée par l'entrée");
                ambulancier.pointDepart = departAmbulancier;
                ambulancier.chemin = Detour(departAmbulancier.position, ambulancier.pointArrivee.position, corps);
                EditorUtility.SetDirty(ambulancier);
            }
        }

        // Au bord de l'allée, du côté de la victime : on cherche où le sol monte (bordure, herbe, mur ou poubelle)
        private static Vector3 PlaceStationDEA(Vector3 depart, Vector3 avant, Vector3 droite, Vector3 victime)
        {
            float cote = Vector3.Dot(victime - depart, droite) < 0f ? -1f : 1f;
            Vector3 ligne = depart + avant * DistanceStationDEA;
            float sol = HauteurParc(ligne.x, ligne.z, depart.y + 1.5f) ?? depart.y;
            float distance = 6f; // Si on ne trouve pas le bord de l'allée
            for (float d = 0.5f; d <= 10f; d += 0.1f)
            {
                Vector3 p = ligne + droite * (cote * d);
                float h = HauteurParc(p.x, p.z, sol + 2.5f) ?? sol;
                if (h > sol + 0.06f)
                {
                    distance = Mathf.Max(0.5f, d - 0.6f); // 60 cm avant le bord
                    break;
                }
            }
            Vector3 place = ligne + droite * (cote * distance);
            place.y = HauteurParc(place.x, place.z, sol + 0.5f) ?? sol;
            return place;
        }

        // Une borne publique de DEA : poteau, armoire verte ouverte avec une étagère, panneau « DEA » visible de loin.
        // Sa face avant (+Z) regarde l'allée et la victime.
        private static GameObject CreerStationDEA(Scene scene, Vector3 place, Quaternion rotation)
        {
            GameObject environnement = TrouverParNom(scene, "Environnement");
            GameObject station = CreerObjet("StationDEA", environnement != null ? environnement.transform : null, Vector3.zero);
            Undo.RecordObject(station.transform, "Placer la borne du DEA");
            station.transform.SetPositionAndRotation(place, rotation);

            Material vert = MateriauDecor("VertDEA", new Color(0f, 0.55f, 0.28f));
            Material gris = MateriauDecor("GrisPoteau", new Color(0.22f, 0.24f, 0.27f));
            Material blanc = MateriauDecor("BlancEtagere", new Color(0.92f, 0.93f, 0.92f));

            Bloc(station.transform, "Poteau", gris, new Vector3(0f, 1.1f, -0.13f), new Vector3(0.12f, 2.2f, 0.12f));
            Bloc(station.transform, "Fond", vert, new Vector3(0f, 1.17f, -0.05f), new Vector3(0.56f, 0.66f, 0.04f));
            Bloc(station.transform, "CoteGauche", vert, new Vector3(-0.265f, 1.17f, 0.07f), new Vector3(0.03f, 0.66f, 0.22f));
            Bloc(station.transform, "CoteDroit", vert, new Vector3(0.265f, 1.17f, 0.07f), new Vector3(0.03f, 0.66f, 0.22f));
            Bloc(station.transform, "Toit", vert, new Vector3(0f, 1.515f, 0.06f), new Vector3(0.6f, 0.03f, 0.27f));
            Bloc(station.transform, "Etagere", blanc, new Vector3(0f, 0.86f, 0.07f), new Vector3(0.5f, 0.04f, 0.22f));
            Bloc(station.transform, "Panneau", vert, new Vector3(0f, 1.95f, -0.05f), new Vector3(0.56f, 0.42f, 0.03f));

            // Texte blanc sur le panneau, du côté de l'allée (un texte se lit depuis l'arrière de son objet : demi-tour)
            TMPro.TMP_Text titre = CreerTexte(station.transform, "TexteDEA", new Vector2(0.5f, 0.22f), 3f);
            titre.transform.localPosition = new Vector3(0f, 2.02f, -0.032f);
            titre.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            titre.text = "DEA";
            titre.fontStyle = TMPro.FontStyles.Bold;
            titre.color = Color.white;
            TMPro.TMP_Text sousTitre = CreerTexte(station.transform, "TexteDefibrillateur", new Vector2(0.5f, 0.09f), 1f);
            sousTitre.transform.localPosition = new Vector3(0f, 1.82f, -0.032f);
            sousTitre.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            sousTitre.text = "Défibrillateur";
            sousTitre.color = Color.white;
            return station;
        }

        // Un bloc de la borne : solide (l'étagère porte le DEA), ombres comprises
        private static void Bloc(Transform parent, string nom, Material materiau, Vector3 position, Vector3 taille)
        {
            GameObject bloc = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(bloc, "Créer " + nom);
            bloc.name = nom;
            bloc.transform.SetParent(parent, false);
            bloc.transform.localPosition = position;
            bloc.transform.localScale = taille;
            bloc.GetComponent<Renderer>().sharedMaterial = materiau;
        }

        private static Material MateriauDecor(string nom, Color couleur)
        {
            const string dossier = "Assets/_Project/Materials/Decor";
            string chemin = $"{dossier}/{nom}.mat";
            var materiau = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (materiau != null) return materiau;

            if (!AssetDatabase.IsValidFolder(dossier)) AssetDatabase.CreateFolder("Assets/_Project/Materials", "Decor");
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            materiau = new Material(shader) { name = nom };
            if (materiau.HasProperty("_BaseColor")) materiau.SetColor("_BaseColor", couleur);
            materiau.color = couleur;
            if (materiau.HasProperty("_Smoothness")) materiau.SetFloat("_Smoothness", 0.35f);
            AssetDatabase.CreateAsset(materiau, chemin);
            return materiau;
        }

        // Le passage du portail : côté rue (90 cm devant), puis côté parc (1,2 m derrière), si on va de la rue au parc ;
        // l'inverse si on va du parc à la rue ; rien si les deux points sont du même côté du mur
        private static Vector3[] ParLePortail(Scene scene, Vector3 depuis, Vector3 vers)
        {
            Rue? trouvee = TrouverRue(scene);
            if (trouvee == null) return new Vector3[0];
            Rue rue = trouvee.Value;
            Vector3 rueCote = rue.portail + rue.dehors * 0.9f, parcCote = rue.portail - rue.dehors * 1.2f;
            float a = Vector3.Dot(depuis - rue.portail, rue.dehors), b = Vector3.Dot(vers - rue.portail, rue.dehors);
            if (a > 0f && b < 0f) return new[] { rueCote, parcCote };
            if (a < 0f && b > 0f) return new[] { parcCote, rueCote };
            return new Vector3[0];
        }

        // Le chemin d'un personnage sans marcher sur la victime : tout droit si possible,
        // sinon un détour par un ou deux coins autour de son corps (avec une marge de 50 cm)
        private static Vector3[] Detour(Vector3 depart, Vector3 arrivee, Bounds victime)
        {
            const float marge = 0.5f;
            var zone = new Rect(victime.min.x - marge, victime.min.z - marge, victime.size.x + 2f * marge, victime.size.z + 2f * marge);
            if (!Traverse(depart, arrivee, zone)) return new Vector3[0];

            float y = depart.y;
            var coins = new[]
            {
                new Vector3(zone.xMin - 0.15f, y, zone.yMin - 0.15f), new Vector3(zone.xMin - 0.15f, y, zone.yMax + 0.15f),
                new Vector3(zone.xMax + 0.15f, y, zone.yMax + 0.15f), new Vector3(zone.xMax + 0.15f, y, zone.yMin - 0.15f)
            };
            Vector3[] meilleur = null;
            float plusCourt = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                // Un coin
                if (!Traverse(depart, coins[i], zone) && !Traverse(coins[i], arrivee, zone))
                {
                    float longueur = Vector3.Distance(depart, coins[i]) + Vector3.Distance(coins[i], arrivee);
                    if (longueur < plusCourt) { plusCourt = longueur; meilleur = new[] { coins[i] }; }
                }
                // Deux coins voisins (on longe un côté du corps)
                foreach (int j in new[] { (i + 1) % 4, (i + 3) % 4 })
                {
                    if (Traverse(depart, coins[i], zone) || Traverse(coins[j], arrivee, zone)) continue;
                    float longueur = Vector3.Distance(depart, coins[i]) + Vector3.Distance(coins[i], coins[j]) + Vector3.Distance(coins[j], arrivee);
                    if (longueur < plusCourt) { plusCourt = longueur; meilleur = new[] { coins[i], coins[j] }; }
                }
            }
            return meilleur ?? new Vector3[0];
        }

        // Le segment passe-t-il sur la zone de la victime ? (sans compter les 80 cm autour d'un bout qui serait dedans :
        // le point de dépôt est juste à côté d'elle)
        private static bool Traverse(Vector3 a, Vector3 b, Rect zone)
        {
            var pa = new Vector2(a.x, a.z);
            var pb = new Vector2(b.x, b.z);
            bool aDedans = zone.Contains(pa), bDedans = zone.Contains(pb);
            float longueur = Vector2.Distance(pa, pb);
            int pas = Mathf.Max(2, Mathf.CeilToInt(longueur / 0.05f));
            for (int k = 0; k <= pas; k++)
            {
                Vector2 p = Vector2.Lerp(pa, pb, k / (float)pas);
                if (aDedans && Vector2.Distance(p, pa) < 0.8f) continue;
                if (bDedans && Vector2.Distance(p, pb) < 0.8f) continue;
                if (zone.Contains(p)) return true;
            }
            return false;
        }

        // Le vrai menu au poignet : celui qui est relié au menu. Les copies vides (ajoutées par erreur) sont retirées.
        private static WristMenuController MenuPoignet(Scene scene)
        {
            WristMenuController vrai = null;
            foreach (WristMenuController menu in TrouverTous<WristMenuController>(scene))
            {
                if (menu.wristMenu != null)
                {
                    if (vrai == null) vrai = menu;
                    continue;
                }
                try
                {
                    Undo.DestroyObjectImmediate(menu);
                    Debug.Log("[Installation] Script de menu au poignet vide retiré (il était en double).");
                }
                catch (System.Exception)
                {
                    Undo.RecordObject(menu, "Désactiver le menu vide");
                    menu.enabled = false; // Venait d'un prefab : on le désactive seulement
                }
            }
            return vrai;
        }

        private static T Ajouter<T>(GameObject objet) where T : Component
        {
            T composant = objet.GetComponent<T>();
            if (composant == null) composant = Undo.AddComponent<T>(objet);
            return composant;
        }

        // --- Outils ---

        private static T Trouver<T>(Scene scene) where T : Component
        {
            foreach (GameObject racine in scene.GetRootGameObjects())
            {
                T composant = racine.GetComponentInChildren<T>(true);
                if (composant != null) return composant;
            }
            return null;
        }

        private static List<T> TrouverTous<T>(Scene scene) where T : Component
        {
            var resultats = new List<T>();
            foreach (GameObject racine in scene.GetRootGameObjects())
                resultats.AddRange(racine.GetComponentsInChildren<T>(true));
            return resultats;
        }

        private static void Message(string texte)
        {
            EditorUtility.DisplayDialog("Premiers Gestes", texte, "OK");
        }
    }
}
