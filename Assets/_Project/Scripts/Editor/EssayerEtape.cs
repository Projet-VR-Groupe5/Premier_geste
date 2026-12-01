using System.Reflection;
using PremiersGestes.Interactions;
using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PremiersGestes.EditorTools
{
    /// <summary>
    /// Menu « Premiers Gestes → Essayer directement → … » : lance le jeu directement à une étape,
    /// sans refaire les précédentes (l'accident est déjà arrivé, le joueur est à côté de la victime).
    /// - Avec le casque branché (Quest Link) : on fait les gestes soi-même, avec ses mains ou les manettes.
    /// - Sans casque : une vue « par les yeux du joueur » regarde la poitrine ; pour la RCR, les mains croisées
    ///   appuient toutes seules au bon rythme et chaque compression est comptée (compteur, jauge, chance de survie).
    /// Ne modifie pas la scène : tout se passe en mode Play.
    /// </summary>
    public static class EssayerEtape
    {
        private const string Cle = "PremiersGestes.EssayerEtape";
        private const float Rythme = 110f; // Compressions par minute de la démonstration

        private static ScenarioStepId etapeVoulue;
        private static double attente;
        private static Camera cameraYeux;
        private static MainsRCR mainsDemo;
        private static CompteurCompressions compteurDemo;
        private static int dernierCycle;

        [MenuItem("Premiers Gestes/Essayer directement/Massage cardiaque (RCR)", priority = 20)]
        private static void EssayerRCR() => Lancer(ScenarioStepId.Cpr);

        [MenuItem("Premiers Gestes/Essayer directement/Défibrillateur (DEA)", priority = 21)]
        private static void EssayerDEA() => Lancer(ScenarioStepId.Aed);

        private static void Lancer(ScenarioStepId etape)
        {
            if (SceneManager.GetActiveScene().name != "Main")
            {
                EditorUtility.DisplayDialog("Premiers Gestes", "Ouvre la scène Main avant d'essayer une étape.", "OK");
                return;
            }
            if (!EditorApplication.isPlaying) AssetDatabase.Refresh(); // Fait voir à Unity les scripts modifiés
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorUtility.DisplayDialog("Premiers Gestes", "Unity prépare encore les scripts (rond qui tourne en bas à droite). Attends la fin, puis relance ce menu.", "OK");
                return;
            }
            if (EditorApplication.isPlaying)
            {
                Preparer(etape);
                return;
            }
            SessionState.SetInt(Cle, (int)etape);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Initialiser()
        {
            EditorApplication.playModeStateChanged += etat =>
            {
                if (etat == PlayModeStateChange.EnteredPlayMode)
                {
                    int etape = SessionState.GetInt(Cle, -1);
                    SessionState.EraseInt(Cle);
                    if (etape >= 0) Preparer((ScenarioStepId)etape);
                }
                else if (etat == PlayModeStateChange.ExitingPlayMode)
                {
                    Arreter();
                }
            };
        }

        // Le jeu doit d'abord démarrer (le scénario se met à l'accueil dans Start) : on attend une demi-seconde
        private static void Preparer(ScenarioStepId etape)
        {
            Arreter();
            etapeVoulue = etape;
            attente = EditorApplication.timeSinceStartup + 0.5;
            EditorApplication.update += AttendreLeDemarrage;
        }

        private static void AttendreLeDemarrage()
        {
            if (!EditorApplication.isPlaying) { Arreter(); return; }
            if (EditorApplication.timeSinceStartup < attente || ScenarioManager.Instance == null) return;
            EditorApplication.update -= AttendreLeDemarrage;
            Aller(etapeVoulue);
        }

        private static void Aller(ScenarioStepId etape)
        {
            ModeJeu.Choisir(Mode.Guide);
            ScenarioManager.Instance.GoToStep(etape); // L'accident passe directement à « après » ; à la RCR, le joueur s'agenouille
            PresDeLaVictime();

            // Comme dans une vraie partie : pendant la RCR, le passant est déjà parti chercher le DEA ;
            // à l'étape DEA, il l'a déjà apporté à côté de la victime
            var passant = Object.FindAnyObjectByType<PremiersGestes.Characters.PassantDEA>();
            if (passant != null)
            {
                if (etape == ScenarioStepId.Cpr) passant.Envoyer();
                else if (etape == ScenarioStepId.Aed) passant.LivrerMaintenant();
            }

            bool casque = UnityEngine.XR.XRSettings.isDeviceActive;
            string aide;
            if (casque)
            {
                aide = etape == ScenarioStepId.Cpr
                    ? "Tu es à genoux à côté de la victime. Pose tes mains l'une sur l'autre au centre de sa poitrine et appuie fort et vite (30 compressions)."
                    : "Tu es à côté de la victime, le DEA est posé près d'elle. Prends les électrodes et pose-les sur sa poitrine.";
            }
            else
            {
                VueDesYeux();
                if (etape == ScenarioStepId.Cpr)
                {
                    DemarrerDemonstration();
                    aide = "Sans casque : les mains appuient toutes seules (110 par minute) et chaque compression compte. Après 30, on passe au DEA (F10 : poser les électrodes, puis F10 : choc).";
                }
                else
                {
                    aide = "Sans casque : F10 pose les électrodes, puis F10 donne le choc quand le DEA le demande.";
                }
            }
            Debug.Log($"[Essayer directement] Étape {NomsEtapes.Nom(etape)}. {aide}");
            Notifier(aide.Replace(". ", ".\n").Replace(" (", "\n("));
        }

        // À genoux à côté de la victime, tourné vers sa poitrine (comme après une téléportation sur le disque bleu)
        private static void PresDeLaVictime()
        {
            var origine = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            var compteur = Object.FindAnyObjectByType<CompteurCompressions>();
            GameObject ancre = GameObject.Find("PresDeLaVictime");
            if (origine == null || origine.Camera == null || compteur == null || compteur.pointCompression == null || ancre == null) return;

            Vector3 versPoitrine = Vector3.ProjectOnPlane(compteur.pointCompression.position - ancre.transform.position, Vector3.up);
            if (versPoitrine.sqrMagnitude > 0.0001f) origine.MatchOriginUpCameraForward(Vector3.up, versPoitrine.normalized);
            float hauteurYeux = origine.Camera.transform.position.y - origine.transform.position.y;
            Vector3 sol = ancre.transform.position;
            origine.MoveCameraToWorldLocation(new Vector3(sol.x, sol.y + hauteurYeux, sol.z));
            Physics.SyncTransforms();
        }

        // Sans casque, la vue Game regarde droit devant : une caméra à la place des yeux regarde la poitrine.
        // Elle ne s'affiche que dans la vue Game (jamais dans un casque).
        private static void VueDesYeux()
        {
            Camera tete = Camera.main;
            var compteur = Object.FindAnyObjectByType<CompteurCompressions>();
            if (tete == null || compteur == null || compteur.pointCompression == null) return;

            cameraYeux = new GameObject("CameraEssai").AddComponent<Camera>();
            cameraYeux.depth = tete.depth + 10f;
            cameraYeux.nearClipPlane = 0.02f;
            cameraYeux.fieldOfView = 70f;
            cameraYeux.stereoTargetEye = StereoTargetEyeMask.None;
            Vector3 oeil = tete.transform.position;
            cameraYeux.transform.SetPositionAndRotation(oeil, Quaternion.LookRotation(compteur.pointCompression.position - oeil));
        }

        private static void DemarrerDemonstration()
        {
            mainsDemo = Object.FindAnyObjectByType<MainsRCR>();
            compteurDemo = Object.FindAnyObjectByType<CompteurCompressions>();
            if (mainsDemo == null || compteurDemo == null) return;
            mainsDemo.forcerAffichage = true;
            mainsDemo.demonstration = true;
            dernierCycle = Cycle();
            EditorApplication.update += Demonstration;
        }

        // Une compression est comptée chaque fois que les mains de la démonstration sont tout en bas
        private static void Demonstration()
        {
            if (!EditorApplication.isPlaying || compteurDemo == null || ScenarioManager.Instance == null
                || ScenarioManager.Instance.CurrentStep != ScenarioStepId.Cpr)
            {
                ArreterDemonstration(); // 30 compressions faites : le scénario est passé au DEA
                return;
            }
            int cycle = Cycle();
            if (cycle == dernierCycle) return;
            dernierCycle = cycle;
            MethodInfo compter = typeof(CompteurCompressions).GetMethod("CompterCompression", BindingFlags.Instance | BindingFlags.NonPublic);
            compter?.Invoke(compteurDemo, new object[] { compteurDemo.profondeurCible });
        }

        // Les mains de la démonstration sont en bas quand Time.time × rythme tombe sur un demi-tour (voir MainsRCR)
        private static int Cycle() => Mathf.FloorToInt(Time.time * Rythme / 60f + 0.5f);

        private static void ArreterDemonstration()
        {
            EditorApplication.update -= Demonstration;
            if (mainsDemo != null)
            {
                mainsDemo.forcerAffichage = false;
                mainsDemo.demonstration = false;
            }
            mainsDemo = null;
            compteurDemo = null;
        }

        private static void Arreter()
        {
            EditorApplication.update -= AttendreLeDemarrage;
            ArreterDemonstration();
            if (cameraYeux != null) Object.Destroy(cameraYeux.gameObject);
            cameraYeux = null;
        }

        // Petit message en surimpression dans la vue Game
        private static void Notifier(string texte)
        {
            System.Type typeGame = System.Type.GetType("UnityEditor.GameView,UnityEditor");
            if (typeGame == null) return;
            EditorWindow vue = EditorWindow.GetWindow(typeGame, false, null, false);
            if (vue != null) vue.ShowNotification(new GUIContent(texte), 8f);
        }
    }
}
