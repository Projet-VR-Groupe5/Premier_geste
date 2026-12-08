using System;
using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace PremiersGestes.Interactions
{
    /// <summary>
    /// Option pour s'amuser (bouton « GIFLES » du menu de la montre, désactivée au départ) :
    /// on peut gifler la victime. Une main (manette ou vraie main suivie par le casque) qui passe vite
    /// sur son visage = une gifle : bruit de claque, la tête part sur le côté puis revient, la manette vibre,
    /// et un témoin réagit en rappelant le bon geste (dans la vraie vie, on ne gifle jamais une victime :
    /// on lui tape sur les épaules et on lui parle fort).
    /// - Seulement quand la victime est au sol et qu'on s'occupe d'elle (de Vérifier à DEA), en mode Guidé.
    /// - Toujours désactivée au lancement du jeu (l'option n'est plus gardée d'une partie à l'autre).
    /// - Pas de gifle quand le joueur se sert de sa montre (écran ouvert, ou doigt sur la montre) :
    ///   l'index qui touche l'écran près du visage de la victime comptait comme une gifle (vidéo du 7 décembre).
    /// - Ne valide aucune étape et ne casse rien ; le bilan compte les gifles.
    /// </summary>
    public class GifleVisage : MonoBehaviour
    {
        private const string AncienneCle = "PremiersGestes.Gifles"; // Avant : l'option était gardée d'une partie à l'autre

        /// <summary>L'option choisie sur la montre. Toujours NON au lancement du jeu.</summary>
        public static bool Activee { get; set; }

        // À chaque lancement (même sans rechargement des scripts dans Unity) : l'option revient à NON
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void RemettreANon()
        {
            Activee = false;
            if (PlayerPrefs.HasKey(AncienneCle))
            {
                PlayerPrefs.DeleteKey(AncienneCle);
                PlayerPrefs.Save();
            }
        }

        [Tooltip("Une main à moins de cette distance de la montre (ou de son écran) s'en sert : elle ne gifle pas (m).")]
        public float distanceMontre = 0.15f;

        [Header("Victime")]
        [Tooltip("L'os de la tête de la victime.")]
        public Transform tete;
        [Tooltip("Rayon de la zone du visage (en mètres).")]
        public float rayon = 0.15f;
        [Tooltip("Centre du visage par rapport à l'os de la tête, en mètres (Y : vers le haut du crâne, Z : vers le nez).")]
        public Vector3 centreVisage = new Vector3(0f, 0.09f, 0.05f);

        [Header("Mains du joueur")]
        [Tooltip("Le compteur de la RCR : il connaît les manettes et les vraies mains.")]
        public CompteurCompressions compteur;
        [Tooltip("Vitesse minimale de la main pour une gifle (en m/s) : une main posée doucement ne compte pas.")]
        public float vitesseMin = 1.2f;
        [Tooltip("Au-delà, c'est un saut (téléportation), pas une gifle (en m/s).")]
        public float vitesseMax = 12f;
        [Tooltip("Pause minimale entre deux gifles (en secondes).")]
        public float pause = 0.6f;

        [Header("Réaction")]
        public AudioSource son;
        [Tooltip("Bulles des témoins : le plus proche de la victime réagit.")]
        public SousTitres[] temoins = new SousTitres[0];
        [TextArea]
        public string[] repliques =
        {
            "Hé ! On ne gifle pas une victime ! Tape plutôt sur ses épaules.",
            "Il ne va pas se réveiller comme ça… Continue le massage !",
            "Arrête de le gifler, il a besoin de compressions !",
            "Euh… ça, ce n'est pas dans la formation !"
        };
        [Tooltip("De combien la tête tourne sous la gifle (en degrés).")]
        public float angleTete = 28f;
        [Tooltip("Durée du mouvement de la tête (en secondes).")]
        public float dureeTete = 0.55f;

        /// <summary>Nombre de gifles pendant la partie (affiché dans le bilan).</summary>
        public int Nombre { get; private set; }

        /// <summary>À chaque gifle.</summary>
        public event Action Giflee;

        // Les 4 mains possibles : manette gauche, manette droite, vraie main gauche, vraie main droite
        private readonly Vector3[] avant = new Vector3[4];
        private readonly bool[] suivie = new bool[4];
        private readonly Transform[] paumes = new Transform[2];
        private float derniere = -10f;
        private int prochaineReplique;
        private ScenarioStepId? derniereEtape;

        private Animator animateur;
        private MontreConnectee montre;
        private Quaternion repos;
        private float debutSecousse = -10f;
        private float sensSecousse = 1f;

        private void Awake()
        {
            if (tete != null) animateur = tete.GetComponentInParent<Animator>();
        }

        private void OnEnable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged += OnStepChanged;
        }

        private void OnDisable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
            RemettreLaTete();
        }

        private void OnStepChanged(ScenarioStepId step)
        {
            if (step == ScenarioStepId.Welcome || derniereEtape == ScenarioStepId.End) Nombre = 0; // Nouvelle partie
            derniereEtape = step;
            RemettreLaTete();
        }

        /// <summary>Les gifles marchent en ce moment : option activée, mode Guidé, victime au sol qu'on soigne.</summary>
        public static bool Possible
        {
            get
            {
                if (!Activee || ModeJeu.EstExamen || ScenarioManager.Instance == null) return false;
                ScenarioStepId etape = ScenarioManager.Instance.CurrentStep;
                return etape >= ScenarioStepId.CheckVictim && etape <= ScenarioStepId.Aed;
            }
        }

        private void Update()
        {
            if (tete == null || compteur == null || !Possible)
            {
                Array.Clear(suivie, 0, suivie.Length);
                return;
            }

            Vector3 visage = CentreDuVisage;
            float dt = Mathf.Max(Time.deltaTime, 0.001f);
            for (int i = 0; i < 4; i++)
            {
                Transform main = Main(i);
                if (main == null)
                {
                    suivie[i] = false;
                    continue;
                }
                Vector3 position = main.position;
                if (suivie[i] && Vector3.Distance(position, visage) <= rayon && !SeSertDeLaMontre(position))
                {
                    Vector3 vitesse = (position - avant[i]) / dt;
                    float v = vitesse.magnitude;
                    if (v >= vitesseMin && v <= vitesseMax) Gifler(vitesse, i < 2 ? main : null);
                }
                avant[i] = position;
                suivie[i] = true;
            }
        }

        /// <summary>
        /// Le joueur se sert de sa montre : son écran est ouvert, ou cette main est tout près de la montre ou de son écran
        /// (l'index qui touche un bouton). Elle ne compte alors pas comme une gifle.
        /// </summary>
        public bool SeSertDeLaMontre(Vector3 main)
        {
            if (montre == null) montre = FindAnyObjectByType<MontreConnectee>();
            if (montre == null) return false;
            if (montre.Ouverte) return true;
            Transform visuel = montre.Visuel, ecran = montre.Ecran;
            if (visuel != null && visuel.gameObject.activeInHierarchy && Vector3.Distance(main, visuel.position) < distanceMontre) return true;
            return ecran != null && ecran.gameObject.activeInHierarchy && Vector3.Distance(main, ecran.position) < distanceMontre + 0.1f;
        }

        /// <summary>
        /// Une gifle (aussi appelée par le test automatique). <paramref name="vitesse"/> : le mouvement de la main,
        /// <paramref name="manette"/> : la manette qui vibre (null pour une vraie main). Faux si les gifles sont désactivées.
        /// </summary>
        public bool Gifler(Vector3 vitesse, Transform manette = null)
        {
            if (!Possible || Time.time - derniere < pause) return false;
            derniere = Time.time;
            Nombre++;

            if (son != null)
            {
                son.transform.position = CentreDuVisage; // Le bruit vient du visage
                son.PlayOneShot(SonsSynthetiques.Claque, 1f);
            }
            if (manette != null)
            {
                HapticImpulsePlayer vibreur = manette.GetComponentInChildren<HapticImpulsePlayer>();
                if (vibreur != null) vibreur.SendHapticImpulse(0.9f, 0.12f);
            }

            // La tête part dans le sens de la main
            if (tete != null)
            {
                if (Time.time - debutSecousse >= dureeTete) repos = tete.localRotation; // Pas déjà en train de bouger
                sensSecousse = Vector3.Dot(vitesse, tete.right) >= 0f ? 1f : -1f;
                debutSecousse = Time.time;
            }

            SousTitres bulle = TemoinLePlusProche();
            if (bulle != null && repliques.Length > 0)
            {
                bulle.Dire(repliques[prochaineReplique % repliques.Length], 4f);
                prochaineReplique++;
            }
            Debug.Log($"[Gifle] Gifle n° {Nombre}.");
            Giflee?.Invoke();
            return true;
        }

        // La tête tourne vite, puis revient doucement à sa place
        private void LateUpdate()
        {
            if (tete == null || debutSecousse < 0f) return;
            float t = (Time.time - debutSecousse) / Mathf.Max(dureeTete, 0.01f);
            bool animee = animateur != null && animateur.enabled && animateur.runtimeAnimatorController != null;
            if (t >= 1f)
            {
                RemettreLaTete();
                return;
            }
            float force = t < 0.15f ? t / 0.15f : Mathf.SmoothStep(1f, 0f, (t - 0.15f) / 0.85f);
            Quaternion tour = Quaternion.AngleAxis(angleTete * force * sensSecousse, Vector3.up); // Autour du cou
            // Une tête animée est remise en place à chaque image par l'Animator ; sinon on part de sa pose de repos
            tete.localRotation = (animee ? tete.localRotation : repos) * tour;
        }

        private void RemettreLaTete()
        {
            if (tete != null && debutSecousse >= 0f && (animateur == null || animateur.runtimeAnimatorController == null))
                tete.localRotation = repos;
            debutSecousse = -10f;
        }

        // Manettes : seulement si elles sont actives ; vraies mains : seulement si le casque les voit
        private Transform Main(int index)
        {
            if (index < 2)
            {
                Transform manette = index == 0 ? compteur.mainGauche : compteur.mainDroite;
                return manette != null && manette.gameObject.activeInHierarchy ? manette : null;
            }
            int cote = index - 2;
            XRHandTrackingEvents[] mains = compteur.mainsSuivies;
            if (mains == null || cote >= mains.Length) return null;
            XRHandTrackingEvents main = mains[cote];
            if (main == null || !main.isActiveAndEnabled || !main.handIsTracked) return null;
            if (paumes[cote] == null)
            {
                foreach (Transform t in main.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.EndsWith("Palm")) continue;
                    paumes[cote] = t;
                    break;
                }
            }
            return paumes[cote];
        }

        private SousTitres TemoinLePlusProche()
        {
            SousTitres meilleur = null;
            float plusPres = float.MaxValue;
            foreach (SousTitres bulle in temoins)
            {
                if (bulle == null || !bulle.gameObject.activeInHierarchy) continue;
                float distance = tete != null ? Vector3.Distance(bulle.transform.position, tete.position) : 0f;
                if (distance >= plusPres) continue;
                plusPres = distance;
                meilleur = bulle;
            }
            return meilleur;
        }

        /// <summary>Le centre du visage dans le monde (en mètres depuis l'os de la tête, quelle que soit l'échelle du modèle).</summary>
        public Vector3 CentreDuVisage => tete != null ? tete.position + tete.rotation * centreVisage : transform.position;
    }
}
