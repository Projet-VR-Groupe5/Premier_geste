using System.Collections.Generic;
using PremiersGestes.Scenario;
using UnityEngine;

namespace PremiersGestes.Interactions
{
    /// <summary>
    /// Mains réalistes pendant la RCR quand on joue avec les manettes.
    /// Dès que les deux manettes sont posées sur la poitrine de la victime, leurs modèles disparaissent et laissent
    /// la place à deux mains croisées : le talon de la main du dessous sur le sternum, la main du dessus posée
    /// par-dessus, les doigts entrelacés. Les mains s'enfoncent avec le mouvement des manettes.
    /// Deux avant-bras remontent des poignets vers les épaules du joueur (sinon on verrait le poignet coupé) :
    /// un peu de peau au-dessus du poignet, puis la manche du joueur.
    /// Avec le suivi des mains du Quest (manettes posées), ce sont les vraies mains du joueur qui s'affichent
    /// (objets « Main gauche (suivi) » et « Main droite (suivi) ») : ce script ne montre alors rien.
    /// </summary>
    public class MainsRCR : MonoBehaviour
    {
        [Header("Références")]
        public CompteurCompressions compteur;
        [Tooltip("Modèle de la main posée à plat sur la poitrine (main droite).")]
        public Transform mainDuDessous;
        [Tooltip("Modèle de la main posée par-dessus, doigts entrelacés (main gauche).")]
        public Transform mainDuDessus;
        [Tooltip("Caméra du joueur : les doigts pointent devant lui, vers l'autre côté de la victime.")]
        public Transform tete;
        [Tooltip("Modèles des manettes, cachés tant que les mains croisées sont affichées.")]
        public GameObject[] visuelsManettes;
        [Tooltip("Avant-bras de la main du dessous (droite) : il remonte vers l'épaule droite du joueur.")]
        public Transform avantBrasDessous;
        [Tooltip("Avant-bras de la main du dessus (gauche) : il remonte vers l'épaule gauche du joueur.")]
        public Transform avantBrasDessus;

        [Header("Réglages")]
        [Tooltip("Enfoncement maximal affiché (en mètres).")]
        public float enfoncementMax = 0.07f;
        [Tooltip("Hauteur du centre de la paume du dessous au-dessus de la poitrine (en mètres).")]
        public float hauteurPaume = 0.02f;
        [Tooltip("Épaisseur d'une main : la main du dessus repose sur le dos de celle du dessous (en mètres).")]
        public float epaisseurMain = 0.028f;
        [Tooltip("Décalage sur le côté de la main du dessus, pour que ses doigts passent entre ceux du dessous.")]
        public float decalageDoigts = 0.008f;
        [Tooltip("Rayon des avant-bras (en mètres).")]
        public float rayonAvantBras = 0.028f;
        [Tooltip("Longueur de peau visible au-dessus du poignet ; plus haut, la manche du joueur (en mètres).")]
        public float longueurPeau = 0.13f;
        [Tooltip("Rayon de la manche (en mètres) : un peu plus large que le bras.")]
        public float rayonManche = 0.043f;
        [Tooltip("Épaules du joueur par rapport à ses yeux (en mètres) : X sur le côté, Y en hauteur, Z vers l'avant.")]
        public Vector3 epaules = new Vector3(0.17f, -0.25f, -0.06f);

        // Pliage des doigts (en degrés) : phalange proximale, intermédiaire, distale.
        // La main du dessous a les doigts un peu relevés (ils ne touchent pas la poitrine),
        // ceux de la main du dessus s'enroulent par-dessus et entre les doigts du dessous.
        private static readonly float[] DoigtsDessous = { -18f, 12f, 6f };
        private static readonly float[] DoigtsDessus = { 42f, 38f, 18f };
        private static readonly float[] PouceDessous = { 0f, 8f, 6f };
        private static readonly float[] PouceDessus = { 12f, 22f, 15f };
        private static readonly string[] Doigts = { "Index", "Middle", "Ring", "Little" };

        /// <summary>Pour les tests : affiche les mains sur la poitrine même sans manettes.</summary>
        [System.NonSerialized] public bool forcerAffichage;

        /// <summary>Avec forcerAffichage : les mains appuient toutes seules au rythme de la RCR (110 par minute, 5 cm).</summary>
        [System.NonSerialized] public bool demonstration;

        /// <summary>Vrai quand les mains croisées sont affichées.</summary>
        public bool Visible { get; private set; }

        private readonly Dictionary<Transform, Quaternion> repos = new Dictionary<Transform, Quaternion>();
        private readonly List<Renderer> rendus = new List<Renderer>();
        private Transform poignetDessous, poignetDessus;

        private void Awake()
        {
            PoserMains();
            Afficher(false, true);
        }

        private void OnDisable()
        {
            Afficher(false);
        }

        private void LateUpdate()
        {
            bool rcr = ScenarioManager.Instance != null && ScenarioManager.Instance.CurrentStep == ScenarioStepId.Cpr;
            bool montrer = rcr && compteur != null && compteur.pointCompression != null
                           && (forcerAffichage || (compteur.MainsPosees && compteur.AvecManettes));

            if (montrer)
            {
                Vector3 positionTete = tete != null ? tete.position : compteur.pointCompression.position - transform.forward;
                float enfoncement = !forcerAffichage ? compteur.Enfoncement
                    : demonstration ? Mathf.Min(0.05f, enfoncementMax) * 0.5f * (1f - Mathf.Cos(Time.time * 2f * Mathf.PI * 110f / 60f))
                    : 0f;
                Placer(compteur.pointCompression, positionTete, enfoncement);
            }
            Afficher(montrer);
        }

        /// <summary>
        /// Pose les mains sur le point de compression, les doigts pointés à l'opposé du joueur,
        /// enfoncées de « enfoncement » mètres.
        /// </summary>
        public void Placer(Transform point, Vector3 positionTete, float enfoncement)
        {
            Vector3 avant = point.position - positionTete;
            avant.y = 0f;
            if (avant.sqrMagnitude < 0.0001f)
            {
                avant = transform.forward;
                avant.y = 0f;
            }
            if (avant.sqrMagnitude < 0.0001f) avant = Vector3.forward;

            avant.Normalize();
            Vector3 position = point.position + Vector3.down * Mathf.Clamp(enfoncement, 0f, enfoncementMax);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(avant, Vector3.up));

            // Les avant-bras remontent des poignets vers les épaules du joueur (bras tendus, comme pour la RCR)
            Vector3 droite = Vector3.Cross(Vector3.up, avant);
            Vector3 centreEpaules = positionTete + Vector3.up * epaules.y + avant * epaules.z;
            PlacerAvantBras(avantBrasDessous, poignetDessous, centreEpaules + droite * epaules.x);
            PlacerAvantBras(avantBrasDessus, poignetDessus, centreEpaules - droite * epaules.x);
        }

        // Un avant-bras : un cylindre de peau (« Bras ») du poignet jusqu'à la manche, une manche (« Manche ») jusqu'à l'épaule,
        // et une boule (« Poignet ») qui arrondit le poignet. Sans manche (ancienne installation), la peau va jusqu'à l'épaule.
        private void PlacerAvantBras(Transform bras, Transform poignet, Vector3 epaule)
        {
            if (bras == null || poignet == null) return;
            Vector3 vers = epaule - poignet.position;
            if (vers.sqrMagnitude < 0.0001f) return;
            float longueur = Mathf.Clamp(vers.magnitude, 0.15f, 0.75f);
            bras.SetPositionAndRotation(poignet.position, Quaternion.FromToRotation(Vector3.up, vers.normalized));

            Transform manche = bras.Find("Manche");
            float peau = manche != null ? Mathf.Min(longueurPeau, longueur) : longueur;
            // Cylindre de Unity : axe Y, 2 m de haut et 1 m de diamètre à l'échelle 1
            Cylindre(bras.Find("Bras"), 0f, peau + 0.01f, rayonAvantBras * 2f); // 1 cm sous la manche : pas de trou entre les deux
            if (manche != null) Cylindre(manche, peau, longueur, rayonManche * 2f);

            float diametre = rayonAvantBras * 2f;
            Transform boule = bras.Find("Poignet");
            if (boule != null)
            {
                boule.localPosition = Vector3.zero;
                boule.localScale = Vector3.one * diametre;
            }
        }

        // Un cylindre le long de l'axe du bras, de « debut » à « fin » (en mètres depuis le poignet)
        private static void Cylindre(Transform cylindre, float debut, float fin, float diametre)
        {
            if (cylindre == null) return;
            float demi = Mathf.Max(0.001f, (fin - debut) * 0.5f);
            cylindre.localPosition = new Vector3(0f, debut + demi, 0f);
            cylindre.localRotation = Quaternion.identity;
            cylindre.localScale = new Vector3(diametre, demi, diametre);
        }

        /// <summary>
        /// Met les deux mains dans la position de la RCR, par rapport à cet objet
        /// (+Z : direction des doigts, +Y : vers le haut).
        /// Les os suivent la convention de XR Hands : +Z le long du doigt, +Y vers le dos de la main,
        /// et une rotation positive autour de X plie le doigt vers la paume.
        /// </summary>
        [ContextMenu("Poser les mains (aperçu)")]
        public void PoserMains()
        {
            Poser(mainDuDessous, new Vector3(0f, hauteurPaume, 0f), DoigtsDessous, PouceDessous);
            Poser(mainDuDessus, new Vector3(decalageDoigts, hauteurPaume + epaisseurMain, -0.01f), DoigtsDessus, PouceDessus);

            poignetDessous = mainDuDessous != null ? Os(mainDuDessous, "Wrist") : null;
            poignetDessus = mainDuDessus != null ? Os(mainDuDessus, "Wrist") : null;

            rendus.Clear();
            foreach (Transform modele in new[] { mainDuDessous, mainDuDessus })
            {
                if (modele == null) continue;
                foreach (SkinnedMeshRenderer rendu in modele.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    rendu.updateWhenOffscreen = true; // Les os bougent loin de leur position d'origine
                    rendus.Add(rendu);
                }
            }
            foreach (Transform bras in new[] { avantBrasDessous, avantBrasDessus })
            {
                if (bras != null) rendus.AddRange(bras.GetComponentsInChildren<MeshRenderer>(true));
            }
        }

        /// <summary>Montre les mains croisées et cache les manettes (ou l'inverse).</summary>
        public void Afficher(bool visible, bool toujours = false)
        {
            if (!toujours && visible == Visible) return;
            Visible = visible;
            foreach (Renderer rendu in rendus)
            {
                if (rendu != null) rendu.enabled = visible;
            }
            if (visuelsManettes == null) return;
            foreach (GameObject visuel in visuelsManettes)
            {
                if (visuel != null) visuel.SetActive(!visible);
            }
        }

        private void Poser(Transform modele, Vector3 positionPaume, float[] doigts, float[] pouce)
        {
            if (modele == null) return;
            Transform poignet = Os(modele, "Wrist");
            Transform paume = Os(modele, "Palm");
            if (poignet == null || paume == null)
            {
                Debug.LogWarning($"[Mains RCR] Os du poignet ou de la paume introuvables dans « {modele.name} ».", this);
                return;
            }

            foreach (string doigt in Doigts)
            {
                Plier(modele, doigt + "Proximal", doigts[0]);
                Plier(modele, doigt + "Intermediate", doigts[1]);
                Plier(modele, doigt + "Distal", doigts[2]);
            }
            Plier(modele, "ThumbMetacarpal", pouce[0]);
            Plier(modele, "ThumbProximal", pouce[1]);
            Plier(modele, "ThumbDistal", pouce[2]);

            // Paume vers le bas, doigts vers l'avant : le repère du poignet prend celui de cet objet
            poignet.rotation = transform.rotation;
            Vector3 decalage = paume.position - poignet.position;
            poignet.position = transform.TransformPoint(positionPaume) - decalage;
        }

        // Plie un os à partir de sa position de repos (mémorisée la première fois)
        private void Plier(Transform modele, string nom, float angle)
        {
            Transform os = Os(modele, nom);
            if (os == null) return;
            if (!repos.TryGetValue(os, out Quaternion rotationRepos))
            {
                rotationRepos = os.localRotation;
                repos[os] = rotationRepos;
            }
            os.localRotation = rotationRepos * Quaternion.Euler(angle, 0f, 0f);
        }

        // Les os s'appellent L_IndexProximal, R_Palm… : on les trouve par la fin de leur nom
        private static Transform Os(Transform racine, string fin)
        {
            foreach (Transform t in racine.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith(fin, System.StringComparison.OrdinalIgnoreCase)) return t;
            }
            return null;
        }
    }
}
