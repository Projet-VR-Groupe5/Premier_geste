using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using PremiersGestes.Characters;
using PremiersGestes.Interactions;
using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PremiersGestes.EditorTools
{
    /// <summary>
    /// Menu « Premiers Gestes → Tester le scénario automatiquement ».
    /// Lance le jeu, joue tout le scénario à la place du joueur (accueil, 5 gestes, passant, fin, retour à l'accueil,
    /// mode Examen), contrôle le résultat de chaque étape, puis écrit Logs/Controle/test_scenario.txt.
    /// Ne modifie pas la scène : tout se passe en mode Play.
    /// </summary>
    public static class TestScenarioAuto
    {
        private const string Cle = "PremiersGestes.TestAuto";

        private class Etape
        {
            public string nom;
            public Action action;
            public Func<bool> condition;
            public float delaiMax;
            public bool information; // Échec non bloquant : seulement signalé
        }

        private static List<Etape> etapes;
        private static int index;
        private static bool actionFaite;
        private static float debut;
        private static StringBuilder rapport;
        private static int reussies, ratees;
        private static readonly List<string> erreurs = new List<string>();
        private static string precision; // Ce qui a coincé à la dernière vérification (écrit dans le rapport en cas d'échec)

        // Positions de départ, pour vérifier la remise à zéro
        private static Vector3 departDEA, departPassant, departJoueur;

        // Option gifles : le choix du joueur est remis comme avant à la fin du test
        private static bool giflesAvant, teteBougee;
        private static Quaternion teteAvantGifle;
        private static float hauteurVueAvant;

        // Démonstration de la RCR : caméra temporaire et position la plus basse des mains
        private static Camera cameraDemo;
        private static float plusBas;

        [MenuItem("Premiers Gestes/Tester le scénario automatiquement", priority = 2)]
        private static void Lancer()
        {
            if (SceneManager.GetActiveScene().name != "Main")
            {
                EditorUtility.DisplayDialog("Premiers Gestes", "Ouvre la scène Main avant de lancer le test.", "OK");
                return;
            }
            if (!EditorApplication.isPlaying) AssetDatabase.Refresh(); // Fait voir à Unity les scripts modifiés (sinon le menu tournerait avec l'ancienne version)
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorUtility.DisplayDialog("Premiers Gestes", "Unity prépare encore les scripts (rond qui tourne en bas à droite). Attends la fin, puis relance ce menu.", "OK");
                return;
            }
            if (EditorApplication.isPlaying)
            {
                Demarrer();
                return;
            }
            SessionState.SetBool(Cle, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Initialiser()
        {
            EditorApplication.playModeStateChanged += etat =>
            {
                if (etat == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Cle, false))
                {
                    SessionState.SetBool(Cle, false);
                    Demarrer();
                }
            };
        }

        private static void Demarrer()
        {
            rapport = new StringBuilder();
            rapport.AppendLine($"=== Test automatique du scénario — {DateTime.Now:yyyy-MM-dd HH:mm}");
            reussies = ratees = 0;
            erreurs.Clear();
            giflesAvant = GifleVisage.Activee;
            GifleVisage.Activee = false; // Le test part de l'option désactivée
            Application.logMessageReceived -= SurMessage;
            Application.logMessageReceived += SurMessage;
            etapes = Construire();
            index = 0;
            actionFaite = false;
            debut = (float)EditorApplication.timeSinceStartup;
            EditorApplication.update -= Avancer;
            EditorApplication.update += Avancer;
        }

        private static void SurMessage(string message, string pile, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error)
                erreurs.Add($"{type} : {message.Split('\n')[0]}");
        }

        private static void Avancer()
        {
            if (!EditorApplication.isPlaying)
            {
                Terminer("Le mode Play a été arrêté avant la fin du test.");
                return;
            }
            if (index >= etapes.Count)
            {
                Terminer(null);
                return;
            }

            Etape e = etapes[index];
            float maintenant = (float)EditorApplication.timeSinceStartup;
            if (!actionFaite)
            {
                actionFaite = true;
                debut = maintenant;
                try { e.action?.Invoke(); }
                catch (Exception erreur) { Noter(e, false, "action impossible : " + erreur.Message); Suivante(); return; }
            }

            bool ok;
            precision = null;
            try { ok = e.condition == null || e.condition(); }
            catch (Exception erreur) { Noter(e, false, "vérification impossible : " + erreur.Message); Suivante(); return; }

            if (ok) { Noter(e, true, $"{maintenant - debut:0.0} s"); Suivante(); }
            else if (maintenant - debut > e.delaiMax)
            {
                Noter(e, false, $"pas obtenu après {e.delaiMax:0} s" + (precision != null ? $" ({precision})" : ""));
                Suivante();
            }
        }

        private static void Suivante()
        {
            index++;
            actionFaite = false;
        }

        private static void Noter(Etape e, bool ok, string detail)
        {
            if (ok) reussies++;
            else if (!e.information) ratees++;
            string marque = ok ? "OK  " : e.information ? "INFO" : "ÉCHEC";
            rapport.AppendLine($"[{marque}] {e.nom} — {detail}");
        }

        private static void Terminer(string raison)
        {
            EditorApplication.update -= Avancer;
            CacherLaPoitrine();
            GifleVisage.Activee = giflesAvant; // L'option revient comme le joueur l'avait choisie
            Application.logMessageReceived -= SurMessage;
            if (raison != null) rapport.AppendLine("ARRÊT : " + raison);
            rapport.AppendLine();
            rapport.AppendLine($"Résultat : {reussies} réussie(s), {ratees} échec(s).");
            rapport.AppendLine($"Erreurs Unity pendant le test : {erreurs.Count}");
            foreach (string erreur in erreurs) rapport.AppendLine("   " + erreur);

            string dossier = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Controle"));
            Directory.CreateDirectory(dossier);
            File.WriteAllText(Path.Combine(dossier, "test_scenario.txt"), rapport.ToString(), Encoding.UTF8);
            Debug.Log("[Test automatique]\n" + rapport);

            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            EditorUtility.DisplayDialog("Premiers Gestes",
                (raison != null ? "Test interrompu : " + raison + "\n\n" : "") +
                $"Test terminé : {reussies} réussie(s), {ratees} échec(s), {erreurs.Count} erreur(s) Unity.\n\nDis à Claude « c'est fait ».", "OK");
        }

        // --- Le scénario joué étape par étape ---

        private static List<Etape> Construire()
        {
            var liste = new List<Etape>();
            void Ajouter(string nom, Action action, Func<bool> condition, float delai = 3f, bool information = false)
                => liste.Add(new Etape { nom = nom, action = action, condition = condition, delaiMax = delai, information = information });

            ScenarioManager Scenario() => ScenarioManager.Instance;
            bool A(ScenarioStepId etape) => Scenario() != null && Scenario().CurrentStep == etape;

            Ajouter("Démarrage : le jeu tourne", null, () => (float)EditorApplication.timeSinceStartup - debut > 1.5f, 5f);
            Ajouter("Déplacements : pas de saut (bouton A)", null, () => Array.TrueForAll(Comportements("JumpProvider"), c => !c.enabled));
            Ajouter("Déplacements : pas de gravité (on ne tombe pas à travers le parc)", null, () =>
                Array.TrueForAll(Comportements("GravityProvider"), c => !Booleen(c, "m_UseGravity")) && Array.TrueForAll(Comportements("DynamicMoveProvider"), c => !Booleen(c, "m_UseGravity")));
            Ajouter("Déplacements : marcher au joystick gauche, téléportation au joystick droit", null, () =>
            {
                var gestionnaires = Comportements("ControllerInputActionManager");
                return gestionnaires.Length == 2 && Array.TrueForAll(gestionnaires, c => Booleen(c, "m_SmoothMotionEnabled") == c.gameObject.name.Contains("Left"));
            });
            Ajouter("Déplacements : vitesse de marche", null, () => Array.TrueForAll(Comportements("DynamicMoveProvider"), c => new SerializedObject(c).FindProperty("m_MoveSpeed").floatValue <= 1.6f));
            Ajouter("Mains : suivi des mains activé pour le Quest", null, () =>
            {
                var reglages = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
                var suivi = reglages != null ? reglages.GetFeature<UnityEngine.XR.Hands.OpenXR.HandTracking>() : null;
                return suivi != null && suivi.enabled;
            });
            Ajouter("Mains : vraies mains prêtes (2 mains, 26 articulations chacune)", null, () =>
            {
                var pilotes = Object.FindObjectsByType<UnityEngine.XR.Hands.XRHandSkeletonDriver>(FindObjectsInactive.Include);
                return pilotes.Length == 2 && Array.TrueForAll(pilotes, p => p.jointTransformReferences != null && p.jointTransformReferences.Count == 26 && p.rootTransform != null);
            });
            Ajouter("Mains : reliées au compteur de RCR", null, () => { var c = Composant<CompteurCompressions>(); return c.mainsSuivies != null && c.mainsSuivies.Length == 2 && Array.TrueForAll(c.mainsSuivies, m => m != null); });
            Ajouter("Mains : mains croisées cachées hors RCR", null, () => { var m = Composant<MainsRCR>(); return m != null && !m.Visible; });
            Ajouter("Accueil : étape Welcome", () =>
            {
                departDEA = Position("DEA");
                var passant = Composant<PassantDEA>();
                departPassant = passant != null && passant.personnage != null ? passant.personnage.transform.position : Vector3.zero;
                var genoux = Composant<KneelHeightAdjuster>();
                hauteurVueAvant = genoux != null && genoux.cameraOffset != null ? genoux.cameraOffset.localPosition.y : 0f;
            }, () => A(ScenarioStepId.Welcome));
            Ajouter("Accueil : le DEA est rangé dans sa borne, loin de la victime", null, () =>
            {
                var apporter = Composant<ApporterDEA>();
                if (apporter == null || apporter.modeleDEA == null || apporter.positionCible == null) return false;
                Renderer[] rendus = apporter.modeleDEA.GetComponentsInChildren<Renderer>();
                Vector3 centre = rendus.Length > 0 ? rendus[0].bounds.center : apporter.modeleDEA.position;
                return Vector3.Distance(Plat(centre), Plat(apporter.positionCible.position)) > 8f && centre.y > apporter.positionCible.position.y + 0.5f;
            });
            Ajouter("Accueil : le téléphone est rangé et caché (il ne sert qu'à l'étape Alerter)", null, () => { var p = Composant<TelephonePoche>(); return p != null && !p.Visible; });
            Ajouter("Accueil : bilan caché", null, () => { var b = Composant<BilanController>(); return b != null && !b.panneau.activeSelf; });
            Ajouter("Accueil : ambulancier caché", null, () => { var a = Composant<Ambulancier>(); return a != null && a.personnage != null && !a.personnage.gameObject.activeSelf; });
            Ajouter("Accueil : repères cachés", null, () => !Actif("Danger_1/Repere"));
            Ajouter("Montre : écran affiché", null, () => { var t = Texte("EcranMontre"); return t != null && t.gameObject.activeInHierarchy && t.text.Length > 0; });

            Ajouter("Accueil : le piéton est debout près du portail, la voiture attend au loin", null, () =>
            {
                var a = Composant<AccidentVoiture>();
                return a != null && !a.Termine && Vector3.Angle(a.victime.up, Vector3.up) < 10f
                       && Vector3.Distance(a.voiture.position, a.departVoiture.position) < 0.1f && !a.conducteur.gameObject.activeSelf;
            }, 2f);
            Ajouter("Accueil : le panneau des consignes est caché (le panneau d'entraînement dit quoi faire)", null, () =>
                !Actif("PanneauConsignes/SupportPanneau") && !Actif("PanneauConsignes/TexteConsigne") && Actif("CanvasEntrainement"));
            Ajouter("Accueil : rien devant le joueur (aucun panneau ni bloc à moins de 25° de l'axe du regard, sur 6 m)", null, () =>
            {
                List<string> genants = ObjetsDevantLeRegard(25f, 6f);
                precision = genants.Count > 0 ? "devant : " + string.Join(", ", genants) : null;
                return genants.Count == 0;
            });
            Ajouter("Photo en jeu : ce que voit le joueur au départ (Logs/Controle/19_jeu_depart.png)", null, () =>
            {
                var origine = Composant<Unity.XR.CoreUtils.XROrigin>();
                Camera cam = Camera.main;
                Vector3 avant = Plat(origine.transform.forward).normalized;
                ControleScene.Photo("19_jeu_depart", cam.transform.position, Quaternion.LookRotation(avant));
                return true;
            });
            Ajouter("Commencer (mode Guidé)", () =>
            {
                departJoueur = Plat(Camera.main.transform.position);
                Composant<WristMenuController>().Commencer();
            }, () => A(ScenarioStepId.SecureArea) && !ModeJeu.EstExamen);
            Ajouter("Commencer : fondu au noir, puis le joueur est dans le parc près du portail, face à la rue (accident à moins de 12 m)", null, () =>
            {
                var placer = Composant<PlacerJoueur>();
                Camera cam = Camera.main;
                if (placer == null || placer.pointScenario == null || cam == null) return false;
                Vector3 impact = Position("SonImpact");
                float ecart = Vector3.Distance(Plat(cam.transform.position), Plat(placer.pointScenario.position));
                float distance = Vector3.Distance(Plat(cam.transform.position), Plat(impact));
                float angle = Vector3.Angle(Plat(cam.transform.forward), Plat(impact - cam.transform.position));
                precision = $"écart avec sa place {ecart:0.00} m, accident à {distance:0.0} m, regard à {angle:0}° de l'accident, fondu {(FonduFini() ? "fini" : "en cours")}";
                return ecart < 0.15f && distance < 12f && angle < 15f && FonduFini();
            }, 3f);
            Ajouter("Sécuriser : aucun panneau entre le joueur et l'accident", null, () =>
            {
                Camera cam = Camera.main;
                Vector3 versAccident = Position("SonImpact") - cam.transform.position;
                List<string> genants = ObjetsDevantLeRegard(25f, Plat(versAccident).magnitude + 2f, versAccident, true);
                precision = genants.Count > 0 ? "devant : " + string.Join(", ", genants) : null;
                return genants.Count == 0;
            });
            Ajouter("Sécuriser : les consignes sont sur le côté, lisibles en tournant la tête", null, () =>
            {
                Camera cam = Camera.main;
                Transform support = Chercher("PanneauConsignes/SupportPanneau");
                if (cam == null || support == null || !support.gameObject.activeInHierarchy) return false;
                Vector3 versPanneau = support.position - cam.transform.position;
                float angle = Vector3.Angle(Plat(cam.transform.forward), Plat(versPanneau));
                float face = Vector3.Dot(Plat(support.forward).normalized, Plat(versPanneau).normalized); // 1 = bien en face
                precision = $"à {angle:0}° du regard, à {Plat(versPanneau).magnitude:0.0} m, face {face:0.00}";
                return angle > 45f && angle < 110f && Plat(versPanneau).magnitude < 5f && face > 0.7f;
            });
            Ajouter("Photo en jeu : ce que voit le joueur quand il commence (Logs/Controle/19_jeu_commencer.png)", null, () =>
            {
                Camera cam = Camera.main;
                ControleScene.Photo("19_jeu_commencer", cam.transform.position, Quaternion.LookRotation(Plat(cam.transform.forward)));
                ControleScene.Photo("19_jeu_commencer_consignes", cam.transform.position, Quaternion.LookRotation(Quaternion.AngleAxis(70f, Vector3.up) * Plat(cam.transform.forward)));
                return true;
            });
            Ajouter("Panneaux : le panneau d'entraînement disparaît, les consignes vont près de l'accident", null, () =>
            {
                var a = Composant<AccidentVoiture>();
                Transform support = Chercher("PanneauConsignes/SupportPanneau") ?? Chercher("PanneauConsignes");
                return !Actif("CanvasEntrainement") && !Actif("SupportEntrainement") && Actif("PanneauConsignes/SupportPanneau")
                       && support != null && Vector3.Distance(Plat(support.position), Plat(a.departVictime.position)) < 12f;
            }, 2f);
            Ajouter("Accident : la voiture renverse le piéton (au sol sur la chaussée, voiture arrêtée, conductrice sortie)", null, () =>
            {
                var a = Composant<AccidentVoiture>();
                return a.Termine && Vector3.Angle(a.victime.up, Vector3.up) > 60f
                       && Vector3.Distance(a.voiture.position, a.arretVoiture.position) < 0.1f && a.conducteur.gameObject.activeSelf;
            }, 15f);
            Ajouter("Accident : les passants s'approchent", null, () =>
            {
                var a = Composant<AccidentVoiture>();
                for (int i = 0; i < a.badauds.Length; i++)
                    if (Vector3.Distance(Plat(a.badauds[i].transform.position), Plat(a.placesBadauds[i].position)) > 0.3f) return false;
                return true;
            }, 15f);
            Ajouter("Photo en jeu : l'accident vu par le joueur (Logs/Controle/19_jeu_vue_accident.png)", null, () =>
            {
                Camera cam = Camera.main;
                Vector3 victime = Composant<CompteurCompressions>().pointCompression.position;
                ControleScene.Photo("19_jeu_vue_accident", cam.transform.position, Quaternion.LookRotation(victime + Vector3.up * 0.8f - cam.transform.position));
                return true;
            });
            Ajouter("Accident : les passants et la conductrice sont debout (tête au-dessus du bassin)", null, () =>
            {
                var a = Composant<AccidentVoiture>();
                var personnes = new List<ProceduralWalker>(a.badauds) { a.conducteur };
                foreach (ProceduralWalker p in personnes)
                {
                    Animator anim = p != null ? p.GetComponentInChildren<Animator>() : null;
                    if (anim == null || anim.GetBoneTransform(HumanBodyBones.Head) == null) continue;
                    if (anim.GetBoneTransform(HumanBodyBones.Head).position.y < anim.GetBoneTransform(HumanBodyBones.Hips).position.y + 0.3f) return false;
                }
                return true;
            }, 2f);
            Ajouter("Photo en jeu : la scène de l'accident (Logs/Controle/19_jeu_accident.png)", null, () =>
            {
                var a = Composant<AccidentVoiture>();
                Vector3 v = a.victime.position;
                Vector3 tete = Vector3.ProjectOnPlane(a.victime.up, Vector3.up).normalized; // Couchée : vers sa tête (le trottoir)
                Vector3 sens = a.arretVoiture.forward;
                Vector3 oeil = v + tete * 4.5f - sens * 2f + Vector3.up * 1.7f;
                ControleScene.Photo("19_jeu_accident", oeil, Quaternion.LookRotation(v + sens * 2.5f - oeil));
                return true;
            });
            Ajouter("Sécuriser : repères jaunes visibles", null, () => Actif("Danger_1/Repere"));
            Ajouter("Sécuriser : regarder les 3 dangers", () => Appeler(Composant<VerifierZone>(), "TestToutRegarder"), () => A(ScenarioStepId.CheckVictim));
            Ajouter("Vérifier : toucher l'épaule", () => Composant<ValiderEtapeInteraction>().Valider(), () => A(ScenarioStepId.CallForHelp));
            Ajouter("Alerter : le passant propose son aide", null, () => { var p = Composant<PassantDEA>(); return p != null && p.bulle != null && p.bulle.texte != null && p.bulle.texte.gameObject.activeInHierarchy; }, 2f, true);
            Ajouter("Alerter : envoyer le passant chercher le DEA (il court jusqu'à la borne et revient)", () => Composant<PassantDEA>().Envoyer(), () => Composant<PassantDEA>().Actuel == PassantDEA.Etat.Livre, 45f);
            Ajouter("Alerter : le DEA est posé à côté de la victime", null, () => DEAProcheDeSaPlace(), 2f);
            Ajouter("Alerter : le téléphone apparaît dans la poche de poitrine du joueur (à droite, sous les yeux)", null, () => TelephoneEnPoche() && Composant<TelephonePoche>().Visible, 2f);
            Ajouter("Alerter : la main droite sort le téléphone de la poche → l'appel au 911 commence", () =>
            {
                var grab = Composant<TelephoneAppel>().GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
                MainDroite().StartManualInteraction((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)grab);
            }, () =>
            {
                var t = Composant<TelephoneAppel>();
                var grab = t.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
                return grab.isSelected && t.sousTitres != null && t.sousTitres.texte != null && t.sousTitres.texte.gameObject.activeInHierarchy && t.sousTitres.texte.text.Contains("9-1-1");
            }, 3f);
            Ajouter("Alerter : fin de l'appel → étape RCR", null, () => A(ScenarioStepId.Cpr), 60f);
            Ajouter("Alerter : on lâche le téléphone, il retourne dans la poche", () => MainDroite().EndManualInteraction(), () => TelephoneEnPoche(), 2f);
            Ajouter("RCR : le téléphone est rangé et caché (il ne gêne pas la vue)", null, () => { var p = Composant<TelephonePoche>(); return !p.Visible && p.DansLaPoche; }, 2f);
            Ajouter("RCR : compteur et jauge visibles", null, () => { var c = Composant<CompteurCompressions>(); return c.affichage != null && c.affichage.gameObject.activeInHierarchy && Actif("PanneauRCR/Jauge"); }, 2f);
            Ajouter("RCR : la vue s'abaisse (selon la hauteur du joueur)", null, () => { var g = Composant<KneelHeightAdjuster>(); return g != null && g.cameraOffset != null && g.cameraOffset.localPosition.y < hauteurVueAvant - 0.05f; }, 2f, true);
            Ajouter("RCR : le joueur se met à genoux à côté de la victime", () => AGenouxPresDeLaVictime(), () =>
            {
                var cam = Camera.main;
                var c = Composant<CompteurCompressions>();
                return cam != null && Vector3.Distance(Plat(cam.transform.position), Plat(Position("PresDeLaVictime"))) < 0.1f
                       && Vector3.Distance(Plat(cam.transform.position), Plat(c.pointCompression.position)) < 1.2f;
            }, 2f);
            Ajouter("Photo en jeu : ce que voit le joueur à genoux (Logs/Controle/19_jeu_a_genoux.png)", null, () =>
            {
                Camera cam = Camera.main;
                var c = Composant<CompteurCompressions>();
                Vector3 oeil = cam.transform.position;
                Vector3 regard = c.pointCompression.position + Vector3.up * 0.35f - oeil; // Les yeux sur la poitrine, un peu relevés
                ControleScene.Photo("19_jeu_a_genoux", oeil, Quaternion.LookRotation(regard));
                return true;
            });
            Ajouter("RCR : le compteur n'est pas entre les yeux et la poitrine", null, () =>
            {
                Camera cam = Camera.main;
                var c = Composant<CompteurCompressions>();
                Transform panneau = Chercher("PanneauRCR");
                if (panneau == null) return true;
                Vector3 versPoitrine = c.pointCompression.position - cam.transform.position;
                Vector3 versPanneau = panneau.position - cam.transform.position;
                return Vector3.Angle(versPoitrine, versPanneau) > 20f || versPanneau.magnitude > versPoitrine.magnitude;
            });
            Ajouter("RCR : mains croisées posées sur la poitrine, manettes cachées", () =>
            {
                var m = Composant<MainsRCR>();
                m.forcerAffichage = true;
                m.demonstration = true; // Les mains appuient toutes seules
                plusBas = float.MaxValue;
                MontrerLaPoitrine(); // Caméra de démonstration : la vue du joueur qui regarde ses mains
            }, () =>
            {
                var m = Composant<MainsRCR>();
                var c = Composant<CompteurCompressions>();
                bool manettesCachees = m.visuelsManettes == null || Array.TrueForAll(m.visuelsManettes, v => v == null || !v.activeSelf);
                return m.Visible && manettesCachees && Vector3.Distance(m.transform.position, c.pointCompression.position) < m.enfoncementMax + 0.01f;
            }, 2f);
            Ajouter("RCR : avant-bras visibles, du poignet vers les épaules", null, () =>
            {
                var m = Composant<MainsRCR>();
                var tete = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
                foreach (Transform bras in new[] { m.avantBrasDessous, m.avantBrasDessus })
                {
                    var rendu = bras != null ? bras.GetComponentInChildren<MeshRenderer>() : null;
                    // Le bras monte vers le joueur : son axe (Y) pointe vers le haut et du côté de la tête
                    if (rendu == null || !rendu.enabled || bras.up.y < 0.2f || Vector3.Dot(Plat(bras.up), Plat(tete - bras.position)) <= 0f) return false;
                }
                return true;
            }, 2f);
            Ajouter("RCR : les mains appuient au rythme du massage (démonstration de 4 s)", null, () =>
            {
                var m = Composant<MainsRCR>();
                var c = Composant<CompteurCompressions>();
                plusBas = Mathf.Min(plusBas, m.transform.position.y);
                return (float)EditorApplication.timeSinceStartup - debut > 4f && c.pointCompression.position.y - plusBas > 0.03f;
            }, 6f);
            Ajouter("RCR : les manettes reviennent quand les mains quittent la poitrine", () =>
            {
                var m = Composant<MainsRCR>();
                m.forcerAffichage = false;
                m.demonstration = false;
                CacherLaPoitrine();
            }, () =>
            {
                var m = Composant<MainsRCR>();
                return !m.Visible && (m.visuelsManettes == null || Array.TrueForAll(m.visuelsManettes, v => v == null || v.activeSelf));
            }, 2f);
            // L'option pour s'amuser : gifler la victime (désactivée au départ, bouton GIFLES de la montre)
            Ajouter("Gifles : désactivées au départ, une gifle ne fait rien", null, () =>
            {
                var g = Composant<GifleVisage>();
                return g != null && g.tete != null && !GifleVisage.Activee && !g.Gifler(Vector3.right * 3f) && g.Nombre == 0;
            });
            Ajouter("Gifles : le bouton de la montre les active (GIFLES : OUI)", () => Composant<WristMenuController>().BasculerGifles(), () =>
            {
                Transform bouton = Chercher("BoutonGifles");
                TMP_Text etiquette = bouton != null ? bouton.GetComponentInChildren<TMP_Text>(true) : null;
                precision = etiquette != null ? $"bouton : « {etiquette.text} »" : "bouton GIFLES introuvable";
                return GifleVisage.Activee && etiquette != null && etiquette.text == "GIFLES : OUI";
            });
            Ajouter("Gifles : une gifle = claque, la tête tourne, un témoin réagit", () =>
            {
                var g = Composant<GifleVisage>();
                teteAvantGifle = g.tete.localRotation;
                teteBougee = false;
                g.Gifler(Vector3.right * 3f);
            }, () =>
            {
                var g = Composant<GifleVisage>();
                teteBougee |= Quaternion.Angle(g.tete.localRotation, teteAvantGifle) > 5f;
                bool reaction = Array.Exists(g.temoins, b => b != null && b.texte != null && b.texte.gameObject.activeInHierarchy && b.texte.text.Contains(g.repliques[0]));
                precision = $"gifles {g.Nombre}, son {(g.son != null && g.son.isPlaying ? "oui" : "non")}, tête {(teteBougee ? "a tourné" : "immobile")}, témoin {(reaction ? "a réagi" : "muet")}";
                return g.Nombre == 1 && teteBougee && reaction;
            }, 2f);
            Ajouter("Gifles : la tête revient à sa place", null, () =>
            {
                var g = Composant<GifleVisage>();
                return Quaternion.Angle(g.tete.localRotation, teteAvantGifle) < 1f;
            }, 2f);
            Ajouter("Gifles : le bouton de la montre les désactive (GIFLES : NON)", () => Composant<WristMenuController>().BasculerGifles(), () =>
            {
                var g = Composant<GifleVisage>();
                return !GifleVisage.Activee && !g.Gifler(Vector3.right * 3f) && g.Nombre == 1;
            }, 2f);
            Ajouter("RCR : 30 compressions", () => Appeler(Composant<CompteurCompressions>(), "TestTrenteCompressions"), () => A(ScenarioStepId.Aed));
            Ajouter("DEA : il est à côté de la victime", null, () => DEAProcheDeSaPlace(), 2f);
            Ajouter("DEA : l'écran donne ses instructions", null, () => { var d = Composant<DeaController>(); return d.ecran != null && d.ecran.text.Length > 0; }, 2f);
            Ajouter("DEA : les 2 électrodes se posent dans leurs emplacements sur la poitrine", () => Composant<DeaController>().PoserLesElectrodes(), () =>
            {
                var d = Composant<DeaController>();
                return d.emplacements != null && d.emplacements.Length == 2 && Array.TrueForAll(d.emplacements, e => e != null && e.hasSelection);
            }, 2f);
            Ajouter("DEA : analyse puis « Choc conseillé »", null, () => { var d = Composant<DeaController>(); return d.ecran != null && d.ecran.text.Contains("Choc conseillé"); }, 6f);
            Ajouter("DEA : appuyer sur le bouton rouge → choc", () => Composant<DeaController>().Choc(), () => A(ScenarioStepId.End));
            Ajouter("Fin : le bilan apparaît", null, () =>
            {
                var b = Composant<BilanController>();
                var etoiles = Texte("TexteEtapes");
                return b.panneau.activeSelf && etoiles != null && etoiles.text.Contains("*");
            }, 3f);
            Ajouter("Fin : le bilan compte les gifles (Gifles : 1)", null, () =>
            {
                var etapes = Texte("TexteEtapes");
                precision = etapes != null ? etapes.text.Replace("\n", " / ") : "texte des étapes introuvable";
                return etapes != null && etapes.text.Contains("Gifles : 1");
            });
            Ajouter("Fin : la sirène retentit", null, () => { var f = Composant<FinScenario>(); return f != null && f.GetComponent<AudioSource>().isPlaying; }, 3f);
            Ajouter("Fin : l'ambulancier marche les bras baissés (pas en T)", null, () =>
            {
                var a = Composant<Ambulancier>();
                return a.personnage.gameObject.activeSelf && a.personnage.IsWalking && BrasBaisses(a.personnage);
            }, 8f);
            Ajouter("Fin : l'ambulancier arrive près de la victime", null, () =>
            {
                var a = Composant<Ambulancier>();
                return a.personnage.gameObject.activeSelf && Vector3.Distance(Plat(a.personnage.transform.position), Plat(a.pointArrivee.position)) < 0.3f;
            }, 25f);
            Ajouter("Photo en jeu : l'ambulancier qui masse (Logs/Controle/19_jeu_relais.png)", null, () =>
            {
                if ((float)EditorApplication.timeSinceStartup - debut < 2.5f) return false; // Le temps de s'agenouiller
                var c = Composant<CompteurCompressions>();
                Vector3 poitrine = c.pointCompression.position;
                Vector3 ancre = Position("PresDeLaVictime");
                Vector3 recul = Vector3.ProjectOnPlane(ancre - poitrine, Vector3.up).normalized;
                Vector3 oeil = ancre + recul * 0.8f + Vector3.up * 1.4f;
                ControleScene.Photo("19_jeu_relais", oeil, Quaternion.LookRotation(poitrine + Vector3.up * 0.3f - oeil));
                return true;
            }, 5f);
            Ajouter("Fin : l'ambulancier prend le relais (massage, mains sur la poitrine)", null, () =>
            {
                var a = Composant<Ambulancier>();
                var c = Composant<CompteurCompressions>();
                Animator anim = a.personnage.GetComponentInChildren<Animator>();
                if (!a.EnTrainDeMasser || anim == null || !anim.GetCurrentAnimatorStateInfo(0).IsName(a.etatMassage)) return false;
                Vector3 mains = (anim.GetBoneTransform(HumanBodyBones.LeftHand).position + anim.GetBoneTransform(HumanBodyBones.RightHand).position) * 0.5f;
                bool aLEndroit = anim.GetBoneTransform(HumanBodyBones.Head).position.y > anim.GetBoneTransform(HumanBodyBones.Hips).position.y;
                return aLEndroit && Vector3.Distance(Plat(mains), Plat(c.pointCompression.position)) < 0.25f;
            }, 4f);
            Ajouter("Fin : l'ambulancier parle", null, () => { var a = Composant<Ambulancier>(); return a.bulle != null && a.bulle.texte != null && a.bulle.texte.gameObject.activeInHierarchy; }, 2f);

            Ajouter("Retour à l'accueil (confirmé)", () => Composant<WristMenuController>().ConfirmerRetourAccueil(), () => A(ScenarioStepId.Welcome));
            Ajouter("Remise à zéro : téléphone rangé dans la poche", null, () => TelephoneEnPoche(), 2f);
            Ajouter("Remise à zéro : DEA à sa place", null, () => Vector3.Distance(Position("DEA"), departDEA) < 0.05f, 2f);
            Ajouter("Remise à zéro : passant à sa place", null, () => { var p = Composant<PassantDEA>(); return p.Actuel == PassantDEA.Etat.Attente && Vector3.Distance(p.personnage.transform.position, departPassant) < 0.05f; }, 2f);
            Ajouter("Remise à zéro : le piéton est de nouveau debout, la voiture repartie au loin", null, () =>
            {
                var a = Composant<AccidentVoiture>();
                return !a.Termine && Vector3.Angle(a.victime.up, Vector3.up) < 10f && Vector3.Distance(a.voiture.position, a.departVoiture.position) < 0.1f;
            }, 2f);
            Ajouter("Remise à zéro : ambulancier et bilan cachés", null, () => !Composant<Ambulancier>().personnage.gameObject.activeSelf && !Composant<BilanController>().panneau.activeSelf, 2f);
            Ajouter("Remise à zéro : le joueur est revenu à son point de départ (zone d'entraînement)", null, () =>
            {
                float ecart = Vector3.Distance(Plat(Camera.main.transform.position), departJoueur);
                precision = $"à {ecart:0.00} m du départ";
                return ecart < 0.15f && FonduFini();
            }, 3f);

            Ajouter("Mode Examen : démarrer", () => Composant<WristMenuController>().CommencerExamen(), () => A(ScenarioStepId.SecureArea) && ModeJeu.EstExamen);
            Ajouter("Mode Examen : aucun repère", null, () => !Actif("Danger_1/Repere"), 2f);
            Ajouter("Mode Examen : retour à l'accueil", () => { Scenario().BackToHome(); ModeJeu.Choisir(Mode.Guide); }, () => A(ScenarioStepId.Welcome));
            return liste;
        }

        // --- Outils ---

        private static T Composant<T>() where T : Object => Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);

        // La main droite du joueur : l'interacteur de la manette droite (il prend les objets de près comme de loin)
        private static UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor MainDroite()
        {
            Transform t = Chercher("Right Controller/Near-Far Interactor");
            return t != null ? t.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>() : null;
        }

        // Le téléphone est rangé dans la poche de poitrine : à droite, entre 15 et 50 cm sous les yeux, à portée de vue
        private static bool TelephoneEnPoche()
        {
            var poche = Composant<TelephonePoche>();
            Camera cam = Camera.main;
            if (poche == null || cam == null || !poche.DansLaPoche) return false;
            float sousLesYeux = cam.transform.position.y - poche.Centre.y;
            Vector3 ecart = Plat(poche.Centre - cam.transform.position);
            return ecart.magnitude < 0.35f && Vector3.Dot(ecart, Plat(cam.transform.right)) > 0.03f
                   && sousLesYeux > 0.15f && sousLesYeux < 0.5f;
        }

        // Comme un vrai joueur pour la RCR : téléporté au point près de la victime, tourné vers sa poitrine
        private static void AGenouxPresDeLaVictime()
        {
            var origine = Composant<Unity.XR.CoreUtils.XROrigin>();
            var c = Composant<CompteurCompressions>();
            Transform ancre = Chercher("PresDeLaVictime");
            if (origine == null || origine.Camera == null || c.pointCompression == null || ancre == null) return;

            Vector3 versPoitrine = Plat(c.pointCompression.position - ancre.position);
            if (versPoitrine.sqrMagnitude > 0.0001f) origine.MatchOriginUpCameraForward(Vector3.up, versPoitrine.normalized);
            float hauteurYeux = origine.Camera.transform.position.y - origine.transform.position.y;
            origine.MoveCameraToWorldLocation(new Vector3(ancre.position.x, ancre.position.y + hauteurYeux, ancre.position.z));
        }

        // Une caméra temporaire à la place des yeux du joueur, qui regarde la poitrine : dans le simulateur,
        // la tête regarde droit devant et les mains seraient hors de la vue Game
        private static void MontrerLaPoitrine()
        {
            CacherLaPoitrine();
            Camera tete = Camera.main;
            var c = Composant<CompteurCompressions>();
            if (tete == null || c.pointCompression == null) return;

            cameraDemo = new GameObject("CameraDemoRCR").AddComponent<Camera>();
            cameraDemo.depth = tete.depth + 10f; // Dessinée par-dessus la caméra du joueur
            cameraDemo.nearClipPlane = 0.02f;
            cameraDemo.fieldOfView = 70f;
            Vector3 oeil = tete.transform.position;
            cameraDemo.transform.SetPositionAndRotation(oeil, Quaternion.LookRotation(c.pointCompression.position - oeil));
        }

        private static void CacherLaPoitrine()
        {
            if (cameraDemo != null)
            {
                if (Application.isPlaying) Object.Destroy(cameraDemo.gameObject);
                else Object.DestroyImmediate(cameraDemo.gameObject);
            }
            cameraDemo = null;
        }

        // Bras le long du corps : les deux bras pointent vers le bas (en pose T, ils sont à l'horizontale)
        private static bool BrasBaisses(Component personnage)
        {
            var animateur = personnage.GetComponentInChildren<Animator>();
            if (animateur == null || animateur.avatar == null || !animateur.avatar.isHuman) return false;
            foreach (var (epaule, coude) in new[] { (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm), (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm) })
            {
                Transform haut = animateur.GetBoneTransform(epaule), bas = animateur.GetBoneTransform(coude);
                if (haut == null || bas == null || Vector3.Dot((bas.position - haut.position).normalized, Vector3.up) > -0.5f) return false;
            }
            return true;
        }

        // Composants des packages XR repérés par leur nom de type (évite de dépendre de leurs assemblies)
        private static MonoBehaviour[] Comportements(string nomType)
        {
            var liste = new List<MonoBehaviour>();
            foreach (MonoBehaviour c in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if (c != null && c.GetType().Name == nomType) liste.Add(c);
            }
            return liste.ToArray();
        }

        private static bool Booleen(Object composant, string champ)
        {
            SerializedProperty propriete = new SerializedObject(composant).FindProperty(champ);
            return propriete != null && propriete.boolValue;
        }

        private static void Appeler(object cible, string methode)
        {
            MethodInfo info = cible.GetType().GetMethod(methode, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (info == null) throw new MissingMethodException(cible.GetType().Name, methode);
            info.Invoke(cible, null);
        }

        private static Transform Chercher(string chemin)
        {
            string[] morceaux = chemin.Split('/');
            foreach (GameObject racine in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (Transform t in racine.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != morceaux[0]) continue;
                    Transform resultat = t;
                    for (int i = 1; i < morceaux.Length && resultat != null; i++) resultat = resultat.Find(morceaux[i]);
                    if (resultat != null) return resultat;
                }
            }
            return null;
        }

        private static bool Actif(string chemin)
        {
            Transform t = Chercher(chemin);
            return t != null && t.gameObject.activeInHierarchy;
        }

        private static TMP_Text Texte(string nom)
        {
            Transform t = Chercher(nom);
            return t != null ? t.GetComponent<TMP_Text>() : null;
        }

        private static Vector3 Position(string nom)
        {
            Transform t = Chercher(nom);
            return t != null ? t.position : Vector3.zero;
        }

        private static bool DEAProcheDeSaPlace()
        {
            var apporter = Composant<ApporterDEA>();
            if (apporter == null || apporter.modeleDEA == null || apporter.positionCible == null) return false;
            Renderer[] rendus = apporter.modeleDEA.GetComponentsInChildren<Renderer>();
            Vector3 centre = rendus.Length > 0 ? rendus[0].bounds.center : apporter.modeleDEA.position;
            return Vector3.Distance(Plat(centre), Plat(apporter.positionCible.position)) < 0.6f;
        }

        private static Vector3 Plat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // L'écran noir du changement de place a disparu (ou n'a jamais été créé)
        private static bool FonduFini()
        {
            Transform voile = Chercher("FonduNoir");
            CanvasGroup groupe = voile != null ? voile.GetComponent<CanvasGroup>() : null;
            return groupe == null || groupe.alpha < 0.01f;
        }

        // Ce qui barre la vue au départ : tout objet visible (panneau, bloc, canvas) qui, à hauteur des yeux (1 à 2 m),
        // passe à moins de « demiAngle » de l'axe du regard et à moins de « distanceMax » devant le joueur.
        // On ignore le joueur lui-même, les personnages, le sol et les très grands objets (parc, rue).
        // « avant » vide = le regard du joueur au départ. « seulementPanneaux » : seulement les panneaux et les textes
        // (pas le décor : le portail, la voiture… ont le droit d'être dans la vue).
        private static List<string> ObjetsDevantLeRegard(float demiAngle, float distanceMax, Vector3 avant = default, bool seulementPanneaux = false)
        {
            var genants = new List<string>();
            var origine = Composant<Unity.XR.CoreUtils.XROrigin>();
            Camera cam = Camera.main;
            if (origine == null || cam == null) return genants;
            Vector3 yeux = cam.transform.position;
            avant = Plat(avant == default ? origine.transform.forward : avant).normalized;
            float sol = origine.transform.position.y;

            var boites = new List<KeyValuePair<Transform, Vector3[]>>();
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r is SkinnedMeshRenderer || r is ParticleSystemRenderer) continue;
                if (r.transform.IsChildOf(origine.transform) || r.GetComponentInParent<Animator>() != null) continue;
                if (seulementPanneaux && r.GetComponent<TMP_Text>() == null && !r.name.Contains("Panneau") && !r.name.Contains("Support")) continue;
                Bounds b = r.bounds;
                if (Mathf.Max(b.size.x, b.size.z) > 12f) continue; // Le parc, la rue, le sol
                var coins = new Vector3[8];
                for (int i = 0; i < 8; i++)
                    coins[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                boites.Add(new KeyValuePair<Transform, Vector3[]>(r.transform, coins));
            }
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.WorldSpace || !c.gameObject.activeInHierarchy || c.transform.IsChildOf(origine.transform)) continue;
                var coins = new Vector3[4];
                ((RectTransform)c.transform).GetWorldCorners(coins);
                boites.Add(new KeyValuePair<Transform, Vector3[]>(c.transform, coins));
            }

            foreach (var boite in boites)
            {
                float bas = float.MaxValue, haut = float.MinValue, gauche = float.MaxValue, droite = float.MinValue, proche = float.MaxValue;
                foreach (Vector3 p in boite.Value)
                {
                    Vector3 v = Plat(p - yeux);
                    bas = Mathf.Min(bas, p.y - sol);
                    haut = Mathf.Max(haut, p.y - sol);
                    proche = Mathf.Min(proche, Vector3.Dot(v, avant));
                    float angle = Vector3.SignedAngle(avant, v, Vector3.up);
                    gauche = Mathf.Min(gauche, angle);
                    droite = Mathf.Max(droite, angle);
                }
                if (proche < 0.3f || proche > distanceMax) continue; // Derrière, sur le joueur, ou loin
                if (haut < 1f || bas > 2f) continue;                 // Pas à hauteur des yeux
                if (gauche > demiAngle || droite < -demiAngle) continue;
                string nom = boite.Key.parent != null ? boite.Key.parent.name + "/" + boite.Key.name : boite.Key.name;
                if (!genants.Contains(nom)) genants.Add(nom);
            }
            return genants;
        }
    }
}
