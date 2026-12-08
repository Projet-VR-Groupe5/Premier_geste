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
        private static Vector3 departDEA, departPassant, departJoueur, ecranAvant, ambulanceAvant, joueurAvantCiviere, joueurAvantSaut, joueurAvantGauche;
        private static float vueAvantAssis;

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
            try
            {
                if (EditorApplication.isPlaying)
                {
                    var mains = Object.FindAnyObjectByType<MainsJoueur>();
                    if (mains != null) mains.ArreterSimulations();
                    RegarderLaMontre(false);
                }
            }
            catch (Exception) { }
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
            Ajouter("Déplacements : le joueur ne monte que des marches de 10 cm au plus", null, () =>
            {
                var cc = Composant<Unity.XR.CoreUtils.XROrigin>().GetComponent<CharacterController>();
                precision = cc != null ? $"Step Offset {cc.stepOffset:0.00} m" : "CharacterController introuvable";
                return cc != null && cc.stepOffset <= 0.11f;
            });
            Ajouter("Déplacements : marcher contre un obstacle bas ne fait pas monter le joueur (il reste au sol)", () => DebutObstacle(), () =>
            {
                var origine = Composant<Unity.XR.CoreUtils.XROrigin>();
                var sol = Composant<GarderAuSol>();
                if (sol == null) { precision = "GarderAuSol introuvable sur le joueur"; return false; }
                float ecart = origine.transform.position.y - hauteurDepartObstacle; // Mesuré après la correction de l'image
                ecartMaxObstacle = Mathf.Max(ecartMaxObstacle, Mathf.Abs(ecart));
                origine.GetComponent<CharacterController>().Move(Plat(origine.Camera.transform.forward).normalized * 0.02f);
                precision = $"écart de hauteur jusqu'à {ecartMaxObstacle * 100f:0.0} cm, {sol.Corrections} correction(s)";
                return (float)EditorApplication.timeSinceStartup - debut > 1f && ecartMaxObstacle < 0.005f;
            }, 3f);
            Ajouter("Déplacements : fin de l'essai (obstacle retiré, joueur remis à sa place)", () => FinObstacle(), null);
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
            Ajouter("Montre : l'ancien menu au poignet est remplacé par la montre connectée (caché)", null, () =>
            {
                var menu = Composant<WristMenuController>();
                return menu != null && menu.RemplaceParLaMontre && !menu.wristMenu.activeSelf && !Actif("EcranMontre");
            });
            Ajouter("Montre : cadran au poignet gauche (étape, chance de survie)", null, () =>
            {
                var m = Composant<MontreConnectee>();
                precision = m == null ? "montre introuvable" : $"portée {m.Portee}, cadran « {m.TexteCadran} »";
                return m != null && m.Portee && m.Visuel.gameObject.activeInHierarchy && m.TexteCadran.Contains("MENU");
            });
            Ajouter("Montre : la police a les symboles ● ○ ► ◄ ♥", null, () =>
            {
                TMP_FontAsset police = TMP_Settings.defaultFontAsset;
                uint[] manquants = null;
                bool ok = police != null && police.HasCharacters("●○►◄♥", out manquants, true, true);
                precision = ok ? null : "manquants : " + (manquants != null ? string.Join(" ", Array.ConvertAll(manquants, c => char.ConvertFromUtf32((int)c))) : "police introuvable");
                return ok;
            });
            Ajouter("Montre : lever le poignet et regarder sa montre ouvre le grand écran", () => RegarderLaMontre(true), () =>
            {
                var m = Composant<MontreConnectee>();
                precision = $"ouverte {m.Ouverte}, portée {m.Portee}, sur la vraie main {m.SurLaVraieMain}";
                return m.Ouverte && m.SurLaVraieMain && m.Ecran.gameObject.activeInHierarchy;
            }, 3f);
            Ajouter("Montre : la main gauche cachée un instant (par la main droite), l'écran reste ouvert et ne bouge pas", () =>
            {
                var m = Composant<MontreConnectee>();
                ecranAvant = m.Ecran.position;
                Composant<MainsJoueur>().SimulerPerte(0);
            }, () =>
            {
                var m = Composant<MontreConnectee>();
                float ecart = Vector3.Distance(m.Ecran.position, ecranAvant);
                precision = $"ouverte {m.Ouverte}, montre visible {m.Portee}, écran déplacé de {ecart * 100f:0.0} cm";
                return (float)EditorApplication.timeSinceStartup - debut > 0.4f && m.Ouverte && m.Portee && ecart < 0.002f;
            }, 2f);
            Ajouter("Montre : la main gauche revient", () => RegarderLaMontre(true), () =>
            {
                var m = Composant<MontreConnectee>();
                return m.Ouverte && m.SurLaVraieMain && Vector3.Distance(m.Ecran.position, ecranAvant) < 0.002f;
            }, 2f);
            // Vidéo du 7 décembre : main gauche perdue un instant, la montre flottait toute seule
            Ajouter("Montre : main gauche perdue un instant, le boîtier se cache (pas de montre qui flotte toute seule)", () => Composant<MainsJoueur>().SimulerPerte(0), () =>
            {
                var m = Composant<MontreConnectee>();
                precision = $"boîtier caché {m.BoitierCache}, portée {m.Portee}, ouverte {m.Ouverte}";
                return (float)EditorApplication.timeSinceStartup - debut > 0.1f && m.BoitierCache && m.Portee;
            }, 2f);
            Ajouter("Montre : la main gauche revient, le boîtier réapparaît", () => RegarderLaMontre(true), () =>
            {
                var m = Composant<MontreConnectee>();
                return !m.BoitierCache && m.Ouverte && m.SurLaVraieMain;
            }, 3f);
            Ajouter("Photo en jeu : la montre ouverte, page À FAIRE (Logs/Controle/21_montre_a_faire.png)", null, () => PhotoDeLaMontre("21_montre_a_faire"));
            Ajouter("Montre : à l'accueil, la page À FAIRE dit d'aller dans MENU", null, () =>
            {
                var m = Composant<MontreConnectee>();
                precision = m.TexteContenu.Replace("\n", " / ");
                return m.Page == MontreConnectee.PageAFaire && m.TexteContenu.Contains("MENU");
            });
            Ajouter("Montre : glisser une fois → page ÉTAPES (la barre de progression)", () => Composant<MontreConnectee>().PageSuivante(), () =>
            {
                var m = Composant<MontreConnectee>();
                return m.Page == MontreConnectee.PageEtapes && m.TexteContenu.Contains("Sécuriser") && m.TexteContenu.Contains("Défibrillateur");
            });
            Ajouter("Montre : glisser encore → page MENU avec COMMENCER et MODE EXAMEN", () => Composant<MontreConnectee>().PageSuivante(), () =>
            {
                var m = Composant<MontreConnectee>();
                Transform commencer = BoutonDeLaMontre("BoutonCommencer"), examen = BoutonDeLaMontre("BoutonExamen");
                return m.Page == MontreConnectee.PageMenu && commencer != null && commencer.gameObject.activeInHierarchy && examen != null && examen.gameObject.activeInHierarchy;
            });
            Ajouter("Photo en jeu : le menu de la montre (Logs/Controle/21_montre_menu.png)", null, () => PhotoDeLaMontre("21_montre_menu"));
            Ajouter("Montre : l'écran reste immobile quand le poignet bouge un peu (on peut viser ses boutons)", () =>
            {
                positionEcran = Composant<MontreConnectee>().Ecran.position;
                RegarderLaMontre(true, new Vector3(0.08f, -0.05f, 0f));
            }, () =>
            {
                var m = Composant<MontreConnectee>();
                float ecart = Vector3.Distance(m.Ecran.position, positionEcran);
                precision = $"l'écran a bougé de {ecart * 100f:0.0} cm, ouvert {m.Ouverte}";
                return (float)EditorApplication.timeSinceStartup - debut > 0.5f && m.Ouverte && ecart < 0.005f;
            }, 2f);
            Ajouter("Montre : le doigt droit arrive devant le bouton GIFLES (2 cm devant l'écran) : rien n'est pressé", () => DoigtSurLaMontre("BoutonGifles", 0.02f), () =>
                (float)EditorApplication.timeSinceStartup - debut > 0.3f && !GifleVisage.Activee, 2f);
            Ajouter("Montre : le doigt touche l'écran sur GIFLES → le bouton est pressé (GIFLES : OUI)", () => DoigtSurLaMontre("BoutonGifles", -0.004f), () =>
            {
                var m = Composant<MontreConnectee>();
                precision = $"dernier bouton touché : « {m.DernierBoutonTouche} », gifles {GifleVisage.Activee}";
                return GifleVisage.Activee && m.DernierBoutonTouche == "BoutonGifles";
            }, 2f);
            Ajouter("Gifles : un doigt qui tape sur l'écran ouvert de la montre ne compte pas comme une gifle", null, () =>
            {
                var g = Composant<GifleVisage>();
                var m = Composant<MontreConnectee>();
                if (g == null || m == null) { precision = "GifleVisage ou montre introuvable"; return false; }
                // Règle voulue : tant que l'écran est ouvert, le joueur se sert de sa montre et aucune main ne gifle
                bool surLEcran = g.SeSertDeLaMontre(m.Ecran.position);
                bool loin = g.SeSertDeLaMontre(m.Ecran.position + Vector3.up * 1f);
                precision = $"montre ouverte {m.Ouverte}, doigt sur l'écran ignoré {surLEcran}, main à 1 m ignorée {loin}";
                return m.Ouverte && surLEcran && loin;
            });
            Ajouter("Montre : un doigt qui glisse derrière l'écran (jusqu'à COMMENCER) ne presse rien", () => DoigtSurLaMontre("BoutonCommencer", -0.012f), () =>
                (float)EditorApplication.timeSinceStartup - debut > 0.5f && A(ScenarioStepId.Welcome) && Composant<MontreConnectee>().DernierBoutonTouche == "BoutonGifles", 2f);
            Ajouter("Montre : GIFLES remis à NON, le doigt droit s'en va", () => { Appuyer("BoutonGifles"); Composant<MainsJoueur>().ArreterSimulation(1); }, () => !GifleVisage.Activee);
            Ajouter("Montre : baisser le poignet referme l'écran", () => RegarderLaMontre(false), () => !Composant<MontreConnectee>().Ouverte, 3f);
            Ajouter("Gifles : montre fermée, une main loin de la montre peut de nouveau gifler", null, () =>
            {
                var g = Composant<GifleVisage>();
                var m = Composant<MontreConnectee>();
                if (g == null || m == null) { precision = "GifleVisage ou montre introuvable"; return false; }
                bool loin = g.SeSertDeLaMontre(m.Ecran.position + Vector3.up * 1f);
                precision = $"montre ouverte {m.Ouverte}, main à 1 m ignorée {loin}";
                return !m.Ouverte && !loin;
            });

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
            Ajouter("Commencer (mode Guidé, bouton de la montre)", () =>
            {
                departJoueur = Plat(Camera.main.transform.position);
                Appuyer("BoutonCommencer"); // Le bouton COMMENCER de la montre
            }, () => A(ScenarioStepId.SecureArea) && !ModeJeu.EstExamen);
            Ajouter("Voix : l'instructeur dit la consigne « Sécuriser » (02_Securiser)", null, () =>
            {
                GuideVocal guide = GuideVocal.Instance;
                AudioSource source = guide != null ? guide.GetComponent<AudioSource>() : null;
                precision = source == null ? "guide vocal introuvable"
                          : $"clip : {(source.clip != null ? source.clip.name : "aucun")}, joue : {source.isPlaying}, volume : {source.volume:0.00}, muet : {source.mute}";
                return source != null && source.isPlaying && source.clip != null && source.clip.name == "02_Securiser" && source.volume > 0.5f && !source.mute;
            }, 3f);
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
            // Vidéo du 7 décembre : des personnages traversaient la grille et les battants du portail
            Ajouter("Portail : les chemins entre le parc et la rue passent par le milieu du portail (passants, passant du DEA)", null, () =>
            {
                var acc = Composant<AccidentVoiture>();
                var p = Composant<PassantDEA>();
                if (acc == null || acc.entreePortail == null || acc.sortiePortail == null) { precision = "points du portail absents (relancer l'installateur)"; return false; }
                Vector3 dehors = Plat(acc.sortiePortail.position - acc.entreePortail.position).normalized;
                Vector3 milieu = (acc.entreePortail.position + acc.sortiePortail.position) * 0.5f;
                float Cote(Vector3 q) => Vector3.Dot(q - milieu, dehors);
                bool ParLePortail(Vector3 depuis, Vector3 vers, Vector3[] chemin) =>
                    Cote(depuis) * Cote(vers) > 0f || (chemin != null && Array.Exists(chemin, q => Vector3.Distance(Plat(q), Plat(milieu)) < 1.6f));
                Vector3 parc = milieu - dehors * 4f, rue = milieu + dehors * 4f;
                bool badauds = ParLePortail(parc, rue, acc.Chemin(parc, rue)) && ParLePortail(rue, parc, acc.Chemin(rue, parc));
                bool passant = p != null && p.personnage != null && p.borne != null && p.pointDepot != null
                               && ParLePortail(p.personnage.transform.position, p.borne.position, p.cheminAller)
                               && ParLePortail(p.borne.position, p.pointDepot.position, p.cheminRetour);
                precision = $"passants {(badauds ? "par le portail" : "à travers la grille")}, passant du DEA {(passant ? "par le portail" : "à travers la grille")}";
                return badauds && passant;
            });
            Ajouter("Accident : la conductrice coupe le moteur (plus de bruit de fond)", null, () =>
            {
                var a = Composant<AccidentVoiture>();
                precision = a.sonVoiture == null ? "pas de son de voiture" : $"volume {a.sonVoiture.volume:0.00}, régime {a.sonVoiture.pitch:0.00}";
                return !a.MoteurAllume;
            }, 6f);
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
            Ajouter("Montre : à l'étape Vérifier, la page À FAIRE dit de taper sur l'épaule", null, () => Composant<MontreConnectee>().TexteAFaire(ScenarioStepId.CheckVictim).Contains("épaule"));
            Ajouter("Montre : bouton PRÈS DE LA VICTIME → le joueur se retrouve à côté d'elle", () => Appuyer("BoutonPresDeLaVictime"), () =>
            {
                float ecart = Vector3.Distance(Plat(Camera.main.transform.position), Plat(Position("PresDeLaVictime")));
                precision = $"à {ecart:0.00} m du point";
                return ecart < 0.1f && FonduFini();
            }, 3f);
            Ajouter("Le disque bleu est caché quand le joueur est dessus", null, () => { var d = Composant<CacherSousLeJoueur>(); return d != null && !d.Visible; }, 2f);
            Ajouter("Vérifier : la vraie main droite touche l'épaule", () => Composant<MainsJoueur>().SimulerPince(1, Composant<ValiderEtapeInteraction>().transform.position, false), () => A(ScenarioStepId.CallForHelp));
            Ajouter("Vraies mains : fin de la simulation", () => Composant<MainsJoueur>().ArreterSimulations(), null);
            Ajouter("Alerter : le passant propose son aide", null, () => { var p = Composant<PassantDEA>(); return p != null && p.bulle != null && p.bulle.texte != null && p.bulle.texte.gameObject.activeInHierarchy; }, 2f, true);
            Ajouter("Alerter : montrer le passant du doigt et pincer → il court chercher le DEA et revient", () => MontrerLePassant(), () => Composant<PassantDEA>().Actuel == PassantDEA.Etat.Livre, 45f);
            Ajouter("Alerter : le DEA est posé à côté de la victime", () => Composant<MainsJoueur>().ArreterSimulations(), () => DEAProcheDeSaPlace(), 2f);
            Ajouter("Alerter : après avoir posé le DEA, le passant s'écarte (il ne gêne plus la tête du joueur penché)", null, () =>
            {
                var p = Composant<PassantDEA>();
                float reste = p.ARecule ? Vector3.Distance(Plat(p.personnage.transform.position), Plat(p.PlaceEcartee)) : -1f;
                float depot = Vector3.Distance(Plat(p.personnage.transform.position), Plat(p.pointDepot.position));
                precision = $"s'écarte {p.ARecule}, à {depot:0.00} m du point de dépôt, reste {reste:0.00} m à faire, trop près de la tête {p.TropPresDeLaTete()}";
                return p.ARecule && !p.personnage.IsWalking && reste < 0.3f && depot > 0.8f && !p.TropPresDeLaTete();
            }, 6f);
            // Le téléphone est dans la montre : bouton vert APPELER LE 911, le répartiteur parle et ses phrases s'affichent sur l'écran
            Ajouter("Alerter : le téléphone de poche reste caché (le téléphone est dans la montre)", null, () =>
            {
                var p = Composant<TelephonePoche>();
                return p != null && p.RemplaceParLaMontre && !p.Visible;
            }, 2f);
            Ajouter("Alerter : regarder sa montre montre le bouton vert APPELER LE 911", () => RegarderLaMontre(true), () =>
            {
                var m = Composant<MontreConnectee>();
                Transform bouton = BoutonDeLaMontre("BoutonAppel911");
                precision = $"ouverte {m.Ouverte}, page {m.Page}, bouton {(bouton != null && bouton.gameObject.activeInHierarchy ? "visible" : "caché")}, cadran « {m.TexteCadran.Replace("\n", " ")} »";
                return m.Ouverte && m.Page == 0 && bouton != null && bouton.gameObject.activeInHierarchy && m.TexteCadran.Contains("911");
            }, 3f);
            Ajouter("Photo en jeu : la montre-téléphone, bouton APPELER LE 911 (Logs/Controle/22_montre_911.png)", null, () => PhotoDeLaMontre("22_montre_911"));
            Ajouter("Alerter : le doigt droit arrive devant APPELER LE 911 (2 cm) : l'appel ne part pas encore", () => DoigtSurLaMontre("BoutonAppel911", 0.02f), () =>
                (float)EditorApplication.timeSinceStartup - debut > 0.3f && !Composant<TelephoneAppel>().AppelEnCours, 2f);
            Ajouter("Alerter : le doigt touche APPELER LE 911 → le répartiteur répond, ses phrases s'affichent sur la montre", () => DoigtSurLaMontre("BoutonAppel911", -0.004f), () =>
            {
                var m = Composant<MontreConnectee>();
                var a = Composant<TelephoneAppel>();
                precision = $"appel {a.AppelEnCours}, réplique « {a.RepliqueEnCours} », montre « {m.TexteContenu.Replace("\n", " / ")} »";
                return a.AppelEnCours && m.DernierBoutonTouche == "BoutonAppel911" && m.TexteContenu.Contains("Appel en cours")
                       && a.RepliqueEnCours.Contains("9-1-1") && m.TexteContenu.Contains(a.RepliqueEnCours);
            }, 3f);
            Ajouter("Alerter : pendant l'appel, le bouton vert a disparu", null, () =>
            {
                Transform bouton = BoutonDeLaMontre("BoutonAppel911");
                return bouton != null && !bouton.gameObject.activeInHierarchy;
            }, 2f);
            Ajouter("Alerter : sous-titres du 911 sur fond sombre, par-dessus le décor, 0,25 m sous le centre du regard", null, () =>
            {
                var t = Composant<TelephonePoche>();
                Transform bulle = t != null ? t.transform.Find("BulleTelephone") : null;
                var fond = bulle != null ? bulle.GetComponent<FondTexte>() : null;
                var s = bulle != null ? bulle.GetComponent<SousTitres>() : null;
                if (bulle == null || fond == null || s == null || s.texte == null) { precision = "bulle, fond ou texte introuvable (relancer l'installateur)"; return false; }
                float ecart = Vector3.Distance(bulle.position, TelephonePoche.PlaceSousTitres(Camera.main.transform));
                string shaderTexte = s.texte.fontSharedMaterial != null ? s.texte.fontSharedMaterial.shader.name : "aucun";
                string shaderFond = fond.materiau != null ? fond.materiau.shader.name : "aucun";
                precision = $"texte « {s.texte.text} », fond {(fond.Visible ? "visible" : "caché")}, à {ecart * 100f:0} cm de sa place, shaders {shaderTexte} / {shaderFond}";
                return s.texte.gameObject.activeInHierarchy && fond.Visible && ecart < 0.1f && shaderTexte.Contains("Overlay") && shaderFond == "PremiersGestes/FondSurTout";
            }, 3f);
            Ajouter("Photo en jeu : la montre pendant l'appel au 911 (Logs/Controle/22_montre_appel.png)", null, () => PhotoDeLaMontre("22_montre_appel"));
            Ajouter("Alerter : le doigt s'en va, le poignet se baisse", () => { Composant<MainsJoueur>().ArreterSimulation(1); RegarderLaMontre(false); }, () => !Composant<MontreConnectee>().Ouverte, 3f);
            Ajouter("Vraies mains : fin de la simulation", () => Composant<MainsJoueur>().ArreterSimulations(), null);
            Ajouter("Alerter : fin de l'appel → étape RCR", null, () => A(ScenarioStepId.Cpr), 60f);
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
            Ajouter("Montre : pendant le massage, le poignet posé sur la poitrine n'ouvre pas l'écran", () => PlacerMainGauche(Composant<CompteurCompressions>().pointCompression.position + Vector3.up * 0.1f), () =>
            {
                var m = Composant<MontreConnectee>();
                precision = $"ouverte {m.Ouverte}, peut s'ouvrir {m.PeutSOuvrir}, sur la vraie main {m.SurLaVraieMain}";
                return (float)EditorApplication.timeSinceStartup - debut > 1.2f && m.SurLaVraieMain && !m.Ouverte && !m.PeutSOuvrir;
            }, 3f);
            Ajouter("Vraies mains : fin de la simulation", () => Composant<MainsJoueur>().ArreterSimulations(), null);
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
            Ajouter("RCR : le compteur reste dans la vue quand on regarde ses mains (moins de 45° de la poitrine)", null, () =>
            {
                Vector3 oeil = Camera.main.transform.position;
                var c = Composant<CompteurCompressions>();
                Transform panneau = Chercher("PanneauRCR");
                if (panneau == null) { precision = "PanneauRCR introuvable"; return false; }
                float angle = Vector3.Angle(c.pointCompression.position - oeil, panneau.position - oeil);
                precision = $"{angle:0}° entre la poitrine et le compteur, compteur à {panneau.position.y - c.pointCompression.position.y:0.00} m au-dessus de la poitrine";
                return angle < 45f;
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
            Ajouter("RCR : la victime bouge sous les mains (sa poitrine s'enfonce, démonstration de 3 s)", () => { poitrineMin = float.MaxValue; poitrineMax = float.MinValue; }, () =>
            {
                var v = Composant<VictimeRCR>();
                if (v == null) { precision = "VictimeRCR introuvable"; return false; }
                float y = v.HauteurPoitrine;
                poitrineMin = Mathf.Min(poitrineMin, y);
                poitrineMax = Mathf.Max(poitrineMax, y);
                precision = $"la poitrine a bougé de {(poitrineMax - poitrineMin) * 100f:0.0} cm";
                return (float)EditorApplication.timeSinceStartup - debut > 3f && poitrineMax - poitrineMin > 0.015f;
            }, 5f);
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
            Ajouter("Gifles : l'option revient à NON à chaque lancement (elle n'est plus gardée d'une partie à l'autre)", null, () =>
            {
                bool avant = GifleVisage.Activee;
                GifleVisage.Activee = true;
                typeof(GifleVisage).GetMethod("RemettreANon", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
                bool remiseANon = !GifleVisage.Activee;
                GifleVisage.Activee = avant;
                return remiseANon && !PlayerPrefs.HasKey("PremiersGestes.Gifles");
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
            // Vidéo du 7 décembre (112 – 116 s) : un rectangle noir pur au-dessus de la rue, à l'étape DEA
            Ajouter("Rectangle noir : ce qu'on voit en levant la tête près de la victime, à l'étape DEA (Logs/Controle/rectangle_noir.txt, photos 28_rectangle_noir_*)",
                    () => suspectsNoir = DiagnosticRectangleNoir(out resumeNoir), () =>
            {
                precision = resumeNoir;
                return suspectsNoir == 0;
            }, 0.5f, true);
            Ajouter("DEA : électrodes orange sur le DEA, elles grossissent doucement pour montrer quoi prendre", () => { tailleMin = float.MaxValue; tailleMax = 0f; }, () =>
            {
                var d = Composant<DeaController>();
                if (d.Electrodes.Length != 2) { precision = $"{d.Electrodes.Length} électrode(s)"; return false; }
                float x = d.Electrodes[0].transform.localScale.x;
                tailleMin = Mathf.Min(tailleMin, x);
                tailleMax = Mathf.Max(tailleMax, x);
                Renderer rendu = d.Electrodes[0].GetComponent<Renderer>();
                bool orange = rendu != null && rendu.sharedMaterial != null && rendu.sharedMaterial.name.Contains("Orange");
                precision = $"taille de {tailleMin:0.000} à {tailleMax:0.000}, orange : {orange}";
                return orange && (float)EditorApplication.timeSinceStartup - debut > 1.2f && tailleMax > tailleMin * 1.05f;
            }, 3f);
            Ajouter("Photo en jeu : le DEA et ses électrodes (Logs/Controle/21_dea_electrodes.png)", null, () =>
            {
                var d = Composant<DeaController>();
                Vector3 dea = d.transform.position;
                Vector3 oeil = Camera.main.transform.position;
                ControleScene.Photo("21_dea_electrodes", oeil, Quaternion.LookRotation(dea - oeil));
                return true;
            });
            Ajouter("Photo en jeu : les 2 ronds verts sur la poitrine, vus d'au-dessus (Logs/Controle/21_ronds_electrodes.png)", null, () =>
            {
                var d = Composant<DeaController>();
                Vector3 droite = d.emplacements[0].transform.position, gauche = d.emplacements[1].transform.position;
                Vector3 milieu = (droite + gauche) * 0.5f;
                Transform pres = Chercher("PresDeLaVictime");
                Vector3 cote = pres != null ? Plat(pres.position - milieu).normalized : Vector3.right;
                Vector3 oeil = milieu + Vector3.up * 0.6f + cote * 0.35f;
                ControleScene.Photo("21_ronds_electrodes", oeil, Quaternion.LookRotation(milieu - oeil));
                // Mesures pour le rapport : le rond de l'aisselle est-il sur la poitrine et à portée de main ?
                Vector3 sternum = Composant<CompteurCompressions>().pointCompression.position;
                rapport.AppendLine($"       Rond de l'aisselle : à {Vector3.Distance(Plat(gauche), Plat(sternum)):0.00} m du sternum, " +
                                   $"{(gauche.y - sternum.y) * 100f:0} cm plus bas que lui" +
                                   (pres != null ? $", à {Vector3.Distance(Plat(gauche), Plat(pres.position)):0.00} m du point « Près de la victime »" : "") +
                                   $" ; rond de la clavicule à {Vector3.Distance(Plat(droite), Plat(sternum)):0.00} m du sternum.");
                return true;
            });
            Ajouter("DEA : la vraie main droite pince l'électrode 1", () =>
            {
                var d = Composant<DeaController>();
                Composant<MainsJoueur>().SimulerPince(1, d.Electrodes[0].transform.position, true);
            }, () => Pincer(Composant<DeaController>().Electrodes[0].transform.position,
                            () => Composant<InteractionsMains>().Tenu(1) == Composant<DeaController>().Electrodes[0]), 2f);
            Ajouter("DEA : la main amène l'électrode sur un rond vert", () =>
            {
                var d = Composant<DeaController>();
                Composant<MainsJoueur>().SimulerPince(1, d.emplacements[0].transform.position, true);
            }, () =>
            {
                var d = Composant<DeaController>();
                float ecart = Vector3.Distance(d.Electrodes[0].transform.position, d.emplacements[0].transform.position);
                precision = $"à {ecart:0.00} m du rond vert, {d.ElectrodesPosees} posée(s)";
                return ecart < 0.12f || d.ElectrodesPosees >= 1;
            }, 2f);
            Ajouter("DEA : la main s'ouvre, l'électrode 1 reste sur la poitrine", () =>
            {
                var d = Composant<DeaController>();
                Composant<MainsJoueur>().SimulerPince(1, d.emplacements[0].transform.position, false);
            }, () =>
            {
                var d = Composant<DeaController>();
                precision = $"{d.ElectrodesPosees} posée(s)";
                // La main doit être vue ouverte au moins une image : sinon le prochain pincement n'en serait pas un nouveau
                return d.ElectrodesPosees == 1 && d.EmplacementDe(d.Electrodes[0]) != null && !Composant<MainsJoueur>().Main(1).pince;
            }, 2f);
            Ajouter("DEA : l'électrode 1 est posée à plat sur la poitrine (pas sur la tranche)", null, () =>
            {
                var d = Composant<DeaController>();
                MeshRenderer rendu = d.Electrodes[0].GetComponentInChildren<MeshRenderer>();
                Vector3 taille = rendu != null ? rendu.bounds.size : Vector3.one;
                float angle = 0f;
                foreach (string nom in new[] { "EmplacementDroite/AttacheElectrode", "EmplacementGauche/AttacheElectrode" })
                {
                    Transform attache = Chercher(nom);
                    angle = Mathf.Max(angle, attache != null ? Vector3.Angle(attache.up, Vector3.up) : 180f);
                }
                precision = $"électrode {taille.x * 100f:0.0} × {taille.y * 100f:0.0} × {taille.z * 100f:0.0} cm (la hauteur doit être l'épaisseur), attaches inclinées jusqu'à {angle:0}° (180 = absentes : relancer l'installateur)";
                return angle < 25f && taille.y < Mathf.Min(taille.x, taille.z) * 0.6f;
            }, 2f);
            Ajouter("Montre : la page À FAIRE coche l'électrode 1", null, () =>
            {
                string texte = Composant<MontreConnectee>().TexteAFaire(ScenarioStepId.Aed);
                precision = texte.Replace("\n", " / ");
                return texte.Contains("#5BE07A>●</color> Électrode 1") && texte.Contains("#9AA8B8>○</color> Électrode 2");
            });
            Ajouter("DEA : la vraie main droite pince l'électrode 2", () =>
            {
                var d = Composant<DeaController>();
                Composant<MainsJoueur>().SimulerPince(1, d.Electrodes[1].transform.position, true);
            }, () => Pincer(Composant<DeaController>().Electrodes[1].transform.position,
                            () => Composant<InteractionsMains>().Tenu(1) == Composant<DeaController>().Electrodes[1]), 2f);
            Ajouter("DEA : la main sort de la vue du casque un instant, elle garde l'électrode", () => Composant<MainsJoueur>().SimulerPerte(1), () =>
            {
                precision = "l'électrode a été lâchée tout de suite";
                return (float)EditorApplication.timeSinceStartup - debut > 0.3f && Composant<InteractionsMains>().Tenu(1) == Composant<DeaController>().Electrodes[1];
            }, 2f);
            Ajouter("DEA : l'électrode tenue à 24 cm du rond de l'aisselle, le rond grossit (« lâche ici »)", () =>
            {
                Composant<MainsJoueur>().SimulerPince(1, PresDuRondDeLAisselle(), true);
            }, () =>
            {
                var d = Composant<DeaController>();
                Transform rond = d.emplacements[1].transform.Find("Repere");
                precision = $"cible : {(d.Cible != null ? d.Cible.name : "aucune")}, rond : {(rond != null ? rond.localScale.x.ToString("0.000") : "introuvable")}, {d.ElectrodesPosees} posée(s)";
                return d.Cible == d.emplacements[1] && (rond == null || rond.localScale.x > 0.095f);
            }, 2f);
            Ajouter("Photo en jeu : le rond de l'aisselle visé, vu par le joueur (Logs/Controle/21_rond_vise.png)", null, () =>
            {
                Vector3 oeil = Camera.main.transform.position;
                ControleScene.Photo("21_rond_vise", oeil, Quaternion.LookRotation(Composant<DeaController>().emplacements[1].transform.position - oeil));
                return true;
            });
            Ajouter("DEA : la main s'ouvre à côté du rond, l'électrode 2 va quand même dessus", () =>
            {
                Composant<MainsJoueur>().SimulerPince(1, PresDuRondDeLAisselle(), false);
            }, () =>
            {
                var d = Composant<DeaController>();
                precision = $"{d.ElectrodesPosees} posée(s), électrode 2 à {Vector3.Distance(d.Electrodes[1].transform.position, d.emplacements[1].transform.position):0.00} m du rond";
                return d.ElectrodesPosees == 2 && d.EmplacementDe(d.Electrodes[1]) == d.emplacements[1] && d.Cible == null;
            }, 2f);
            Ajouter("DEA : le rond de l'aisselle reprend sa taille", () => Composant<MainsJoueur>().ArreterSimulations(), () =>
            {
                Transform rond = Composant<DeaController>().emplacements[1].transform.Find("Repere");
                return rond == null || rond.localScale.x < 0.09f; // Taille normale (0,06), ou le clignotement de l'aide (jusqu'à 0,081)
            }, 2f);
            Ajouter("DEA : analyse puis « Choc conseillé »", null, () => { var d = Composant<DeaController>(); return d.ecran != null && d.ecran.text.Contains("Choc conseillé"); }, 6f);
            Ajouter("DEA : la vraie main touche le bouton rouge → choc", () => Composant<MainsJoueur>().SimulerPince(1, Composant<DeaController>().boutonChoc.transform.position, false), () => A(ScenarioStepId.End));
            Ajouter("Fin : le bilan attend la fin de l'évacuation (il apparaîtra dans l'ambulance)", () => Composant<MainsJoueur>().ArreterSimulations(),
                    () => Evacuation.AttendLaFin && !Composant<BilanController>().panneau.activeSelf);
            Ajouter("Fin : la sirène retentit (sur le toit de l'ambulance)", null, () =>
            {
                var a = Composant<Ambulancier>();
                AudioSource sirene = a != null && a.ArriveeEnRoulant && a.sirene != null ? a.sirene : Composant<FinScenario>()?.GetComponent<AudioSource>();
                if (a != null && a.ambulance != null) ambulanceAvant = a.ambulance.transform.position;
                return sirene != null && sirene.isPlaying;
            }, 4f);
            Ajouter("Fin : l'ambulance arrive en roulant dans la rue", null, () =>
            {
                var a = Composant<Ambulancier>();
                float roule = a.ambulance != null ? Vector3.Distance(a.ambulance.transform.position, ambulanceAvant) : 0f;
                precision = $"en route {a.AmbulanceEnRoute}, a roulé {roule:0.0} m";
                return a.ArriveeEnRoulant && (a.AmbulanceEnRoute || a.AmbulanceGaree) && roule > 3f;
            }, 6f);
            Ajouter("Fin : l'ambulance se gare, portes arrière ouvertes à 4–6 m de la victime, la sirène se tait", null, () =>
            {
                var a = Composant<Ambulancier>();
                Transform amb = a.ambulance.transform;
                var caisse = amb.GetComponent<BoxCollider>();
                Vector3 portes = amb.TransformPoint(new Vector3(0f, 0f, caisse != null ? caisse.center.z - caisse.size.z * 0.5f : -2.2f));
                float distance = Vector3.Distance(Plat(portes), Plat(Composant<CompteurCompressions>().pointCompression.position));
                bool ouvertes = a.portesOuvertes != null && a.portesOuvertes.activeInHierarchy;
                precision = $"garée {a.AmbulanceGaree}, portes ouvertes {ouvertes}, à {distance:0.0} m de la victime, sirène {(a.sirene != null && a.sirene.isPlaying ? "allumée" : "éteinte")}";
                return a.AmbulanceGaree && ouvertes && distance >= 4f && distance <= 6.5f && (a.sirene == null || !a.sirene.isPlaying);
            }, 15f);
            Ajouter("Photo en jeu : l'ambulance garée, vue par le joueur (Logs/Controle/23_ambulance_garee.png)", null, () =>
            {
                Camera cam = Camera.main;
                Vector3 cible = Composant<Ambulancier>().ambulance.transform.position + Vector3.up * 1f;
                ControleScene.Photo("23_ambulance_garee", cam.transform.position, Quaternion.LookRotation(cible - cam.transform.position));
                return true;
            });
            Ajouter("Fin : l'arrière de l'ambulance a un intérieur (plancher, armoires, plafonnier), plus un aplat noir", null, () =>
            {
                var a = Composant<Ambulancier>();
                var noms = new HashSet<string>();
                foreach (Transform t in a.ambulance.GetComponentsInChildren<Transform>(true)) noms.Add(t.name);
                string[] manquants = Array.FindAll(new[] { "PlancherOuverture", "Plafonnier", "ArmoireGauche", "ArmoireDroite" }, n => !noms.Contains(n));
                precision = manquants.Length > 0 ? "manquants : " + string.Join(", ", manquants) : null;
                return manquants.Length == 0;
            });
            Ajouter("Fin : l'ambulancier marche les bras baissés (pas en T)", null, () =>
            {
                var a = Composant<Ambulancier>();
                return a.personnage.gameObject.activeSelf && a.personnage.IsWalking && BrasBaisses(a.personnage);
            }, 10f);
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
            Ajouter("Fin : la victime bouge sous les mains de l'ambulancier", () => { poitrineMin = float.MaxValue; poitrineMax = float.MinValue; }, () =>
            {
                var v = Composant<VictimeRCR>();
                if (v == null) { precision = "VictimeRCR introuvable"; return false; }
                float y = v.HauteurPoitrine;
                poitrineMin = Mathf.Min(poitrineMin, y);
                poitrineMax = Mathf.Max(poitrineMax, y);
                var a = Composant<Ambulancier>();
                precision = $"la poitrine a bougé de {(poitrineMax - poitrineMin) * 100f:0.0} cm (source : {v.Source}, mains de l'ambulancier : {v.AmplitudeAmbulancier * 100f:0.0} cm, " +
                            $"enfoncement : {v.Enfoncement * 100f:0.0} cm, ambulancier en train de masser : {a != null && a.EnTrainDeMasser}, relié : {v.ambulancier != null})";
                return (float)EditorApplication.timeSinceStartup - debut > 3f && poitrineMax - poitrineMin > 0.01f;
            }, 5f, true);

            // La nouvelle fin : soulever la victime avec l'ambulancier, pousser la civière jusqu'à l'ambulance, y monter
            Ajouter("Fin : la civière est sortie de l'ambulance", null, () =>
            {
                var e = Composant<Evacuation>();
                return e != null && e.civiere != null && e.civiere.gameObject.activeInHierarchy;
            }, 5f);
            Ajouter("Fin : on entend la ville et le moteur de l'ambulance pendant l'évacuation (plus de silence)", null, () => Composant<Evacuation>().AmbianceEnCours, 3f);
            Ajouter("Fin : l'ambulancier amène la civière en la tenant à deux mains (elle ne le suit plus toute seule)", null, () =>
            {
                var e = Composant<Evacuation>();
                precision = $"phase {e.EtapeEvacuation}";
                return e.CiviereAmeneeEnLaTenant;
            }, 45f);
            Ajouter("Fin : le cœur repart, l'ambulancier amène la civière à côté de la victime ; poignée verte sur ses jambes", null, () =>
            {
                var e = Composant<Evacuation>();
                precision = $"phase {e.EtapeEvacuation}";
                return e.EtapeEvacuation == Evacuation.Phase.Soulever && e.poigneeJambes.Active;
            }, 45f);
            Ajouter("Fin : la civière est posée à côté de la victime", null, () =>
            {
                var e = Composant<Evacuation>();
                Vector3 poitrine = Composant<CompteurCompressions>().pointCompression.position;
                float ecart = Vector3.Distance(Plat(e.civiere.position), Plat(poitrine));
                precision = $"civière à {ecart:0.00} m de la poitrine";
                return ecart > 0.5f && ecart < 1.6f;
            });
            Ajouter("Photo en jeu : la civière à côté de la victime, poignée verte sur les jambes (Logs/Controle/24_civiere.png)", null, () =>
            {
                PhotoCiviere("24_civiere");
                return true;
            });
            Ajouter("Fin : l'ambulancier est penché à la tête de la victime, ses mains sous ses épaules", null, () =>
            {
                var e = Composant<Evacuation>();
                Animator soignant = Composant<Ambulancier>().personnage.GetComponentInChildren<Animator>();
                Animator corps = e.victime.GetComponentInChildren<Animator>();
                if (e.PoseAmbulancier == null || soignant == null || corps == null || !soignant.isHuman || !corps.isHuman) { precision = "PoseIK ou squelettes introuvables (relancer l'installateur)"; return false; }
                Vector3 mg = soignant.GetBoneTransform(HumanBodyBones.LeftHand).position, md = soignant.GetBoneTransform(HumanBodyBones.RightHand).position;
                Vector3 eg = corps.GetBoneTransform(HumanBodyBones.LeftUpperArm).position, ed = corps.GetBoneTransform(HumanBodyBones.RightUpperArm).position;
                float ecart = Mathf.Max(Mathf.Min(Vector3.Distance(mg, eg), Vector3.Distance(mg, ed)), Mathf.Min(Vector3.Distance(md, eg), Vector3.Distance(md, ed)));
                precision = $"penché {e.AmbulancierPenche} (accroupi {e.PoseAmbulancier.Accroupi:0.00}), mains à {ecart * 100f:0} cm des épaules";
                return e.AmbulancierPenche && e.PoseAmbulancier.Accroupi > 0.8f && ecart < 0.3f;
            }, 4f);
            Ajouter("Fin : la vraie main droite s'approche de la poignée des jambes",
                    () => Composant<MainsJoueur>().SimulerPince(1, Composant<Evacuation>().poigneeJambes.transform.position, false),
                    () => !Composant<MainsJoueur>().Main(1).pince, 2f);
            Ajouter("Fin : la main pince la poignée des jambes → l'ambulancier compte « à trois, on soulève »",
                    () => Composant<MainsJoueur>().SimulerPince(1, Composant<Evacuation>().poigneeJambes.transform.position, true), () =>
            {
                var e = Composant<Evacuation>();
                var a = Composant<Ambulancier>();
                return Pincer(e.poigneeJambes.transform.position, () => e.poigneeJambes.Tenue) && a.bulle != null && a.bulle.texte.text.Contains("trois");
            }, 2f);
            Ajouter("Fin : le suivi perd la main 0,2 s pendant le compte : le compte continue",
                    () => Composant<MainsJoueur>().SimulerPince(1, Composant<Evacuation>().poigneeJambes.transform.position, false), () =>
            {
                var e = Composant<Evacuation>();
                if ((float)EditorApplication.timeSinceStartup - debut < 0.2f) return false;
                bool tenue = Pincer(e.poigneeJambes.transform.position, () => e.poigneeJambes.Tenue);
                precision = $"main reprise {tenue}, plus longue perte tolérée {e.PlusLonguePerteToleree:0.00} s (marge {e.toleranceLacher:0.00} s), phase {e.EtapeEvacuation}";
                return tenue && e.PlusLonguePerteToleree > 0.05f;
            }, 2f);
            Ajouter("Fin : la victime est soulevée à deux et posée sur la civière, attachée par les sangles", null, () =>
            {
                var e = Composant<Evacuation>();
                if (e.poigneeJambes.Active) Composant<MainsJoueur>().SimulerPince(1, e.poigneeJambes.transform.position, true); // La main suit les jambes
                float hauteur = Composant<VictimeRCR>().HauteurPoitrine - e.civiere.position.y;
                precision = $"phase {e.EtapeEvacuation}, poitrine à {hauteur:0.00} m du sol";
                return e.PatientSurLaCiviere && e.victime.IsChildOf(e.civiere) && hauteur > 0.75f && e.sangles != null && e.sangles.activeSelf;
            }, 12f); // Le levage se fait maintenant en 4 temps (environ 4 s) après le compte « à trois »
            Ajouter("Fin : pendant le levage, la victime a croisé les bras et serré les jambes", null, () =>
            {
                var e = Composant<Evacuation>();
                if (e.PoseVictime == null) { precision = "PoseIK de la victime introuvable (relancer l'installateur)"; return false; }
                precision = $"bras croisés {e.PoseVictime.BrasCroises:0.00}, jambes serrées {e.PoseVictime.JambesSerrees:0.00}";
                return e.PoseVictime.BrasCroises > 0.9f && e.PoseVictime.JambesSerrees > 0.9f;
            }, 2f);
            Ajouter("Fin : la poignée des jambes est restée dans la main pendant le levage (elle ne s'envole plus)", null, () =>
            {
                var e = Composant<Evacuation>();
                precision = $"écart maximal poignée – main {e.EcartPoigneeMain * 100f:0.0} cm";
                return e.EcartPoigneeMain < 0.05f;
            });
            Ajouter("Fin : la victime est alignée sur la civière (tête côté oreiller, pieds sur la civière)", null, () =>
            {
                var e = Composant<Evacuation>();
                Animator corps = e.victime.GetComponentInChildren<Animator>();
                if (corps == null || !corps.isHuman) { precision = "squelette de la victime introuvable"; return false; }
                Vector3 tete = e.civiere.InverseTransformPoint(corps.GetBoneTransform(HumanBodyBones.Head).position);
                Vector3 pieds = e.civiere.InverseTransformPoint((corps.GetBoneTransform(HumanBodyBones.LeftFoot).position + corps.GetBoneTransform(HumanBodyBones.RightFoot).position) * 0.5f);
                float bord = e.demiLongueurCiviere + 0.12f, demiLargeur = e.largeurCiviere * 0.5f;
                precision = $"tête à x {tete.x:0.00} z {tete.z:0.00}, pieds à x {pieds.x:0.00} z {pieds.z:0.00} (civière : ±{demiLargeur:0.00} × ±{e.demiLongueurCiviere:0.00} m)";
                return Mathf.Abs(tete.x) < demiLargeur && Mathf.Abs(pieds.x) < demiLargeur && tete.z > pieds.z && tete.z < bord && pieds.z > -bord;
            });
            Ajouter("Fin : les sangles passent au-dessus du corps (pas à travers)", null, () =>
            {
                bool ok = Composant<Evacuation>().SanglesAuDessusDuCorps(out string detail);
                precision = detail;
                return ok;
            }, 2f);
            Ajouter("Fin : la main s'ouvre, la poignée des jambes s'éteint",
                    () => Composant<MainsJoueur>().SimulerPince(1, Composant<Evacuation>().poigneeJambes.transform.position, false),
                    () => !Composant<MainsJoueur>().Main(1).pince && !Composant<Evacuation>().poigneeJambes.Active && Composant<InteractionsMains>().Tenu(1) == null, 2f);
            Ajouter("Fin : la poignée verte au pied de la civière s'allume (pousser jusqu'à l'ambulance)", null, () =>
            {
                var e = Composant<Evacuation>();
                precision = $"phase {e.EtapeEvacuation}";
                return e.EtapeEvacuation == Evacuation.Phase.Pousser && e.poigneePousser.Active;
            }, 10f);
            Ajouter("Photo en jeu : la victime attachée sur la civière (Logs/Controle/24_victime_sur_civiere.png)", null, () =>
            {
                PhotoCiviere("24_victime_sur_civiere");
                return true;
            });
            Ajouter("Fin : la main pince la poignée de la civière : le joueur se retrouve derrière et la pousse", () =>
            {
                joueurAvantCiviere = Plat(Camera.main.transform.position);
                Composant<MainsJoueur>().SimulerPince(1, Composant<Evacuation>().poigneePousser.transform.position, true);
            }, () =>
            {
                var e = Composant<Evacuation>();
                bool tenue = Pincer(e.poigneePousser.transform.position, () => e.poigneePousser.Tenue); // La main reste sur la poignée
                precision = $"tenue {tenue}, avancée {e.Progression * 100f:0} %";
                return tenue && e.Progression > 0.1f;
            }, 8f);
            Ajouter("Fin : la civière roule jusqu'aux portes arrière, le joueur avance avec elle", null, () =>
            {
                var e = Composant<Evacuation>();
                if (e.poigneePousser.Active) Composant<MainsJoueur>().SimulerPince(1, e.poigneePousser.transform.position, true);
                float pres = Vector3.Distance(Plat(Camera.main.transform.position), Plat(e.poigneePousser.transform.position));
                float parcouru = Vector3.Distance(Plat(Camera.main.transform.position), joueurAvantCiviere);
                precision = $"phase {e.EtapeEvacuation}, avancée {e.Progression * 100f:0} %, joueur à {pres:0.0} m de la poignée, à {parcouru:0.0} m de sa place de départ";
                return e.EtapeEvacuation >= Evacuation.Phase.Chargement && pres < 1.2f && parcouru > 2f;
            }, 20f);
            Ajouter("Fin : la main lâche la civière",
                    () => Composant<MainsJoueur>().SimulerPince(1, Composant<Evacuation>().poigneePousser.transform.position, false),
                    () => !Composant<MainsJoueur>().Main(1).pince, 2f);
            Ajouter("Fin : la civière monte dans l'ambulance, l'ambulancier dit de monter", () => Composant<MainsJoueur>().ArreterSimulations(), () =>
            {
                var e = Composant<Evacuation>();
                var a = Composant<Ambulancier>();
                precision = $"phase {e.EtapeEvacuation}";
                return e.EtapeEvacuation >= Evacuation.Phase.Interieur
                       || (e.EtapeEvacuation == Evacuation.Phase.Chargement && a.bulle != null && a.bulle.texte.text.Contains("Monte"));
            }, 8f);
            Ajouter("Fin : fondu au noir, le joueur est à l'arrière de l'ambulance à côté de l'ambulancier, la victime sur la civière", null, () =>
            {
                var e = Composant<Evacuation>();
                Vector3 cam = Camera.main.transform.position;
                float joueur = Vector3.Distance(Plat(cam), Plat(e.interieurJoueur.position));
                float ambulancier = Vector3.Distance(Plat(cam), Plat(Composant<Ambulancier>().personnage.transform.position));
                float civiere = Vector3.Distance(e.civiere.position, e.interieurCiviere.position);
                precision = $"joueur à {joueur:0.00} m de sa place, ambulancier à {ambulancier:0.0} m de lui, civière à {civiere:0.00} m de sa place";
                return e.interieur.activeInHierarchy && FonduFini() && joueur < 0.3f && ambulancier < 2.5f && civiere < 0.05f && e.victime.IsChildOf(e.civiere);
            }, 10f);
            Ajouter("Fin : dans l'ambulance, le joueur est assis (vue à hauteur d'une personne assise)", null, () =>
            {
                var g = Composant<KneelHeightAdjuster>();
                float yeux = Camera.main.transform.position.y - Composant<Unity.XR.CoreUtils.XROrigin>().transform.position.y;
                precision = $"assis {g != null && g.AssisDansLAmbulance}, yeux à {yeux:0.00} m du plancher";
                return g != null && g.AssisDansLAmbulance && yeux < 1.35f;
            }, 2f);
            Ajouter("Fin : l'ambulancier dit « Bon travail, tu lui as sauvé la vie »", null, () =>
            {
                var a = Composant<Ambulancier>();
                return a.bulle != null && a.bulle.texte.gameObject.activeInHierarchy && a.bulle.texte.text.Contains("sauvé la vie");
            }, 4f);
            Ajouter("Fin : dans l'ambulance, on entend le moteur et le moniteur cardiaque", null, () =>
            {
                var e = Composant<Evacuation>();
                return e.sonRoute != null && e.sonRoute.isPlaying;
            }, 2f);
            Ajouter("Photo en jeu : dans l'ambulance, ce que voit le joueur (Logs/Controle/25_interieur_ambulance.png)", null, () =>
            {
                var e = Composant<Evacuation>();
                Vector3 oeil = Camera.main.transform.position;
                Vector3 cible = (e.civiere.position + Composant<Ambulancier>().personnage.transform.position) * 0.5f + Vector3.up * 0.9f;
                ControleScene.Photo("25_interieur_ambulance", oeil, Quaternion.LookRotation(cible - oeil));
                return true;
            });
            Ajouter("Fin : le bilan apparaît (dans l'ambulance)", null, () =>
            {
                var b = Composant<BilanController>();
                var etoiles = Texte("TexteEtapes");
                return b.panneau.activeSelf && etoiles != null && etoiles.text.Contains("*") && Composant<Evacuation>().EtapeEvacuation == Evacuation.Phase.Terminee;
            }, 8f);
            Ajouter("Fin : le bilan compte les gifles (Gifles : 1)", null, () =>
            {
                var etapes = Texte("TexteEtapes");
                precision = etapes != null ? etapes.text.Replace("\n", " / ") : "texte des étapes introuvable";
                return etapes != null && etapes.text.Contains("Gifles : 1");
            });
            Ajouter("Fin : le bilan apparaît presque droit devant (moins de 15° sur le côté, à 1,1 – 1,5 m)", null, () =>
            {
                Transform cam = Camera.main.transform;
                Vector3 vers = Plat(Composant<BilanController>().transform.position - cam.position);
                float angle = Vector3.Angle(Plat(cam.forward), vers);
                precision = $"{angle:0}° sur le côté, à {vers.magnitude:0.00} m";
                return angle < 15f && vers.magnitude > 1.1f && vers.magnitude < 1.5f;
            });
            Ajouter("Photo en jeu : le bilan dans l'ambulance (Logs/Controle/25_bilan_ambulance.png)", null, () =>
            {
                Vector3 oeil = Camera.main.transform.position;
                Vector3 bilan = Composant<BilanController>().panneau.transform.position;
                ControleScene.Photo("25_bilan_ambulance", oeil, Quaternion.LookRotation(bilan - oeil));
                return true;
            });

            Ajouter("Retour à l'accueil (bouton ACCUEIL de la montre, touché 2 fois pour confirmer)", () => { Appuyer("BoutonAccueil"); Appuyer("BoutonAccueil"); }, () => A(ScenarioStepId.Welcome));
            Ajouter("Remise à zéro : téléphone rangé dans la poche", null, () => TelephoneEnPoche(), 2f);
            Ajouter("Remise à zéro : DEA à sa place", null, () => Vector3.Distance(Position("DEA"), departDEA) < 0.05f, 2f);
            Ajouter("Remise à zéro : électrodes rangées sur le DEA, pas prenables tant qu'il est dans sa borne", null, () =>
            {
                var d = Composant<DeaController>();
                precision = string.Join(", ", Array.ConvertAll(d.Electrodes, e => $"{e.name} {(e.enabled ? "prenable" : "bloquée")}{(e.isSelected ? " (tenue)" : "")}"));
                return Array.TrueForAll(d.Electrodes, e => !e.isSelected && !e.enabled) && !d.PeutServir;
            }, 2f);
            Ajouter("Remise à zéro : passant à sa place", null, () => { var p = Composant<PassantDEA>(); return p.Actuel == PassantDEA.Etat.Attente && Vector3.Distance(p.personnage.transform.position, departPassant) < 0.05f; }, 2f);
            Ajouter("Remise à zéro : le piéton est de nouveau debout, la voiture repartie au loin", null, () =>
            {
                var a = Composant<AccidentVoiture>();
                return !a.Termine && Vector3.Angle(a.victime.up, Vector3.up) < 10f && Vector3.Distance(a.voiture.position, a.departVoiture.position) < 0.1f;
            }, 2f);
            Ajouter("Remise à zéro : ambulancier et bilan cachés", null, () => !Composant<Ambulancier>().personnage.gameObject.activeSelf && !Composant<BilanController>().panneau.activeSelf, 2f);
            Ajouter("Remise à zéro : civière et intérieur de l'ambulance cachés, la victime n'est plus sur la civière", null, () =>
            {
                var e = Composant<Evacuation>();
                return e.EtapeEvacuation == Evacuation.Phase.Aucune && !e.civiere.gameObject.activeSelf && !e.interieur.activeSelf
                       && !e.victime.IsChildOf(e.civiere) && !e.PatientSurLaCiviere;
            }, 2f);
            Ajouter("Remise à zéro : le joueur est revenu à son point de départ (zone d'entraînement)", null, () =>
            {
                float ecart = Vector3.Distance(Plat(Camera.main.transform.position), departJoueur);
                precision = $"à {ecart:0.00} m du départ";
                return ecart < 0.15f && FonduFini();
            }, 3f);

            Ajouter("Mode Examen : démarrer", () => Composant<WristMenuController>().CommencerExamen(), () => A(ScenarioStepId.SecureArea) && ModeJeu.EstExamen);
            Ajouter("Mode Examen : aucun repère", null, () => !Actif("Danger_1/Repere"), 2f);
            Ajouter("Mode Examen : la montre ne donne aucune aide", null, () => Composant<MontreConnectee>().TexteAFaire(ScenarioStepId.SecureArea).Contains("aucune aide"));
            Ajouter("Mode Examen : retour à l'accueil", () => { Scenario().BackToHome(); ModeJeu.Choisir(Mode.Guide); }, () => A(ScenarioStepId.Welcome));

            // Aller chercher le DEA soi-même, au lieu d'envoyer le passant : le prendre dans sa borne, le poser dans le cercle vert
            Ajouter("DEA soi-même : à l'étape Alerter, une poignée verte brille sur le DEA, dans sa borne (électrodes pas encore prenables)",
                    () => { Composant<MainsJoueur>().ArreterSimulations(); Scenario().GoToStep(ScenarioStepId.CallForHelp); }, () =>
            {
                var p = Composant<PorterDEA>();
                if (p == null || p.poignee == null) { precision = "PorterDEA introuvable (relance l'installateur)"; return false; }
                var d = Composant<DeaController>();
                precision = $"étape {Scenario().CurrentStep}, poignée active {p.poignee.Active} (lueur {(p.poignee.lueur != null && p.poignee.lueur.gameObject.activeInHierarchy)}), " +
                            $"DEA à {Vector3.Distance(Position("DEA"), departDEA):0.00} m de sa borne, DEA près de la victime {d.PeutServir}, " +
                            $"électrode 1 {(d.Electrodes[0].enabled ? "prenable" : "bloquée")}{(d.Electrodes[0].isSelected ? " (tenue)" : "")}";
                return A(ScenarioStepId.CallForHelp) && p.Disponible && p.poignee.Active && p.poignee.lueur != null && p.poignee.lueur.gameObject.activeInHierarchy
                       && Vector3.Distance(Position("DEA"), departDEA) < 0.05f && !d.PeutServir && !d.Electrodes[0].enabled;
            }, 2f);
            Ajouter("DEA soi-même : une flèche verte « DEA » flotte au-dessus de la borne (mode Guidé)", null, () =>
            {
                var p = Composant<PorterDEA>();
                precision = p == null ? "PorterDEA introuvable" : $"balise {(p.balise != null ? (p.BaliseVisible ? "visible" : "cachée") : "absente (relancer l'installateur)")}";
                return p != null && p.balise != null && p.BaliseVisible;
            }, 2f);
            Ajouter("Photo en jeu : la poignée verte du DEA dans sa borne (Logs/Controle/27_dea_borne.png)", null, () =>
            {
                Vector3 poignee = Composant<PorterDEA>().poignee.transform.position;
                Transform station = Chercher("StationDEA");
                Vector3 devant = station != null ? Plat(station.forward).normalized : Vector3.forward;
                Vector3 oeil = poignee + devant * 1.1f + Vector3.up * 0.45f;
                ControleScene.Photo("27_dea_borne", oeil, Quaternion.LookRotation(poignee - oeil));
                return true;
            });
            Ajouter("DEA soi-même : la vraie main droite pince la poignée verte → elle prend le DEA (pas de téléportation)",
                    () => Composant<MainsJoueur>().SimulerPince(1, Composant<PorterDEA>().poignee.transform.position, true),
                    () => Pincer(Composant<PorterDEA>().poignee.transform.position,
                                 () => Composant<InteractionsMains>().Tenu(1) == Composant<PorterDEA>().poignee && Composant<PorterDEA>().Porte), 2f);
            Ajouter("DEA soi-même : la flèche verte disparaît quand on porte le DEA", null, () => { var p = Composant<PorterDEA>(); return p != null && !p.BaliseVisible; }, 2f);
            Ajouter("DEA soi-même : le DEA suit la main, le cercle vert montre où le poser", () =>
            {
                Composant<MainsJoueur>().SimulerPince(1, MiCheminDEA() + Vector3.up * 1.0f, true);
            }, () =>
            {
                var p = Composant<PorterDEA>();
                Vector3 main = Composant<MainsJoueur>().Main(1).PointDePince;
                Vector3 centre = p.dea.Forme.center;
                precision = $"DEA à {Vector3.Distance(Plat(centre), Plat(main)):0.00} m de la main, {(main.y - centre.y) * 100f:0} cm sous elle, cercle visible {p.cercle.gameObject.activeInHierarchy}";
                return p.Porte && Vector3.Distance(Plat(centre), Plat(main)) < 0.15f && centre.y < main.y && main.y - centre.y < 0.4f
                       && p.cercle.gameObject.activeInHierarchy;
            }, 2f);
            Ajouter("DEA soi-même : lâché loin du cercle, il tombe au sol (on peut le reprendre)",
                    () => Composant<MainsJoueur>().SimulerPince(1, MiCheminDEA() + Vector3.up * 1.0f, false), () =>
            {
                var p = Composant<PorterDEA>();
                Bounds forme = p.dea.Forme;
                float hauteur = forme.min.y - (MiCheminDEA().y);
                precision = $"porté {p.Porte}, dessous du DEA à {hauteur * 100f:0} cm du sol de départ, poignée active {p.poignee.Active}";
                return !p.Porte && p.poignee.Active && !p.PoseParLeJoueur && Mathf.Abs(hauteur) < 0.6f
                       && Vector3.Distance(Plat(forme.center), Plat(p.dea.positionCible.position)) > p.rayonDepot;
            }, 2f);
            Ajouter("DEA soi-même : la main reprend le DEA par terre",
                    () => Composant<MainsJoueur>().SimulerPince(1, Composant<PorterDEA>().poignee.transform.position, true),
                    () => Pincer(Composant<PorterDEA>().poignee.transform.position,
                                 () => Composant<InteractionsMains>().Tenu(1) == Composant<PorterDEA>().poignee && Composant<PorterDEA>().Porte), 2f);
            Ajouter("DEA soi-même : l'étape change (appel terminé) pendant qu'on le porte : la main le garde", () => Scenario().GoToStep(ScenarioStepId.Cpr), () =>
            {
                var p = Composant<PorterDEA>();
                Composant<MainsJoueur>().SimulerPince(1, p.poignee.transform.position, true); // La main reste pincée
                return A(ScenarioStepId.Cpr) && (float)EditorApplication.timeSinceStartup - debut > 0.4f && p.Porte
                       && Composant<InteractionsMains>().Tenu(1) == p.poignee;
            }, 2f);
            Ajouter("DEA soi-même : la main amène le DEA au-dessus du cercle vert",
                    () => Composant<MainsJoueur>().SimulerPince(1, Composant<PorterDEA>().cercle.position + Vector3.up * 0.8f, true), () =>
            {
                var p = Composant<PorterDEA>();
                return p.Porte && Vector3.Distance(Plat(p.dea.Forme.center), Plat(p.cercle.position)) < 0.3f;
            }, 2f);
            Ajouter("DEA soi-même : la main s'ouvre → le DEA est posé à côté de la victime, le cercle disparaît",
                    () => Composant<MainsJoueur>().SimulerPince(1, Composant<PorterDEA>().cercle.position + Vector3.up * 0.8f, false), () =>
            {
                var p = Composant<PorterDEA>();
                precision = $"posé par le joueur {p.PoseParLeJoueur}, à sa place {DEAProcheDeSaPlace()}, poignée active {p.poignee.Active}, cercle visible {p.cercle.gameObject.activeInHierarchy}";
                return !p.Porte && p.PoseParLeJoueur && DEAProcheDeSaPlace() && p.dea.ACoteDeLaVictime && !p.poignee.Active && !p.cercle.gameObject.activeInHierarchy;
            }, 2f);
            Ajouter("DEA soi-même : le passant n'y va plus (« Vous avez déjà le DEA ! »)", () => Composant<PassantDEA>().Envoyer(), () =>
                (float)EditorApplication.timeSinceStartup - debut > 0.3f && Composant<PassantDEA>().Actuel == PassantDEA.Etat.Attente, 2f);
            Ajouter("DEA soi-même : à l'étape DEA, le passant reste là et les électrodes se prennent", () =>
            {
                Composant<MainsJoueur>().ArreterSimulations();
                Scenario().GoToStep(ScenarioStepId.Aed);
            }, () =>
            {
                var d = Composant<DeaController>();
                var passant = Composant<PassantDEA>();
                precision = $"passant {passant.Actuel}, électrodes prenables {d.PeutServir}, écran « {(d.ecran != null ? d.ecran.text.Replace("\n", " ") : "")} »";
                return A(ScenarioStepId.Aed) && (float)EditorApplication.timeSinceStartup - debut > 0.5f && passant.Actuel == PassantDEA.Etat.Attente
                       && d.PeutServir && d.Electrodes[0].enabled && d.ecran != null && d.ecran.text.Contains("électrode");
            }, 2f);
            Ajouter("DEA soi-même : retour à l'accueil, le DEA retourne dans sa borne", () => Scenario().BackToHome(), () =>
            {
                var p = Composant<PorterDEA>();
                return A(ScenarioStepId.Welcome) && Vector3.Distance(Position("DEA"), departDEA) < 0.05f && !p.DejaPris && !p.poignee.Active
                       && !p.cercle.gameObject.activeInHierarchy && FonduFini();
            }, 3f);

            // Jouer sans manettes : se téléporter en pinçant (viser, relâcher), et le mode assis.
            // D'abord la main gauche : elle porte la montre, elle ne se téléporte pas (sauf si la droite tient quelque chose)
            Ajouter("DEA : à l'étape DEA sans DEA (mode Guidé), le passant laisse d'abord le choix (« borne verte »)", () =>
            {
                var p = Composant<PassantDEA>();
                typeof(PassantDEA).GetMethod("OnStepChanged", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(p, new object[] { ScenarioStepId.Aed });
            }, () =>
            {
                var p = Composant<PassantDEA>();
                string dit = p.bulle != null && p.bulle.texte != null ? p.bulle.texte.text : "";
                precision = $"laisse le choix {p.LaisseLeChoix}, état {p.Actuel}, dit « {dit} »";
                return p.LaisseLeChoix && p.Actuel == PassantDEA.Etat.Attente && dit.Contains("borne verte");
            }, 2f);
            Ajouter("DEA : fin de l'essai, le passant revient à sa place", () => Composant<PassantDEA>().Reinitialiser(), () =>
            {
                var p = Composant<PassantDEA>();
                return !p.LaisseLeChoix && p.Actuel == PassantDEA.Etat.Attente;
            }, 2f);
            Ajouter("Mains seules : la main gauche s'ouvre devant le joueur (la droite n'est pas suivie)", () =>
            {
                var mains = Composant<MainsJoueur>();
                mains.ArreterSimulation(1);
                mains.SimulerPince(0, DevantLeJoueur(true), false);
            }, () => (float)EditorApplication.timeSinceStartup - debut > 0.3f && !Composant<MainsJoueur>().Main(0).pince && FonduFini(), 3f);
            Ajouter("Mains seules : la main gauche pince en visant le sol → pas d'arc (seule la main droite téléporte)", () =>
            {
                joueurAvantGauche = Plat(Camera.main.transform.position);
                Composant<MainsJoueur>().SimulerPince(0, DevantLeJoueur(true), true);
            }, () =>
            {
                Composant<MainsJoueur>().SimulerPince(0, DevantLeJoueur(true), true); // La main reste pincée
                var t = Composant<TeleportationMains>();
                if (t == null) { precision = "TeleportationMains introuvable (relance l'installateur)"; return false; }
                precision = $"vise {t.Vise}, arc affiché {t.arc != null && t.arc.enabled}";
                return (float)EditorApplication.timeSinceStartup - debut > 0.6f && !t.Vise && (t.arc == null || !t.arc.enabled);
            }, 2f);
            Ajouter("Mains seules : la main gauche s'ouvre → le joueur ne bouge pas", () => Composant<MainsJoueur>().SimulerPince(0, DevantLeJoueur(true), false), () =>
            {
                var t = Composant<TeleportationMains>();
                float ecart = Vector3.Distance(Plat(Camera.main.transform.position), joueurAvantGauche);
                precision = $"le joueur a bougé de {ecart:0.00} m, téléportations avec les mains : {t.Teleportations}";
                if ((float)EditorApplication.timeSinceStartup - debut < 0.6f) return false;
                Composant<MainsJoueur>().ArreterSimulation(0);
                return t.Teleportations == 0 && ecart < 0.05f;
            }, 2f);
            Ajouter("Mains seules : la main droite s'ouvre devant le joueur", () => Composant<MainsJoueur>().SimulerPince(1, DevantLeJoueur(), false),
                    () => !Composant<MainsJoueur>().Main(1).pince && FonduFini(), 3f);
            Ajouter("Mains seules : pincer en visant le sol devant soi → un arc bleu montre où on va", () =>
            {
                joueurAvantSaut = Plat(Camera.main.transform.position);
                Composant<MainsJoueur>().SimulerPince(1, DevantLeJoueur(), true);
            }, () =>
            {
                Composant<MainsJoueur>().SimulerPince(1, DevantLeJoueur(), true); // La main reste pincée devant le joueur
                var t = Composant<TeleportationMains>();
                if (t == null) { precision = "TeleportationMains introuvable (relance l'installateur)"; return false; }
                precision = $"vise {t.Vise}, cible valide {t.CibleValide}, point visé {t.PointVise}, à {Vector3.Distance(Plat(t.PointVise), joueurAvantSaut):0.0} m";
                return t.Vise && t.CibleValide && t.arc != null && t.arc.enabled && t.arc.positionCount > 2;
            }, 3f);
            Ajouter("Photo en jeu : l'arc de téléportation de la main (Logs/Controle/26_teleportation_main.png)", null, () =>
            {
                var t = Composant<TeleportationMains>();
                Vector3 oeil = Camera.main.transform.position;
                ControleScene.Photo("26_teleportation_main", oeil, Quaternion.LookRotation(t.PointVise - oeil));
                return true;
            });
            Ajouter("Mains seules : la main s'ouvre → le joueur se téléporte là où il visait (une seule fois dans tout le test)",
                    () => Composant<MainsJoueur>().SimulerPince(1, DevantLeJoueur(), false), () =>
            {
                var t = Composant<TeleportationMains>();
                float saut = Vector3.Distance(Plat(Camera.main.transform.position), joueurAvantSaut);
                precision = $"le joueur a bougé de {saut:0.0} m, téléportations avec les mains : {t.Teleportations}";
                return t.Teleportations == 1 && saut > 1f && FonduFini() && !t.Vise;
            }, 3f);
            Ajouter("Mode assis : le joueur s'assoit (vue 45 cm plus bas) et touche MODE ASSIS → la vue remonte à hauteur d'adulte debout", () =>
            {
                Composant<MainsJoueur>().ArreterSimulations();
                var g = Composant<KneelHeightAdjuster>();
                vueAvantAssis = g.cameraOffset.localPosition.y;
                g.cameraOffset.localPosition += Vector3.down * 0.45f; // Comme un joueur assis sur une chaise
                Appuyer("BoutonAssis");
            }, () =>
            {
                var g = Composant<KneelHeightAdjuster>();
                float yeux = Camera.main.transform.position.y - g.cameraOffset.parent.position.y;
                precision = $"yeux à {yeux:0.00} m du sol, mode assis {KneelHeightAdjuster.ModeAssis}";
                return KneelHeightAdjuster.ModeAssis && Mathf.Abs(yeux - g.hauteurYeuxDebout) < 0.05f;
            }, 2f);
            Ajouter("Mode assis : la montre affiche MODE ASSIS : OUI", null, () =>
            {
                Transform bouton = BoutonDeLaMontre("BoutonAssis");
                var etiquette = bouton != null ? bouton.GetComponentInChildren<TMP_Text>(true) : null;
                precision = etiquette != null ? etiquette.text : "bouton introuvable";
                return etiquette != null && etiquette.text == "MODE ASSIS : OUI";
            }, 2f);
            Ajouter("Mode assis : toucher encore MODE ASSIS le désactive, la vue redescend", () => Appuyer("BoutonAssis"), () =>
            {
                var g = Composant<KneelHeightAdjuster>();
                float ecart = g.cameraOffset.localPosition.y - (vueAvantAssis - 0.45f);
                precision = $"écart {ecart * 100f:0.0} cm, mode assis {KneelHeightAdjuster.ModeAssis}";
                return !KneelHeightAdjuster.ModeAssis && Mathf.Abs(ecart) < 0.01f;
            }, 2f);
            Ajouter("Mode assis : le joueur se relève (fin du test)", () =>
            {
                var g = Composant<KneelHeightAdjuster>();
                Vector3 vue = g.cameraOffset.localPosition;
                g.cameraOffset.localPosition = new Vector3(vue.x, vueAvantAssis, vue.z);
            }, null);
            return liste;
        }

        // --- Montre et vraies mains ---

        private static float tailleMin, tailleMax;
        private static float hauteurDepartObstacle, ecartMaxObstacle, poitrineMin, poitrineMax;
        private static Pose poseAvantObstacle;
        private static GameObject obstacle;
        private static Vector3 positionEcran;

        // Un petit obstacle (8 cm de haut) juste devant les pieds du joueur, qui « marche » vers lui
        private static void DebutObstacle()
        {
            var origine = Composant<Unity.XR.CoreUtils.XROrigin>();
            Transform t = origine.transform;
            poseAvantObstacle = new Pose(t.position, t.rotation);
            hauteurDepartObstacle = t.position.y;
            ecartMaxObstacle = 0f;
            Vector3 devant = Plat(origine.Camera.transform.forward).normalized;
            Vector3 pieds = new Vector3(origine.Camera.transform.position.x, t.position.y, origine.Camera.transform.position.z);
            obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obstacle.name = "ObstacleDeTest";
            obstacle.transform.position = pieds + devant * 0.35f + Vector3.up * 0.04f;
            obstacle.transform.rotation = Quaternion.LookRotation(devant);
            obstacle.transform.localScale = new Vector3(0.8f, 0.08f, 0.4f);
            Physics.SyncTransforms();
            Composant<GarderAuSol>().forcerMarche = true;
        }

        private static void FinObstacle()
        {
            if (obstacle != null) Object.Destroy(obstacle);
            obstacle = null;
            var sol = Composant<GarderAuSol>();
            if (sol != null) sol.forcerMarche = false;
            var origine = Composant<Unity.XR.CoreUtils.XROrigin>();
            origine.transform.SetPositionAndRotation(poseAvantObstacle.position, poseAvantObstacle.rotation);
            Physics.SyncTransforms();
        }

        // Le doigt droit (vraie main) devant un bouton de la montre : « devant » en mètres (négatif = derrière l'écran)
        private static void DoigtSurLaMontre(string bouton, float devant)
        {
            var m = Composant<MontreConnectee>();
            Transform b = BoutonDeLaMontre(bouton);
            if (m == null || b == null) throw new MissingReferenceException("bouton de la montre introuvable : " + bouton);
            Vector3 vers = -m.Ecran.forward; // L'avant de l'écran : vers les yeux
            Vector3 index = b.position + vers * devant;
            var poignet = new Pose(index + vers * 0.15f, Quaternion.LookRotation(-vers, Vector3.up));
            Composant<MainsJoueur>().Simuler(1, index, index + vers * 0.05f + Vector3.down * 0.04f, poignet, false);
        }

        // Le joueur lève sa main gauche devant ses yeux, le dos du poignet (la montre) tourné vers lui.
        // On simule une vraie main : dans Unity sans casque, le simulateur XR replace les manettes à chaque image
        // (une manette déplacée par le test reviendrait aussitôt à sa place). « false » : la main se baisse.
        private static void RegarderLaMontre(bool regarder, Vector3 decalage = default)
        {
            var mains = Composant<MainsJoueur>();
            Camera cam = Camera.main;
            if (mains == null || cam == null) return;
            if (!regarder)
            {
                mains.ArreterSimulation(0);
                return;
            }
            PlacerMainGauche(cam.transform.position + cam.transform.forward * 0.35f + decalage);
        }

        // La vraie main gauche simulée, la montre à l'endroit donné et tournée vers les yeux
        private static void PlacerMainGauche(Vector3 montre)
        {
            var mains = Composant<MainsJoueur>();
            Camera cam = Camera.main;
            if (mains == null || cam == null) return;
            Vector3 versYeux = (cam.transform.position - montre).normalized;
            Vector3 doigts = Vector3.ProjectOnPlane(cam.transform.right, versYeux); // Les doigts vers la droite, comme un vrai poignet levé
            if (doigts.sqrMagnitude < 1e-4f) doigts = Vector3.right;
            Quaternion rotation = Quaternion.LookRotation(doigts.normalized, versYeux); // Le dos de la main (la montre) regarde les yeux
            // La montre est à 2,2 cm au-dessus du poignet et 3,5 cm vers le coude (comme dans MontreConnectee)
            Vector3 poignet = montre - rotation * new Vector3(0f, 0.022f, -0.035f);
            Vector3 index = poignet + rotation * new Vector3(0f, 0f, 0.17f);
            Vector3 pouce = poignet + rotation * new Vector3(0f, -0.03f, 0.09f); // Pouce écarté : la main ne pince pas
            mains.Simuler(0, index, pouce, new Pose(poignet, rotation), false);
        }

        private static bool PhotoDeLaMontre(string nom)
        {
            var m = Composant<MontreConnectee>();
            Vector3 oeil = Camera.main.transform.position;
            ControleScene.Photo(nom, oeil, Quaternion.LookRotation(m.Ecran.position + Vector3.down * 0.04f - oeil));
            return true;
        }

        private static Transform BoutonDeLaMontre(string nom)
        {
            var m = Composant<MontreConnectee>();
            if (m == null || m.Ecran == null) return null;
            foreach (Transform t in m.Ecran.GetComponentsInChildren<Transform>(true))
                if (t.name == nom) return t;
            return null;
        }

        private static void Appuyer(string bouton)
        {
            Transform t = BoutonDeLaMontre(bouton);
            if (t == null) throw new MissingReferenceException("bouton de la montre introuvable : " + bouton);
            t.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        }

        // La vraie main droite montre le passant du doigt et pince
        private static void MontrerLePassant()
        {
            var designer = Composant<DesignerPassant>();
            Collider forme = designer.GetComponentInChildren<Collider>();
            Vector3 cible = forme != null ? forme.bounds.center : designer.transform.position + Vector3.up;
            Camera cam = Camera.main;
            // Bras tendu à hauteur des yeux (loin de la poche du téléphone : pincer près d'elle prendrait le téléphone)
            Vector3 depart = cam.transform.position + cam.transform.right * 0.15f + Plat(cam.transform.forward).normalized * 0.15f;
            Vector3 direction = (cible - depart).normalized;
            var poignet = new Pose(depart - direction * 0.1f, Quaternion.LookRotation(direction));
            Composant<MainsJoueur>().Simuler(1, depart + direction * 0.08f, depart + direction * 0.07f, poignet, true);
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

        // --- Le rectangle noir de la vidéo du 7 décembre (112 – 116 s) ---
        // À genoux près de la victime, à l'étape DEA, le joueur lève la tête : un rectangle noir pur, fixe dans le monde,
        // au-dessus de la rue. On liste tout ce qui se voit en hauteur depuis cet endroit (plus haut que 1,6 m, entre 1 et 30 m),
        // on signale ce qui pourrait s'afficher en noir sur le Quest (matériau presque noir, shader manquant ou non pris en charge,
        // toile à fond sombre), on décrit les polices TMP, et on prend 5 photos (4 directions et le portail, tête levée de 18°).
        private static int suspectsNoir = -1;
        private static string resumeNoir = "";

        private static int DiagnosticRectangleNoir(out string resume)
        {
            Vector3 oeil = Position("PresDeLaVictime") + Vector3.up * 0.9f;
            var suspects = new List<string>();
            var autres = new List<string>();
            foreach (Renderer rendu in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (!rendu.enabled || !rendu.gameObject.activeInHierarchy || rendu is ParticleSystemRenderer) continue;
                Bounds limites = rendu.bounds;
                Vector3 vers = limites.center - oeil;
                float distance = vers.magnitude;
                if (distance < 1f || distance > 30f || limites.max.y < 1.6f) continue;
                if (limites.size.magnitude / distance < 0.04f) continue; // Trop petit pour faire un rectangle d'environ 20°
                if (Mathf.Atan2(limites.max.y - oeil.y, Plat(vers).magnitude) * Mathf.Rad2Deg < 3f) continue; // Pas au-dessus de l'horizon
                string pourquoi = PourquoiNoir(rendu);
                string ligne = $"{CheminDiagnostic(rendu.transform)} — à {distance:0.0} m, de {limites.min.y:0.0} à {limites.max.y:0.0} m de haut, " +
                               $"taille {limites.size.x:0.00} × {limites.size.y:0.00} × {limites.size.z:0.00} m, {Materiaux(rendu)}";
                if (pourquoi != null) suspects.Add($"[SUSPECT : {pourquoi}] {ligne}");
                else autres.Add(ligne);
            }
            foreach (Canvas toile in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
            {
                if (!toile.isRootCanvas || toile.renderMode != RenderMode.WorldSpace || !toile.gameObject.activeInHierarchy) continue;
                float distance = Vector3.Distance(toile.transform.position, oeil);
                if (distance > 30f) continue;
                bool sombre = false;
                foreach (UnityEngine.UI.Graphic g in toile.GetComponentsInChildren<UnityEngine.UI.Graphic>())
                    if (g.enabled && g.color.a > 0.5f && g.color.r + g.color.g + g.color.b < 0.45f && !(g is TMP_Text)) sombre = true;
                string ligne = $"Toile {CheminDiagnostic(toile.transform)} — à {distance:0.0} m, à {toile.transform.position.y:0.0} m de haut{(sombre ? ", fond sombre" : "")}";
                if (sombre) suspects.Add("[SUSPECT : toile à fond sombre] " + ligne);
                else autres.Add(ligne);
            }

            var photos = new List<string>();
            for (int i = 0; i < 4; i++)
            {
                string nom = $"28_rectangle_noir_{i * 90:000}";
                ControleScene.Photo(nom, oeil, Quaternion.Euler(-18f, i * 90f, 0f));
                photos.Add(nom);
            }
            var accident = Object.FindAnyObjectByType<AccidentVoiture>();
            if (accident != null && accident.entreePortail != null)
            {
                Vector3 versPortail = Plat(accident.entreePortail.position - oeil);
                if (versPortail.sqrMagnitude > 0.01f)
                {
                    ControleScene.Photo("28_rectangle_noir_portail", oeil, Quaternion.LookRotation(versPortail) * Quaternion.Euler(-18f, 0f, 0f));
                    photos.Add("28_rectangle_noir_portail");
                }
            }

            var texte = new StringBuilder();
            texte.AppendLine("Diagnostic du rectangle noir (vidéo du 7 décembre, 112 – 116 s)");
            texte.AppendLine($"Étape : {(ScenarioManager.Instance != null ? ScenarioManager.Instance.CurrentStep.ToString() : "?")} — œil à {oeil} (à genoux près de la victime), tête levée.");
            texte.AppendLine($"Photos (Logs/Controle) : {string.Join(", ", photos)}");
            texte.AppendLine();
            texte.AppendLine($"SUSPECTS ({suspects.Count}) :");
            foreach (string s in suspects) texte.AppendLine("  " + s);
            texte.AppendLine();
            texte.AppendLine($"Autres objets visibles en hauteur ({autres.Count}) :");
            for (int i = 0; i < autres.Count && i < 400; i++) texte.AppendLine("  " + autres[i]);
            texte.AppendLine();
            texte.AppendLine("Polices TMP (un texte peut s'afficher en blocs noirs si son matériau ne marche pas sur le Quest) :");
            var polices = new List<TMP_FontAsset>();
            if (TMP_Settings.defaultFontAsset != null)
            {
                polices.Add(TMP_Settings.defaultFontAsset);
                if (TMP_Settings.defaultFontAsset.fallbackFontAssetTable != null) polices.AddRange(TMP_Settings.defaultFontAsset.fallbackFontAssetTable);
            }
            if (TMP_Settings.fallbackFontAssets != null) polices.AddRange(TMP_Settings.fallbackFontAssets);
            foreach (TMP_FontAsset police in polices)
            {
                if (police == null) continue;
                Material m = police.material;
                texte.AppendLine($"  {police.name} : {police.atlasPopulationMode}, fichier de police {(police.sourceFontFile != null ? "présent" : "absent")}, " +
                                 $"atlas {(police.atlasTexture != null ? police.atlasTexture.width + " × " + police.atlasTexture.height : "absent")}, " +
                                 $"shader {(m != null && m.shader != null ? m.shader.name + (m.shader.isSupported ? "" : " (NON pris en charge)") : "aucun")}");
            }
            string dossier = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Controle"));
            Directory.CreateDirectory(dossier);
            File.WriteAllText(Path.Combine(dossier, "rectangle_noir.txt"), texte.ToString(), Encoding.UTF8);

            resume = $"{suspects.Count} suspect(s), {autres.Count} autre(s) objet(s) en hauteur — détail dans Logs/Controle/rectangle_noir.txt";
            if (suspects.Count > 0) resume += " ; 1er : " + (suspects[0].Length > 220 ? suspects[0].Substring(0, 220) + "…" : suspects[0]);
            return suspects.Count;
        }

        // Pourquoi ce rendu pourrait s'afficher en noir pur sur le Quest (null = rien de suspect)
        private static string PourquoiNoir(Renderer rendu)
        {
            Material[] materiaux = rendu.sharedMaterials;
            if (materiaux == null || materiaux.Length == 0) return "aucun matériau";
            foreach (Material m in materiaux)
            {
                if (m == null) return "matériau manquant";
                if (m.shader == null || !m.shader.isSupported) return $"shader non pris en charge ({(m.shader != null ? m.shader.name : "aucun")})";
                string shader = m.shader.name;
                if (shader.Contains("InternalError") || shader.StartsWith("Hidden/")) return $"shader d'erreur ({shader})";
                if (shader.Contains("TextMeshPro") || shader.Contains("TMP")) continue; // Les textes sont décrits dans la liste
                Color couleur = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                Texture image = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                float luminance = 0.2126f * couleur.r + 0.7152f * couleur.g + 0.0722f * couleur.b;
                if (luminance < 0.06f && couleur.a > 0.5f && image == null) return $"matériau presque noir ({m.name}, {shader})";
            }
            return null;
        }

        private static string Materiaux(Renderer rendu)
        {
            var noms = new List<string>();
            foreach (Material m in rendu.sharedMaterials)
                noms.Add(m != null ? $"{m.name} ({(m.shader != null ? m.shader.name : "sans shader")})" : "matériau manquant");
            TMP_Text texte = rendu.GetComponent<TMP_Text>();
            string ecrit = texte != null ? $", texte « {(texte.text.Length > 60 ? texte.text.Substring(0, 60) + "…" : texte.text)} »" : "";
            return "matériaux : " + string.Join(", ", noms) + ecrit;
        }

        private static string CheminDiagnostic(Transform t)
        {
            string chemin = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) chemin = p.name + "/" + chemin;
            return chemin;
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

        // À mi-chemin entre la borne du DEA et la victime, au sol (là où on lâche le DEA trop tôt)
        private static Vector3 MiCheminDEA()
        {
            var p = Composant<PorterDEA>();
            Vector3 borne = departDEA, victime = p != null && p.dea != null && p.dea.positionCible != null ? p.dea.positionCible.position : departDEA;
            Vector3 milieu = Vector3.Lerp(borne, victime, 0.3f); // Plus près de la borne : bien dans le parc, loin du mur
            milieu.y = victime.y;
            return milieu;
        }

        private static bool DEAProcheDeSaPlace()
        {
            var apporter = Composant<ApporterDEA>();
            if (apporter == null || apporter.modeleDEA == null || apporter.positionCible == null) return false;
            Renderer[] rendus = apporter.modeleDEA.GetComponentsInChildren<Renderer>();
            Vector3 centre = rendus.Length > 0 ? rendus[0].bounds.center : apporter.modeleDEA.position;
            return Vector3.Distance(Plat(centre), Plat(apporter.positionCible.position)) < 0.6f;
        }

        // La main droite pince au point donné. Si rien n'est attrapé, elle se rouvre puis repince (une image ouverte,
        // une image fermée) : un pincement n'est compté que si le jeu a vu la main ouverte juste avant
        private static bool Pincer(Vector3 point, Func<bool> attrape)
        {
            var mains = Composant<MainsJoueur>();
            bool tenu = attrape();
            mains.SimulerPince(1, point, tenu || !mains.Main(1).pince);
            return tenu;
        }

        // La main droite (ou gauche) tendue devant le joueur, un peu plus bas que les yeux : visée vers le sol, à 2 m environ
        private static Vector3 DevantLeJoueur(bool gauche = false)
        {
            Transform cam = Camera.main.transform;
            Vector3 devant = Plat(cam.forward).normalized, droite = Plat(cam.right).normalized;
            return cam.position + devant * 0.35f + Vector3.down * 0.35f + droite * (gauche ? -0.12f : 0.12f);
        }

        // Photo de la civière et de la victime, un peu en hauteur, du côté du joueur
        private static void PhotoCiviere(string nom)
        {
            var e = Composant<Evacuation>();
            Vector3 cible = e.civiere.position + Vector3.up * 0.6f;
            Vector3 recul = Plat(Camera.main.transform.position - cible);
            if (recul.sqrMagnitude < 0.01f) recul = -e.civiere.right;
            Vector3 oeil = cible + recul.normalized * 2.4f + Vector3.up * 1.3f;
            ControleScene.Photo(nom, oeil, Quaternion.LookRotation(cible - oeil));
        }

        private static Vector3 Plat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // Un point à 24 cm du rond de l'aisselle, du côté du joueur : là où une main qui vise mal le lâche
        private static Vector3 PresDuRondDeLAisselle()
        {
            Vector3 rond = Composant<DeaController>().emplacements[1].transform.position;
            Transform pres = Chercher("PresDeLaVictime");
            Vector3 joueur = pres != null ? pres.position : Camera.main.transform.position;
            Vector3 versJoueur = Plat(joueur - rond);
            if (versJoueur.sqrMagnitude < 1e-4f) versJoueur = Vector3.right;
            return rond + versJoueur.normalized * 0.24f;
        }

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
            foreach (Renderer r in Object.FindObjectsByType<Renderer>())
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
            foreach (Canvas c in Object.FindObjectsByType<Canvas>())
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
