using System.Collections.Generic;
using PremiersGestes.Characters;
using PremiersGestes.Interactions;
using PremiersGestes.Scenario;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace PremiersGestes.Interface
{
    /// <summary>
    /// Montre connectée au poignet gauche, avec les manettes comme avec les vraies mains.
    /// - Toujours visible : un petit cadran (étape en cours et chance de survie).
    /// - Quand on regarde sa montre (poignet tourné vers le visage), un grand écran s'ouvre juste au-dessus,
    ///   avec 3 pages qu'on fait défiler :
    ///   À FAIRE (la liste de ce qu'il reste à faire dans l'étape, cochée au fur et à mesure, et comment le faire),
    ///   ÉTAPES (la barre de progression des 5 étapes), MENU (Commencer, Mode Examen, Répéter, Recommencer,
    ///   Près de la victime, Gifles, Accueil).
    /// - Défiler : glisser le doigt (ou la manette droite) sur l'écran, toucher les flèches ◄ ► (doigt, bout de la manette,
    ///   ou rayon + gâchette), ou pousser le joystick droit à gauche / à droite (la rotation est coupée pendant ce temps).
    /// - Bouton Menu de la manette gauche : épingle l'écran devant soi (ou le décroche).
    /// Tout est construit par le code au lancement : rien à régler dans l'Inspector, sauf les références.
    /// </summary>
    public class MontreConnectee : MonoBehaviour
    {
        public static readonly string[] NomsPages = { "À FAIRE", "ÉTAPES", "MENU" };
        public const int PageAFaire = 0, PageEtapes = 1, PageMenu = 2;

        [Header("Poignet gauche")]
        [Tooltip("XR Origin > Camera Offset > Left Controller")]
        public Transform manetteGauche;
        [Tooltip("Les vraies mains (MainsJoueur).")]
        public MainsJoueur mains;
        [Tooltip("La caméra du joueur.")]
        public Transform tete;

        [Header("Ce qui touche l'écran")]
        [Tooltip("XR Origin > Camera Offset > Right Controller")]
        public Transform manetteDroite;

        [Header("Liens")]
        [Tooltip("L'ancien menu au poignet : il est caché, ses actions servent encore (Gifles, bouton Menu).")]
        public WristMenuController ancienMenu;
        public PanneauConsignesController consignes;
        public PlacerJoueur placer;

        [Header("Apparence")]
        public Material materiauBoitier;
        public Material materiauBracelet;

        [Header("Réglages")]
        [Tooltip("Angle maximum entre le regard et la montre pour ouvrir l'écran (en degrés).")]
        [Range(10f, 60f)]
        public float angleRegard = 30f;
        [Tooltip("Temps à regarder la montre avant que l'écran s'ouvre (en secondes).")]
        public float delaiOuverture = 0.2f;
        [Tooltip("Temps sans regarder avant que l'écran se ferme (en secondes).")]
        public float delaiFermeture = 0.8f;
        [Tooltip("Pour le test automatique : écran ouvert même sans regarder la montre.")]
        public bool forcerOuverture;
        [Tooltip("Le casque perd souvent la main gauche quand la main droite passe devant (pour toucher l'écran) : " +
                 "la montre garde sa place pendant ce temps (en secondes), au lieu de disparaître et de déplacer l'écran.")]
        public float graceSuiviMain = 0.7f;
        [Tooltip("Stabilité de la montre quand le bras ne bouge pas (en Hz) : plus c'est bas, plus elle est stable " +
                 "(le suivi des mains tremble un peu). Quand le bras bouge, la montre suit sans traîner.")]
        [Range(0.3f, 5f)]
        public float stabiliteRepos = 0.8f;
        [Tooltip("Quand le bras bouge vite, la montre suit plus vite : plus c'est haut, moins elle traîne.")]
        [Range(0f, 30f)]
        public float reactivite = 10f;
        [Tooltip("Les tout petits tremblements sont ignorés : la montre ne bouge pas pour moins que ça (en mètres).")]
        [Range(0f, 0.01f)]
        public float zoneMorte = 0.003f;
        [Tooltip("Pareil pour la rotation (en degrés).")]
        [Range(0f, 5f)]
        public float zoneMorteAngle = 1.5f;

        /// <summary>Page affichée : 0 = À FAIRE, 1 = ÉTAPES, 2 = MENU.</summary>
        public int Page { get; private set; }
        /// <summary>Le grand écran est ouvert.</summary>
        public bool Ouverte { get; private set; }
        /// <summary>L'écran est épinglé devant les yeux (bouton Menu de la manette gauche).</summary>
        public bool Epinglee { get; private set; }
        /// <summary>La montre est portée par la vraie main gauche (sinon par la manette gauche).</summary>
        public bool SurLaVraieMain { get; private set; }
        /// <summary>La montre est visible (une main ou une manette gauche est suivie).</summary>
        public bool Portee { get; private set; }
        /// <summary>La main gauche est perdue un instant : la montre garde sa place mais son boîtier est caché.</summary>
        public bool BoitierCache { get; private set; }

        public string TexteCadran => cadran != null && cadran.text != null ? cadran.text : "";
        public string TexteContenu => contenu != null && contenu.text != null ? contenu.text : "";
        public string TitrePage => titre != null && titre.text != null ? titre.text : "";
        public Transform Visuel => visuel;
        public Transform Ecran => ecran;

        // Construction
        private Transform visuel, ecran;
        private RectTransform face;
        private TMP_Text cadran, titre, contenu, points;
        private RectTransform zoneMenu;
        private readonly List<Button> boutonsMenu = new List<Button>();
        private Button boutonCommencer, boutonExamen, boutonRepeter, boutonRecommencer, boutonVictime, boutonGifles, boutonAssis, boutonAccueil;
        private Button flecheGauche, flecheDroite;
        private Button boutonAppel; // « APPELER LE 911 » : le téléphone est dans la montre
        private AudioSource son;
        private HapticImpulsePlayer vibreur;

        // État
        private float tempsCondition;
        private float prochainTexte;
        private float confirmationAccueil = -10f;
        private ScenarioStepId? etapeVue;
        private bool appelVu;
        private bool premierePlace = true;
        private readonly List<Behaviour> rotations = new List<Behaviour>();
        private readonly List<bool> rotationsAvant = new List<bool>();
        private bool rotationCoupee;
        private float stickAvant;

        // Doigts qui touchent l'écran : bout de l'index droit (0), bout de la manette droite (1)
        private readonly Vector3[] positionAvant = new Vector3[2];
        private readonly bool[] profondeurConnue = new bool[2];
        private readonly Button[] survole = new Button[2];
        private readonly bool[] glisse = new bool[2];
        private readonly float[] departGlisse = new float[2];
        private float prochainToucher;
        private Button enfonce;
        private float finEnfonce;
        private Transform boutManette;
        private float bloqueJusqua;          // Après Commencer, Près de la victime… l'écran ne se rouvre pas tout de suite
        // Le grand écran est rangé dans le repère du joueur : il le suit quand il marche au joystick ou se téléporte,
        // mais reste immobile quand le poignet ou la tête bougent un peu
        private Vector3 montreALOuverture;   // Place de la montre (ou de la tête) quand l'écran s'est placé
        private Vector3 teteALOuverture;
        private Pose ecranLocal, ecranVise;  // Où est l'écran, et où il glisse
        private bool ecranConnu;
        private float fermeA = -10f;
        // Filtre de la montre (repère du joueur) : très lisse au repos, sans retard quand le bras bouge
        private Pose poseFiltree, afficheeLocale;
        private Vector3 vitesseFiltree, rotationFiltree;
        private float sautDepuis = -1f;
        // Dernière place du poignet gauche vu par le casque (dans le repère du joueur) et quand
        private Pose dernierPoignet;
        private float poignetVuA = -10f;
        private bool poseConnue, etaitSurLaMain;

        /// <summary>Le nom du dernier bouton pressé avec le doigt (pour le test automatique).</summary>
        public string DernierBoutonTouche { get; private set; } = "";

        // Ce qu'on suit pour cocher les tâches
        private VerifierZone zone;
        private ValiderEtapeInteraction epaule;
        private TelephonePoche telephone;
        private TelephoneAppel appel;
        private PassantDEA passant;
        private PorterDEA porteur;
        private CompteurCompressions compteur;
        private DeaController dea;

        private const float Echelle = 0.001f; // 1 unité de l'écran = 1 mm
        private static readonly Vector2 TailleEcran = new Vector2(260f, 175f);

        private void Awake()
        {
            if (tete == null && Camera.main != null) tete = Camera.main.transform;
            if (mains == null) mains = FindAnyObjectByType<MainsJoueur>();
            Construire();
        }

        private void Start()
        {
            if (ancienMenu == null) ancienMenu = FindAnyObjectByType<WristMenuController>();
            if (ancienMenu != null) ancienMenu.RemplacerParLaMontre();
            if (consignes == null) consignes = FindAnyObjectByType<PanneauConsignesController>();
            if (placer == null) placer = FindAnyObjectByType<PlacerJoueur>();

            zone = FindAnyObjectByType<VerifierZone>();
            epaule = FindAnyObjectByType<ValiderEtapeInteraction>();
            telephone = FindAnyObjectByType<TelephonePoche>();
            if (telephone != null) telephone.RemplacerParLaMontre(); // On appelle le 911 depuis la montre : plus de téléphone dans la poche
            appel = FindAnyObjectByType<TelephoneAppel>();
            passant = FindAnyObjectByType<PassantDEA>();
            porteur = FindAnyObjectByType<PorterDEA>();
            compteur = FindAnyObjectByType<CompteurCompressions>();
            dea = FindAnyObjectByType<DeaController>();

            if (manetteGauche != null) vibreur = manetteGauche.GetComponentInChildren<HapticImpulsePlayer>(true);
            if (vibreur == null && manetteGauche != null) vibreur = manetteGauche.GetComponentInParent<HapticImpulsePlayer>(true);
            boutManette = BoutDeLaManette();

            foreach (Behaviour b in FindObjectsByType<Behaviour>(FindObjectsInactive.Include))
            {
                string nom = b.GetType().Name;
                if (nom == "SnapTurnProvider" || nom == "ContinuousTurnProvider") rotations.Add(b);
            }

            Ouvrir(false);
            MettreAJourTextes();
        }

        private void OnEnable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged += OnStepChanged;
            InputAction bouton = BoutonMenu();
            if (bouton != null) bouton.performed += OnBoutonMenu;
        }

        private void OnDisable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
            InputAction bouton = BoutonMenu();
            if (bouton != null) bouton.performed -= OnBoutonMenu;
            CouperRotation(false);
        }

        private InputAction BoutonMenu()
        {
            if (ancienMenu == null) ancienMenu = FindAnyObjectByType<WristMenuController>();
            return ancienMenu != null && ancienMenu.toggleAction != null ? ancienMenu.toggleAction.action : null;
        }

        private void OnBoutonMenu(InputAction.CallbackContext contexte) => Epingler(!Epinglee);

        /// <summary>Épingle l'écran devant les yeux (ou le décroche) : utile si on n'arrive pas à regarder sa montre.</summary>
        public void Epingler(bool epingle)
        {
            Epinglee = epingle;
            premierePlace = true;
            if (epingle) Ouvrir(true);
        }

        // Nouvelle étape : la page À FAIRE revient devant, la montre vibre
        private void OnStepChanged(ScenarioStepId step)
        {
            appelVu = false;
            confirmationAccueil = -10f;
            AllerALaPage(PageAFaire, false);
            Vibrer(0.4f, 0.12f);
            MettreAJourTextes();
        }

        private void LateUpdate()
        {
            Placer();
            MettreAJourOuverture();
            if (Ouverte)
            {
                PlacerEcran();
                LireJoystick();
                LireDoigts();
            }
            if (Time.time >= prochainTexte)
            {
                prochainTexte = Time.time + 0.25f;
                MettreAJourTextes();
            }
        }

        // --- Où est la montre : sur la vraie main gauche, sinon sur la manette gauche ---

        private void Placer()
        {
            Pose? pose = null;
            SurLaVraieMain = false;
            Transform joueur = tete != null ? tete.parent : null; // Camera Offset : la montre est lissée dans le repère du joueur
            if (mains != null && mains.Main(0).suivie)
            {
                Pose poignet = mains.Main(0).poignet;
                // Sur le dos du poignet, un peu avant l'articulation (côté avant-bras)
                Vector3 position = poignet.position + poignet.up * 0.022f - poignet.forward * 0.035f;
                pose = new Pose(position, poignet.rotation);
                SurLaVraieMain = true;
                dernierPoignet = VersJoueur(joueur, pose.Value);
                poignetVuA = Time.time;
            }
            else if (Time.time - poignetVuA < graceSuiviMain)
            {
                // Main gauche perdue un instant (souvent cachée par la main droite) : la montre reste où elle était
                pose = DuJoueur(joueur, dernierPoignet);
                SurLaVraieMain = true;
            }
            else if (manetteGauche != null && manetteGauche.gameObject.activeInHierarchy)
            {
                // Derrière la manette, sur le dessus du poignet, un peu tournée vers l'extérieur
                Vector3 position = manetteGauche.TransformPoint(new Vector3(-0.012f, 0.018f, -0.11f));
                pose = new Pose(position, manetteGauche.rotation * Quaternion.Euler(0f, 0f, 30f));
            }

            Portee = pose.HasValue;
            if (visuel.gameObject.activeSelf != Portee) visuel.gameObject.SetActive(Portee);
            // Main perdue un instant : la montre garde sa place (elle reste « portée », pas de saut quand la main revient),
            // mais le boîtier est caché : on ne voit plus une montre qui flotte toute seule (vidéo du 7 décembre)
            bool cacher = SurLaVraieMain && (mains == null || !mains.Main(0).suivie);
            if (cacher != BoitierCache)
            {
                BoitierCache = cacher;
                foreach (Transform piece in visuel) piece.gameObject.SetActive(!cacher);
            }
            // Sens du texte du cadran, comme une vraie montre : sur la main, le « 12 » est à l'opposé du pouce
            // (poignet levé devant les yeux, doigts vers la droite : le texte est droit) ;
            // sur la manette (on baisse les yeux vers le dessus du poignet), le haut du texte va vers l'avant.
            Quaternion sens = SurLaVraieMain ? Quaternion.LookRotation(Vector3.down, Vector3.left) : Quaternion.Euler(90f, 0f, 0f);
            if (face != null && face.localRotation != sens) face.localRotation = sens;
            if (!pose.HasValue)
            {
                poseConnue = false;
                return;
            }

            // Lissage dans le repère du joueur (pas de retard quand il marche ou tourne) ; un grand saut est suivi tout de suite
            Pose cible = VersJoueur(joueur, pose.Value);
            bool loin = Vector3.Distance(poseFiltree.position, cible.position) > 0.25f || Quaternion.Angle(poseFiltree.rotation, cible.rotation) > 100f;
            // Le casque se trompe parfois sur la main pendant une image ou deux (le poignet saute ou se retourne) :
            // la montre attend que ça dure avant de suivre, au lieu de clignoter d'un endroit à l'autre
            if (loin && poseConnue && etaitSurLaMain == SurLaVraieMain)
            {
                if (sautDepuis < 0f) sautDepuis = Time.time;
                if (Time.time - sautDepuis < 0.12f)
                {
                    Pose gardee = DuJoueur(joueur, afficheeLocale); // La montre reste où elle était (et suit le joueur s'il avance)
                    visuel.SetPositionAndRotation(gardee.position, gardee.rotation);
                    return;
                }
            }
            else sautDepuis = -1f;
            bool saut = !poseConnue || etaitSurLaMain != SurLaVraieMain || loin;
            if (saut)
            {
                poseFiltree = cible;
                vitesseFiltree = rotationFiltree = Vector3.zero;
                afficheeLocale = cible;
            }
            else
            {
                Filtrer(cible);
                // Les tout petits tremblements qui restent ne font pas bouger la montre
                Vector3 ecart = poseFiltree.position - afficheeLocale.position;
                float distance = ecart.magnitude;
                if (distance > zoneMorte) afficheeLocale.position += ecart * ((distance - zoneMorte) / distance);
                float angle = Quaternion.Angle(afficheeLocale.rotation, poseFiltree.rotation);
                if (angle > zoneMorteAngle) afficheeLocale.rotation = Quaternion.Slerp(afficheeLocale.rotation, poseFiltree.rotation, (angle - zoneMorteAngle) / angle);
            }
            Pose affichee = DuJoueur(joueur, afficheeLocale);
            visuel.SetPositionAndRotation(affichee.position, affichee.rotation);
            poseConnue = true;
            etaitSurLaMain = SurLaVraieMain;
        }

        // Filtre « One Euro » : quand la main est presque immobile, on lisse beaucoup (le tremblement disparaît) ;
        // quand elle bouge vite, on lisse peu (la montre ne traîne pas derrière le poignet).
        private void Filtrer(Pose cible)
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            float aVitesse = Alpha(dt, 1f); // La vitesse elle-même est lissée (sinon le tremblement passe pour du mouvement)

            vitesseFiltree = Vector3.Lerp(vitesseFiltree, (cible.position - poseFiltree.position) / dt, aVitesse);
            poseFiltree.position = Vector3.Lerp(poseFiltree.position, cible.position, Alpha(dt, stabiliteRepos + reactivite * vitesseFiltree.magnitude));

            Quaternion delta = cible.rotation * Quaternion.Inverse(poseFiltree.rotation);
            delta.ToAngleAxis(out float angle, out Vector3 axe);
            if (angle > 180f) angle -= 360f;
            Vector3 rotation = Mathf.Abs(angle) > 0.01f && !float.IsNaN(axe.x) && !float.IsInfinity(axe.x) ? axe * (angle * Mathf.Deg2Rad / dt) : Vector3.zero;
            rotationFiltree = Vector3.Lerp(rotationFiltree, rotation, aVitesse);
            // 1 rad/s ≈ 0,1 m/s au bout du cadran pour un bras qui tourne : même réglage que la position, à l'échelle
            poseFiltree.rotation = Quaternion.Slerp(poseFiltree.rotation, cible.rotation, Alpha(dt, stabiliteRepos + reactivite * 0.4f * rotationFiltree.magnitude));
        }

        // Part du chemin à faire en un pas de temps pour une fréquence de coupure donnée (en Hz)
        private static float Alpha(float dt, float frequence)
        {
            float tau = 1f / (2f * Mathf.PI * Mathf.Max(frequence, 0.01f));
            return 1f / (1f + tau / dt);
        }

        private static Pose VersJoueur(Transform joueur, Pose monde)
        {
            if (joueur == null) return monde;
            return new Pose(joueur.InverseTransformPoint(monde.position), Quaternion.Inverse(joueur.rotation) * monde.rotation);
        }

        private static Pose DuJoueur(Transform joueur, Pose locale)
        {
            if (joueur == null) return locale;
            return new Pose(joueur.TransformPoint(locale.position), joueur.rotation * locale.rotation);
        }

        // --- Ouvrir l'écran quand on regarde sa montre ---

        private void MettreAJourOuverture()
        {
            bool doitEtreOuverte = forcerOuverture || Epinglee
                                   || (Ouverte && DoigtPres())   // On ne ferme pas l'écran pendant qu'on le touche
                                   || (Portee && Time.time >= bloqueJusqua && !Gene() && RegardeLaMontre());
            if (doitEtreOuverte == Ouverte)
            {
                tempsCondition = 0f;
                return;
            }
            tempsCondition += Time.deltaTime;
            if (forcerOuverture || Epinglee || tempsCondition >= (doitEtreOuverte ? Mathf.Max(delaiOuverture, 0.3f) : delaiFermeture))
            {
                tempsCondition = 0f;
                Ouvrir(doitEtreOuverte);
            }
        }

        // Le poignet est tourné vers les yeux sans qu'on veuille lire sa montre : bras baissé,
        // ou mains sur la poitrine de la victime pendant le massage (l'écran cachait la victime)
        private bool Gene()
        {
            if (tete != null && visuel.position.y < tete.position.y - 0.55f) return true;
            ScenarioManager scenario = ScenarioManager.Instance;
            if (scenario == null || scenario.CurrentStep != ScenarioStepId.Cpr || compteur == null) return false;
            if (compteur.MainsPosees) return true;
            // Pendant le massage, même avec une seule main suivie (vidéo du 7 décembre, à 87 s) : la montre ou une main
            // près de la poitrine, c'est qu'on masse ; l'écran ne s'ouvre pas
            if (compteur.pointCompression != null)
            {
                Vector3 poitrine = compteur.pointCompression.position;
                if (Vector3.Distance(visuel.position, poitrine) < 0.5f) return true;
                for (int i = 0; mains != null && i < 2; i++)
                    if (mains.Main(i).suivie && Vector3.Distance(mains.Main(i).poignet.position, poitrine) < 0.5f) return true;
            }
            // Les vraies mains massent mais la gauche n'est pas vue : la montre serait sur la manette posée ; elle ne s'ouvre pas
            return !SurLaVraieMain && mains != null && mains.Main(1).suivie;
        }

        /// <summary>Le joueur lit-il sa montre en ce moment ? (Faux pendant le massage, mains sur la poitrine.)</summary>
        public bool PeutSOuvrir => Portee && !Gene();

        private bool RegardeLaMontre()
        {
            if (tete == null) return false;
            Vector3 versYeux = tete.position - visuel.position;
            float distance = versYeux.magnitude;
            if (distance > 0.8f || distance < 0.05f) return false;
            float face = Vector3.Dot(visuel.up, versYeux / distance);   // Le cadran est tourné vers le visage
            float angle = Vector3.Angle(tete.forward, -versYeux);       // Le joueur regarde la montre
            if (!Ouverte) return face > 0.3f && angle < angleRegard;
            // Ouverte : on peut lire l'écran au-dessus de la montre sans qu'il se ferme
            float angleEcran = Vector3.Angle(tete.forward, ecran.position - tete.position);
            return face > -0.1f && (angle < angleRegard + 15f || angleEcran < 35f);
        }

        /// <summary>Ouvre ou ferme le grand écran (le test automatique l'ouvre aussi avec « forcerOuverture »).</summary>
        public void Ouvrir(bool ouverte)
        {
            if (!ouverte) Epinglee = false;
            bool change = Ouverte != ouverte;
            Ouverte = ouverte;
            if (ecran.gameObject.activeSelf != ouverte) ecran.gameObject.SetActive(ouverte);
            CouperRotation(ouverte);
            if (ouverte && change)
            {
                premierePlace = true;
                PlacerEcran();
                MettreAJourTextes();
                Vibrer(0.25f, 0.06f);
            }
            if (!ouverte)
            {
                if (change) fermeA = Time.time;
                confirmationAccueil = -10f;
                for (int i = 0; i < 2; i++) Oublier(i);
            }
        }

        // Après une action qui change de place ou d'étape : l'écran se ferme et ne se rouvre pas aussitôt
        private void Fermer()
        {
            Ouvrir(false);
            bloqueJusqua = Time.time + 1.5f;
        }

        // Le grand écran flotte juste au-dessus de la montre, tourné vers les yeux (ou devant soi s'il est épinglé)
        private void PlacerEcran()
        {
            if (tete == null) return;
            Transform joueur = tete.parent;
            Vector3 cible;
            if (Epinglee || !Portee)
            {
                Vector3 devant = Vector3.ProjectOnPlane(tete.forward, Vector3.up);
                if (devant.sqrMagnitude < 0.001f) devant = Vector3.forward;
                cible = tete.position + devant.normalized * 0.5f + Vector3.down * 0.15f;
            }
            else
            {
                Vector3 versYeux = (tete.position - visuel.position).normalized;
                cible = visuel.position + Vector3.up * 0.1f + versYeux * 0.04f;
            }
            Pose cibleLocale = VersJoueur(joueur, new Pose(cible, Quaternion.LookRotation(cible - tete.position, Vector3.up)));
            Vector3 repere = VersJoueur(joueur, new Pose(Epinglee || !Portee ? tete.position : visuel.position, Quaternion.identity)).position;
            Vector3 teteLocale = VersJoueur(joueur, new Pose(tete.position, Quaternion.identity)).position;

            if (premierePlace)
            {
                premierePlace = false;
                // Rouvert juste après (on a baissé le poignet une seconde) presque au même endroit :
                // l'écran reprend sa place au lieu de sauter de quelques centimètres à chaque fois
                bool reprendre = ecranConnu && !Epinglee && Portee && Time.time - fermeA < 4f
                                 && Vector3.Distance(cibleLocale.position, ecranVise.position) < 0.15f;
                ecranVise = reprendre ? ecranVise : cibleLocale;
                ecranLocal = ecranVise;
                montreALOuverture = repere;
                teteALOuverture = teteLocale;
                ecranConnu = true;
            }
            else if (Epinglee || Portee)
            {
                // Une fois ouvert, l'écran reste immobile : on peut viser ses boutons même si le poignet ou la tête bougent un peu.
                // Il ne se replace (en glissant) que si la montre est partie loin ou si le joueur s'est déplacé dans la pièce.
                // Montre plus vue du tout : l'écran ne bouge pas (avant, il sautait devant les yeux puis revenait).
                if (Vector3.Distance(repere, montreALOuverture) > 0.35f || Plat(teteLocale - teteALOuverture).magnitude > 0.6f)
                {
                    ecranVise = cibleLocale;
                    montreALOuverture = repere;
                    teteALOuverture = teteLocale;
                }
            }
            // Vers sa nouvelle place, l'écran glisse au lieu de sauter
            if (ecranLocal.position != ecranVise.position || ecranLocal.rotation != ecranVise.rotation)
            {
                float k = 1f - Mathf.Exp(-Time.deltaTime / 0.08f);
                ecranLocal = new Pose(Vector3.Lerp(ecranLocal.position, ecranVise.position, k), Quaternion.Slerp(ecranLocal.rotation, ecranVise.rotation, k));
                if (Vector3.Distance(ecranLocal.position, ecranVise.position) < 0.001f) ecranLocal = ecranVise;
            }
            Pose monde = DuJoueur(joueur, ecranLocal);
            ecran.SetPositionAndRotation(monde.position, monde.rotation);
        }

        // Pendant qu'on lit sa montre, le joystick droit fait défiler les pages au lieu de tourner
        private void CouperRotation(bool couper)
        {
            if (couper == rotationCoupee) return;
            rotationCoupee = couper;
            if (couper)
            {
                rotationsAvant.Clear();
                foreach (Behaviour b in rotations)
                {
                    rotationsAvant.Add(b != null && b.enabled);
                    if (b != null) b.enabled = false;
                }
            }
            else
            {
                for (int i = 0; i < rotations.Count; i++)
                    if (rotations[i] != null && i < rotationsAvant.Count) rotations[i].enabled = rotationsAvant[i];
            }
        }

        // --- Défiler ---

        private void LireJoystick()
        {
            var manette = UnityEngine.InputSystem.XR.XRController.rightHand;
            if (manette == null) return;
            var stick = manette.TryGetChildControl<Vector2Control>("thumbstick") ?? manette.TryGetChildControl<Vector2Control>("primary2DAxis");
            if (stick == null) return;
            float x = stick.ReadValue().x;
            if (x > 0.7f && stickAvant <= 0.7f) PageSuivante();
            if (x < -0.7f && stickAvant >= -0.7f) PagePrecedente();
            stickAvant = x;
        }

        // Appuyer avec le bout de l'index droit, comme sur un vrai écran tactile : le doigt arrive par devant et
        // traverse la surface ; le bouton sous le point de contact est pressé, une seule fois. Un doigt qui passe
        // derrière l'écran, ou qui glisse dessus, n'appuie sur rien. Le bouton sous le doigt grossit un peu avant l'appui.
        // Glisser le doigt contre l'écran (5,5 cm vers la gauche ou la droite) change de page.
        // La manette droite appuie déjà toute seule (rayon + gâchette, ou son bout) : ici, elle ne fait que glisser.
        private void LireDoigts()
        {
            for (int d = 0; d < 2; d++)
            {
                Vector3? doigt = Doigt(d);
                if (!doigt.HasValue)
                {
                    Oublier(d);
                    continue;
                }
                Vector3 local = ecran.InverseTransformPoint(doigt.Value); // En mm ; z < 0 : devant l'écran (côté yeux)
                bool dansLeCadre = Mathf.Abs(local.x) < TailleEcran.x * 0.5f + 20f && Mathf.Abs(local.y) < TailleEcran.y * 0.5f + 20f;
                survole[d] = dansLeCadre && local.z > -45f && local.z < 15f ? BoutonA(local) : null;

                // Appui : le doigt passe de devant l'écran (à plus de 6 mm) à sa surface (ou derrière)
                if (d == 0 && profondeurConnue[d] && positionAvant[d].z < -6f && local.z >= -2f && dansLeCadre && Time.time >= prochainToucher)
                {
                    Vector3 avant = positionAvant[d];
                    float t = Mathf.Clamp01((-2f - avant.z) / Mathf.Max(local.z - avant.z, 0.001f));
                    Button appuye = BoutonA(Vector3.Lerp(avant, local, t)); // Là où le doigt a touché l'écran
                    if (appuye != null)
                    {
                        Appuyer(appuye);
                        glisse[d] = false;
                    }
                }

                // Glisser contre l'écran
                bool contre = dansLeCadre && local.z > -20f && local.z < 25f;
                if (!contre || (survole[d] != null && !glisse[d]))
                {
                    glisse[d] = false;
                }
                else if (!glisse[d])
                {
                    glisse[d] = true;
                    departGlisse[d] = local.x;
                }
                else if (Mathf.Abs(local.x - departGlisse[d]) > 55f)
                {
                    if (local.x < departGlisse[d]) PageSuivante();
                    else PagePrecedente();
                    departGlisse[d] = local.x;
                    prochainToucher = Time.time + 0.3f; // Pas d'appui par erreur juste après un glissement
                }

                positionAvant[d] = local;
                profondeurConnue[d] = true;
            }
            MettreAJourSurvol();
        }

        private void Oublier(int d)
        {
            profondeurConnue[d] = false;
            survole[d] = null;
            glisse[d] = false;
        }

        // Le bouton visible sous un point de l'écran (en mm, repère de l'écran), avec 5 mm de marge autour
        private Button BoutonA(Vector3 localEcran)
        {
            Vector3 monde = ecran.TransformPoint(localEcran);
            Button meilleur = null;
            float plusPres = float.MaxValue;
            foreach (Button bouton in ecran.GetComponentsInChildren<Button>(false))
            {
                var rect = (RectTransform)bouton.transform;
                Vector3 p = rect.InverseTransformPoint(monde);
                Rect zone = rect.rect;
                if (p.x < zone.xMin - 5f || p.x > zone.xMax + 5f || p.y < zone.yMin - 5f || p.y > zone.yMax + 5f) continue;
                float distance = ((Vector2)p - zone.center).sqrMagnitude;
                if (distance >= plusPres) continue;
                plusPres = distance;
                meilleur = bouton;
            }
            return meilleur;
        }

        private void Appuyer(Button bouton)
        {
            prochainToucher = Time.time + 0.35f;
            DernierBoutonTouche = bouton.name;
            enfonce = bouton;
            finEnfonce = Time.time + 0.15f;
            bouton.onClick.Invoke();
        }

        // Le bouton sous le doigt grossit un peu ; celui qu'on vient de presser s'enfonce un instant
        private void MettreAJourSurvol()
        {
            foreach (Button bouton in ecran.GetComponentsInChildren<Button>(false))
            {
                float taille = bouton == enfonce && Time.time < finEnfonce ? 0.9f
                             : bouton == survole[0] || bouton == survole[1] ? 1.1f : 1f;
                Vector3 echelle = Vector3.one * taille;
                if (bouton.transform.localScale != echelle) bouton.transform.localScale = echelle;
            }
        }

        // Un doigt (ou le bout de la manette) est-il tout près de l'écran ? Alors on ne le ferme pas.
        private bool DoigtPres()
        {
            for (int d = 0; d < 2; d++)
            {
                Vector3? doigt = Doigt(d);
                if (!doigt.HasValue) continue;
                Vector3 local = ecran.InverseTransformPoint(doigt.Value);
                if (Mathf.Abs(local.x) < TailleEcran.x * 0.5f + 40f && Mathf.Abs(local.y) < TailleEcran.y * 0.5f + 40f && Mathf.Abs(local.z) < 90f)
                    return true;
            }
            return false;
        }

        private Vector3? Doigt(int index)
        {
            if (index == 0)
            {
                if (mains == null || !mains.Main(1).suivie) return null;
                return mains.Main(1).boutIndex;
            }
            if (manetteDroite == null || !manetteDroite.gameObject.activeInHierarchy) return null;
            return boutManette != null ? boutManette.position : manetteDroite.TransformPoint(new Vector3(0f, 0f, 0.06f));
        }

        private Transform BoutDeLaManette()
        {
            if (manetteDroite == null) return null;
            Transform interacteur = null;
            foreach (Transform t in manetteDroite.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Poke Point") return t;
                if (interacteur == null && t.name.Contains("Poke")) interacteur = t;
            }
            return interacteur;
        }

        public void PageSuivante() => AllerALaPage((Page + 1) % NomsPages.Length, true);
        public void PagePrecedente() => AllerALaPage((Page + NomsPages.Length - 1) % NomsPages.Length, true);

        public void AllerALaPage(int page, bool retour)
        {
            Page = Mathf.Clamp(page, 0, NomsPages.Length - 1);
            confirmationAccueil = -10f;
            MettreAJourTextes();
            if (retour)
            {
                Clic();
                Vibrer(0.2f, 0.04f);
            }
        }

        // --- Textes ---

        private void MettreAJourTextes()
        {
            if (cadran == null) return;
            ScenarioManager scenario = ScenarioManager.Instance;
            ScenarioStepId etape = scenario != null ? scenario.CurrentStep : ScenarioStepId.Welcome;
            if (etapeVue != etape) { etapeVue = etape; appelVu = false; }
            if (appel != null && appel.AppelEnCours) appelVu = true;
            string survie = ChanceSurvie.Instance != null ? ChanceSurvie.Instance.Texte : "";

            cadran.text = etape == ScenarioStepId.Welcome ? "<size=60%>Regarde-moi</size>\nMENU"
                        : PeutAppeler(etape) ? "<size=60%>Regarde-moi</size>\n<color=#5BE07A>911</color>"
                        : etape == ScenarioStepId.End ? $"FIN\n<size=65%>{survie}</size>"
                        : $"{NomsEtapes.Numero(etape)}/{NomsEtapes.NombreEtapes}\n<size=65%><color=#FF8A80>♥</color> {survie}</size>";

            if (!Ouverte) return;
            titre.text = $"<color=#7FD3FF>◄</color>  {NomsPages[Page]}  <color=#7FD3FF>►</color>";
            var p = new System.Text.StringBuilder();
            for (int i = 0; i < NomsPages.Length; i++) p.Append(i == Page ? "<color=#FFD54A>●</color> " : "<color=#8899AA>○</color> ");
            points.text = p.ToString().TrimEnd();

            zoneMenu.gameObject.SetActive(Page == PageMenu);
            contenu.gameObject.SetActive(Page != PageMenu);
            bool boutonAppelVisible = Page == PageAFaire && PeutAppeler(etape);
            Montrer(boutonAppel, boutonAppelVisible);
            // Le texte laisse la place au bouton vert en bas de l'écran
            Vector2 taille = boutonAppelVisible ? new Vector2(200f, 88f) : new Vector2(200f, 126f);
            if (contenu.rectTransform.sizeDelta != taille)
            {
                contenu.rectTransform.sizeDelta = taille;
                contenu.rectTransform.anchoredPosition = boutonAppelVisible ? new Vector2(0f, 15f) : new Vector2(0f, -4f);
            }
            if (Page == PageAFaire) contenu.text = TexteAFaire(etape);
            else if (Page == PageEtapes) contenu.text = TexteEtapes(etape, survie);
            else MettreAJourMenu(etape);
        }

        // La fin : aider l'ambulancier (soulever la victime, pousser la civière), monter dans l'ambulance, puis le bilan
        private string TexteFin()
        {
            var evacuation = PremiersGestes.Characters.Evacuation.AttendLaFin ? PremiersGestes.Characters.Evacuation.Instance : null;
            if (evacuation == null)
                return "<b>Bravo, c'est terminé !</b>\n" + Coche(true) + "Les ambulanciers prennent le relais\n" + Coche(false) + "Regarde ton bilan";

            var phase = evacuation.EtapeEvacuation;
            bool attendre = phase <= PremiersGestes.Characters.Evacuation.Phase.Civiere;
            bool souleve = phase >= PremiersGestes.Characters.Evacuation.Phase.Pousser;
            bool pousse = phase >= PremiersGestes.Characters.Evacuation.Phase.Chargement;
            bool monte = phase >= PremiersGestes.Characters.Evacuation.Phase.Interieur;
            var t = new System.Text.StringBuilder("<b>Fin · Aide les secours</b>\n");
            t.Append(Coche(souleve)).Append("Soulève la victime avec l'ambulancier\n");
            t.Append(Coche(pousse)).Append("Pousse la civière jusqu'à l'ambulance\n");
            t.Append(Coche(monte)).Append("Monte dans l'ambulance");
            if (phase == PremiersGestes.Characters.Evacuation.Phase.Terminee) t.Append('\n').Append(Coche(false)).Append("Regarde ton bilan");
            if (attendre)
                t.Append('\n').Append(Aide("attends : l'ambulancier masse, puis il va chercher la civière."));
            else if (phase == PremiersGestes.Characters.Evacuation.Phase.Soulever)
                t.Append('\n').Append(Aide(MainsVraies ? "pince la poignée verte sur ses jambes (ou montre-la du doigt et pince)." : "attrape la poignée verte sur ses jambes (bouton de saisie)."));
            else if (phase == PremiersGestes.Characters.Evacuation.Phase.Pousser)
                t.Append('\n').Append(Aide(MainsVraies ? "pince la poignée verte au pied de la civière et garde-la." : "tiens la poignée verte au pied de la civière (bouton de saisie)."));
            return t.ToString();
        }

        private static string Coche(bool fait) => fait ? "<color=#5BE07A>●</color> " : "<color=#9AA8B8>○</color> ";

        private bool MainsVraies => mains != null && mains.UneMainSuivie;

        /// <summary>La liste de ce qu'il reste à faire dans l'étape en cours, et comment le faire.</summary>
        public string TexteAFaire(ScenarioStepId etape)
        {
            if (etape == ScenarioStepId.Welcome)
                return "<b>Bienvenue !</b>\n" + Coche(false) + "Fais glisser l'écran jusqu'à <b>MENU</b>\n"
                       + Coche(false) + "Touche <b>COMMENCER</b> (guidé) ou <b>MODE EXAMEN</b>\n"
                       + Aide("Glisser : passe le doigt sur l'écran, touche les flèches ◄ ►, ou pousse le joystick droit.")
                       + (MainsVraies ? "\n" + Aide("Sans manettes : pince en visant le sol, relâche pour t'y téléporter. Assis ? Touche MODE ASSIS.") : "");
            if (etape == ScenarioStepId.End) return TexteFin();

            var t = new System.Text.StringBuilder();
            t.Append($"<b>{NomsEtapes.Numero(etape)}/{NomsEtapes.NombreEtapes} · {NomsEtapes.Nom(etape)}</b>\n");
            if (ModeJeu.EstExamen)
                return t.Append("<color=#FFB74D>Mode Examen : aucune aide.</color>\nFais les gestes comme dans la vraie vie.").ToString();

            bool vraies = MainsVraies;
            switch (etape)
            {
                case ScenarioStepId.SecureArea:
                {
                    int vus = zone != null ? zone.NombreVus : 0, total = zone != null ? zone.NombrePoints : 3;
                    t.Append(Coche(vus >= 1)).Append("Regarde la voiture arrêtée\n");
                    t.Append(Coche(vus >= 2)).Append("Regarde la circulation d'un côté\n");
                    t.Append(Coche(vus >= total)).Append($"Puis de l'autre côté  ({vus}/{total})\n");
                    t.Append(Aide("Tourne la tête vers chaque rond jaune et garde-le dans les yeux une seconde."));
                    break;
                }
                case ScenarioStepId.CheckVictim:
                {
                    bool proche = tete != null && epaule != null && Vector3.Distance(Plat(tete.position), Plat(epaule.transform.position)) < 1.3f;
                    t.Append(Coche(proche)).Append("Approche-toi de la victime\n");
                    t.Append(Coche(false)).Append("Tape sur son épaule (rond bleu) et parle-lui fort\n");
                    t.Append(Aide(vraies ? "Touche son épaule avec ta main. Trop loin ? MENU → PRÈS DE LA VICTIME."
                                         : "Joystick droit vers l'avant : vise le disque bleu pour te téléporter. Puis touche l'épaule avec la manette."));
                    break;
                }
                case ScenarioStepId.CallForHelp:
                {
                    bool envoye = (passant != null && passant.AEteEnvoye) || (porteur != null && porteur.DejaPris);
                    if (appel != null && appel.AppelEnCours)
                    {
                        // L'écran de la montre devient celui du téléphone : durée de l'appel et ce que dit le répartiteur
                        int s = Mathf.FloorToInt(Time.time - appel.DebutAppel);
                        t.Append($"<color=#5BE07A>●</color> <b>Appel en cours · 9-1-1</b>   {s / 60}:{s % 60:00}\n");
                        if (!string.IsNullOrEmpty(appel.RepliqueEnCours)) t.Append($"<i>« {appel.RepliqueEnCours} »</i>\n");
                        t.Append(Coche(envoye)).Append("DEA : envoie un passant, ou vas-y\n");
                        break;
                    }
                    t.Append(Coche(appelVu)).Append("Appelle le 911 : touche le bouton vert\n");
                    t.Append(Coche(envoye)).Append("DEA : envoie un passant, ou vas-y\n");
                    t.Append(Aide(vraies ? "Touche APPELER LE 911 avec l'index droit. Passant : montre-le du doigt et pince. Ou va à la borne verte (flèche verte) et pince la poignée du DEA."
                                         : "Touche APPELER LE 911 avec la manette droite. Passant : vise-le et appuie sur la gâchette. Ou va à la borne verte (flèche verte) et prends le DEA (bouton de prise)."));
                    break;
                }
                case ScenarioStepId.Cpr:
                {
                    int fait = compteur != null ? compteur.Total : 0, objectif = compteur != null ? compteur.compressionsAFaire : 30;
                    bool posees = compteur != null && compteur.MainsPosees;
                    t.Append(Coche(posees || fait > 0)).Append("Mains au centre de la poitrine (rond rouge)\n");
                    t.Append(Coche(fait >= objectif)).Append($"Compressions : {fait} / {objectif}\n");
                    float rythme = compteur != null ? compteur.RythmeMoyen : 0f;
                    bool bonRythme = rythme >= 100f && rythme <= 120f;
                    t.Append(Coche(bonRythme)).Append(rythme > 0f ? $"Rythme : {rythme:0} /min (100 à 120)\n" : "Rythme : 100 à 120 par minute\n");
                    t.Append(Aide(vraies ? "Une main sur l'autre, bras tendus : pousse fort vers le bas, au rythme du bip."
                                         : "Les 2 manettes l'une sur l'autre au centre de la poitrine : pousse vers le bas au rythme du bip."));
                    break;
                }
                case ScenarioStepId.Aed:
                {
                    bool livre = dea == null || dea.PeutServir;
                    int posees = dea != null ? dea.ElectrodesPosees : 0;
                    if (!livre)
                    {
                        bool passantEnRoute = passant != null && (passant.Actuel == PassantDEA.Etat.VaChercher || passant.Actuel == PassantDEA.Etat.Revient);
                        if (porteur != null && porteur.Porte) t.Append(Coche(false)).Append("Pose le DEA dans le cercle vert\n");
                        else if (passantEnRoute) t.Append(Coche(false)).Append("Attends le DEA : le passant te l'apporte\n");
                        else t.Append(Coche(false)).Append("Va chercher le DEA : borne verte, sous la flèche verte (ou le passant y va)\n");
                    }
                    t.Append(Coche(posees >= 1)).Append("Électrode 1 sur un rond vert\n");
                    t.Append(Coche(posees >= 2)).Append("Électrode 2 sur l'autre rond vert\n");
                    t.Append(Coche(dea != null && dea.Pret)).Append(dea != null && dea.EnAnalyse ? "Analyse… ne touche pas la victime\n" : "Analyse du DEA\n");
                    t.Append(Coche(false)).Append("Appuie sur le bouton rouge : CHOC\n");
                    t.Append(Aide(vraies ? "Pince une électrode orange sur le DEA, amène-la sur un rond vert et ouvre les doigts. Puis touche le bouton rouge."
                                         : "Approche la manette d'une électrode orange, serre le bouton de prise (sur le côté), amène-la sur un rond vert et lâche. Puis touche le bouton rouge."));
                    break;
                }
            }
            return t.ToString();
        }

        private static string Aide(string texte) => $"<size=82%><color=#9FD8FF>Comment : {texte}</color></size>";

        private string TexteEtapes(ScenarioStepId etape, string survie)
        {
            var t = new System.Text.StringBuilder("<b>Ta progression</b>\n");
            for (ScenarioStepId e = ScenarioStepId.SecureArea; e <= ScenarioStepId.Aed; e++)
            {
                string symbole = etape > e ? "<color=#5BE07A>●</color>" : etape == e ? "<color=#FFD54A>►</color>" : "<color=#9AA8B8>○</color>";
                string nom = etape == e ? $"<b>{NomsEtapes.Nom(e)}</b>" : NomsEtapes.Nom(e);
                t.Append($"{symbole} {NomsEtapes.Numero(e)}. {nom}\n");
            }
            if (!string.IsNullOrEmpty(survie)) t.Append($"\n<color=#FF8A80>♥</color> Chance de survie : <b>{survie}</b>");
            t.Append(ModeJeu.EstExamen ? "\n<size=82%>Mode Examen</size>" : "\n<size=82%>Mode Guidé</size>");
            return t.ToString();
        }

        private void MettreAJourMenu(ScenarioStepId etape)
        {
            bool accueil = etape == ScenarioStepId.Welcome, fin = etape == ScenarioStepId.End;
            bool examen = ModeJeu.EstExamen;
            Montrer(boutonCommencer, accueil);
            Montrer(boutonExamen, accueil);
            Montrer(boutonRepeter, !examen && !fin);
            Montrer(boutonRecommencer, !accueil && !fin);
            Montrer(boutonVictime, etape >= ScenarioStepId.CheckVictim && etape <= ScenarioStepId.Aed && placer != null && placer.pointVictime != null);
            Montrer(boutonGifles, accueil || !examen);
            Montrer(boutonAssis, true);
            Montrer(boutonAccueil, !accueil);

            Etiquette(boutonGifles, GifleVisage.Activee ? "GIFLES : OUI" : "GIFLES : NON",
                      GifleVisage.Activee ? new Color(0.9f, 0.45f, 0.15f) : new Color(0.35f, 0.38f, 0.44f));
            EtiquetteAssis();
            bool confirmer = Time.time - confirmationAccueil < 3f;
            Etiquette(boutonAccueil, confirmer ? "SÛR ? TOUCHE ENCORE" : "ACCUEIL", confirmer ? new Color(0.85f, 0.25f, 0.25f) : new Color(0.3f, 0.36f, 0.5f));

            // Les boutons visibles se rangent sur 2 colonnes, de haut en bas
            int n = 0;
            foreach (Button b in boutonsMenu)
            {
                if (!b.gameObject.activeSelf) continue;
                var rect = (RectTransform)b.transform;
                rect.anchoredPosition = new Vector2(n % 2 == 0 ? -50f : 50f, 44f - (n / 2) * 40f);
                n++;
            }
        }

        private static void Montrer(Button bouton, bool visible)
        {
            if (bouton != null && bouton.gameObject.activeSelf != visible) bouton.gameObject.SetActive(visible);
        }

        private static void Etiquette(Button bouton, string texte, Color couleur)
        {
            if (bouton == null) return;
            TMP_Text t = bouton.GetComponentInChildren<TMP_Text>(true);
            if (t != null && t.text != texte) t.text = texte;
            Image fond = bouton.GetComponent<Image>();
            if (fond != null) fond.color = couleur;
        }

        // --- Actions du menu ---

        public void Commencer()
        {
            Fermer();
            if (ancienMenu != null) ancienMenu.Commencer();
            else { ModeJeu.Choisir(Mode.Guide); ScenarioManager.Instance?.StartScenario(); }
        }

        public void CommencerExamen()
        {
            Fermer();
            if (ancienMenu != null) ancienMenu.CommencerExamen();
            else { ModeJeu.Choisir(Mode.Examen); ScenarioManager.Instance?.StartScenario(); }
        }

        public void Repeter()
        {
            if (GuideVocal.Instance != null) GuideVocal.Instance.Repeter();
        }

        public void RecommencerEtape() => ScenarioManager.Instance?.RestartStep();

        // Le 911 se compose depuis la montre : à l'étape Alerter, tant que l'appel n'a pas eu lieu
        private bool PeutAppeler(ScenarioStepId etape) => etape == ScenarioStepId.CallForHelp && appel != null && !appel.AppelEnCours && !appelVu;

        /// <summary>Bouton vert « APPELER LE 911 » de la montre : le répartiteur répond (son et texte sur la montre).</summary>
        public void Appeler911()
        {
            if (appel == null || ScenarioManager.Instance == null || ScenarioManager.Instance.CurrentStep != ScenarioStepId.CallForHelp) return;
            appel.Decrocher();
            appelVu = true;
            Vibrer(0.5f, 0.1f);
            MettreAJourTextes();
        }

        public void PresDeLaVictime()
        {
            if (placer != null) placer.AllerPresDeLaVictime();
            Fermer();
        }

        public void BasculerGifles()
        {
            if (ancienMenu != null) ancienMenu.BasculerGifles();
            else GifleVisage.Activee = !GifleVisage.Activee;
            MettreAJourTextes();
        }

        /// <summary>Mode assis : pour jouer assis sur une chaise, la vue est remontée à hauteur d'adulte debout.</summary>
        public void BasculerModeAssis()
        {
            KneelHeightAdjuster hauteur = FindAnyObjectByType<KneelHeightAdjuster>();
            if (hauteur != null) hauteur.BasculerModeAssis();
            EtiquetteAssis(); // Tout de suite, même si l'écran de la montre est fermé (il ne se met à jour qu'ouvert)
            MettreAJourTextes();
        }

        private void EtiquetteAssis()
        {
            Etiquette(boutonAssis, KneelHeightAdjuster.ModeAssis ? "MODE ASSIS : OUI" : "MODE ASSIS : NON",
                      KneelHeightAdjuster.ModeAssis ? new Color(0.2f, 0.55f, 0.45f) : new Color(0.35f, 0.38f, 0.44f));
        }

        /// <summary>Accueil : il faut toucher deux fois (la 2e dans les 3 secondes) pour tout recommencer.</summary>
        public void Accueil()
        {
            if (Time.time - confirmationAccueil < 3f)
            {
                confirmationAccueil = -10f;
                Fermer();
                ScenarioManager.Instance?.BackToHome();
                return;
            }
            confirmationAccueil = Time.time;
            MettreAJourTextes();
        }

        private void Clic()
        {
            if (son != null) son.PlayOneShot(SonsSynthetiques.Bip, 0.35f);
        }

        private void Vibrer(float force, float duree)
        {
            if (vibreur != null && !SurLaVraieMain) vibreur.SendHapticImpulse(force, duree);
        }

        private static Vector3 Plat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // --- Construction de la montre et de l'écran ---

        private void Construire()
        {
            visuel = new GameObject("MontreVisuel").transform;
            visuel.SetParent(transform, false);

            // Boîtier rond (axe Y = le cadran regarde vers le haut de la montre)
            Transform boitier = Forme(PrimitiveType.Cylinder, "Boitier", visuel, new Vector3(0.042f, 0.006f, 0.042f), Vector3.zero, Quaternion.identity,
                                      materiauBoitier, new Color(0.12f, 0.13f, 0.15f));
            // Bracelet autour du poignet (axe le long de l'avant-bras)
            Forme(PrimitiveType.Cylinder, "Bracelet", visuel, new Vector3(0.062f, 0.012f, 0.05f), new Vector3(0f, -0.022f, 0f), Quaternion.Euler(90f, 0f, 0f),
                  materiauBracelet, new Color(0.08f, 0.09f, 0.1f));
            boitier.SetAsFirstSibling();

            // Cadran : petit écran posé sur le boîtier, lisible d'un coup d'œil
            face = Toile("Cadran", visuel, new Vector2(38f, 38f));
            face.localPosition = new Vector3(0f, 0.0065f, 0f);
            face.localRotation = Quaternion.Euler(90f, 0f, 0f); // Le texte regarde vers le haut du boîtier (sens réglé dans Placer)
            Fond(face, new Color(0.02f, 0.03f, 0.05f, 1f));
            cadran = Texte(face, "TexteCadran", Vector2.zero, new Vector2(34f, 34f), 11f, TextAlignmentOptions.Center);
            cadran.fontSizeMin = 4f;
            cadran.color = new Color(1f, 0.92f, 0.6f);

            // Grand écran : il s'ouvre quand on regarde sa montre
            RectTransform toile = Toile("EcranMontreConnectee", transform, TailleEcran);
            ecran = toile;
            toile.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
            toile.GetComponent<Canvas>().sortingOrder = 20;
            Fond(toile, new Color(0.06f, 0.08f, 0.12f, 0.94f));
            titre = Texte(toile, "Titre", new Vector2(0f, 74f), new Vector2(180f, 24f), 12f, TextAlignmentOptions.Center);
            titre.fontStyle = FontStyles.Bold;
            titre.color = new Color(1f, 0.84f, 0.3f);
            contenu = Texte(toile, "Contenu", new Vector2(0f, -4f), new Vector2(200f, 126f), 8.5f, TextAlignmentOptions.TopLeft);
            contenu.fontSizeMin = 4.5f;
            points = Texte(toile, "Points", new Vector2(0f, -78f), new Vector2(80f, 14f), 8f, TextAlignmentOptions.Center);

            flecheGauche = Bouton(toile, "FlecheGauche", "◄", new Vector2(-116f, 0f), new Vector2(26f, 124f), new Color(0.2f, 0.3f, 0.45f, 0.9f), PagePrecedente);
            flecheDroite = Bouton(toile, "FlecheDroite", "►", new Vector2(116f, 0f), new Vector2(26f, 124f), new Color(0.2f, 0.3f, 0.45f, 0.9f), PageSuivante);

            // Le téléphone est dans la montre : à l'étape Alerter, un gros bouton vert en bas de la page À FAIRE appelle le 911
            boutonAppel = Bouton(toile, "BoutonAppel911", "APPELER LE 911", new Vector2(0f, -52f), new Vector2(170f, 34f), new Color(0.15f, 0.65f, 0.3f), Appeler911);
            boutonAppel.gameObject.SetActive(false);

            zoneMenu = new GameObject("PageMenu", typeof(RectTransform)).GetComponent<RectTransform>();
            zoneMenu.SetParent(toile, false);
            zoneMenu.sizeDelta = new Vector2(200f, 140f);
            zoneMenu.anchoredPosition = new Vector2(0f, -6f);
            Color bleu = new Color(0.2f, 0.45f, 0.75f);
            boutonCommencer = BoutonMenu("BoutonCommencer", "COMMENCER", new Color(0.2f, 0.6f, 0.3f), Commencer);
            boutonExamen = BoutonMenu("BoutonExamen", "MODE EXAMEN", new Color(0.85f, 0.45f, 0.1f), CommencerExamen);
            boutonRepeter = BoutonMenu("BoutonRepeter", "RÉPÉTER LA CONSIGNE", bleu, Repeter);
            boutonRecommencer = BoutonMenu("BoutonRecommencer", "RECOMMENCER L'ÉTAPE", bleu, RecommencerEtape);
            boutonVictime = BoutonMenu("BoutonPresDeLaVictime", "PRÈS DE LA VICTIME", new Color(0.15f, 0.55f, 0.6f), PresDeLaVictime);
            boutonGifles = BoutonMenu("BoutonGifles", "GIFLES : NON", new Color(0.35f, 0.38f, 0.44f), BasculerGifles);
            boutonAssis = BoutonMenu("BoutonAssis", "MODE ASSIS : NON", new Color(0.35f, 0.38f, 0.44f), BasculerModeAssis);
            boutonAccueil = BoutonMenu("BoutonAccueil", "ACCUEIL", new Color(0.3f, 0.36f, 0.5f), Accueil);

            son = toile.gameObject.AddComponent<AudioSource>();
            son.playOnAwake = false;
            son.spatialBlend = 0f;
        }

        private Button BoutonMenu(string nom, string texte, Color couleur, UnityAction action)
        {
            Button b = Bouton(zoneMenu, nom, texte, Vector2.zero, new Vector2(96f, 34f), couleur, action);
            TMP_Text etiquette = b.GetComponentInChildren<TMP_Text>(true);
            etiquette.fontSize = 7.5f;
            etiquette.fontSizeMin = 3.5f;
            boutonsMenu.Add(b);
            return b;
        }

        private Button Bouton(RectTransform parent, string nom, string texte, Vector2 position, Vector2 taille, Color couleur, UnityAction action)
        {
            var objet = new GameObject(nom, typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)objet.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = taille;
            rect.anchoredPosition = position;
            objet.GetComponent<Image>().color = couleur;
            var bouton = objet.GetComponent<Button>();
            bouton.onClick.AddListener(() => { Clic(); action(); });
            TMP_Text etiquette = Texte(rect, "Texte", Vector2.zero, taille - new Vector2(4f, 2f), 12f, TextAlignmentOptions.Center);
            etiquette.text = texte;
            etiquette.fontStyle = FontStyles.Bold;
            etiquette.raycastTarget = false;
            return bouton;
        }

        private static RectTransform Toile(string nom, Transform parent, Vector2 taille)
        {
            var objet = new GameObject(nom, typeof(RectTransform), typeof(Canvas));
            var rect = (RectTransform)objet.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = taille;
            rect.localScale = Vector3.one * Echelle;
            objet.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            return rect;
        }

        private static void Fond(RectTransform parent, Color couleur)
        {
            var objet = new GameObject("Fond", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)objet.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = objet.GetComponent<Image>();
            image.color = couleur;
            image.raycastTarget = true; // Le rayon s'arrête sur l'écran (il ne vise pas ce qu'il y a derrière)
        }

        private static TMP_Text Texte(RectTransform parent, string nom, Vector2 position, Vector2 taille, float tailleTexte, TextAlignmentOptions alignement)
        {
            var objet = new GameObject(nom, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = (RectTransform)objet.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = taille;
            rect.anchoredPosition = position;
            var texte = objet.GetComponent<TextMeshProUGUI>();
            texte.fontSize = tailleTexte;
            texte.enableAutoSizing = true;
            texte.fontSizeMax = tailleTexte;
            texte.fontSizeMin = tailleTexte * 0.5f;
            texte.alignment = alignement;
            texte.textWrappingMode = TextWrappingModes.Normal;
            texte.color = Color.white;
            texte.raycastTarget = false;
            return texte;
        }

        private static Transform Forme(PrimitiveType type, string nom, Transform parent, Vector3 taille, Vector3 position, Quaternion rotation, Material materiau, Color couleur)
        {
            GameObject objet = GameObject.CreatePrimitive(type);
            objet.name = nom;
            Destroy(objet.GetComponent<Collider>()); // Visuel seulement : ne gêne ni les rayons ni les mains
            objet.transform.SetParent(parent, false);
            objet.transform.localPosition = position;
            objet.transform.localRotation = rotation;
            objet.transform.localScale = taille;
            var rendu = objet.GetComponent<Renderer>();
            rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (materiau != null) rendu.sharedMaterial = materiau;
            else rendu.material.color = couleur;
            return objet.transform;
        }
    }
}
