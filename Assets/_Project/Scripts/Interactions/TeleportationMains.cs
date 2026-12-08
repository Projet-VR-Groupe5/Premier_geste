using PremiersGestes.Characters;
using PremiersGestes.Scenario;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace PremiersGestes.Interactions
{
    /// <summary>
    /// Se téléporter sans manette, avec la vraie main : pincer (pouce contre index) en visant le sol devant soi,
    /// un arc montre où on va (bleu = on peut y aller) ; relâcher = on y va (court fondu au noir).
    /// - Pincer un objet l'attrape (ou désigne un passant) : ce pincement-là ne téléporte pas.
    /// - On va là où les manettes peuvent téléporter : sol du parc, rue, disques bleus.
    /// - Pas pendant le massage (les mains sont sur la poitrine) ni une fois la civière dans l'ambulance.
    /// - Seulement avec la main droite : la main gauche porte la montre (en la regardant ou en touchant son écran,
    ///   un pincement de la main gauche lançait l'arc par erreur). Exception : si la main droite tient quelque chose
    ///   (le DEA qu'on rapporte), la main gauche peut se téléporter.
    /// Les manettes gardent leur propre téléportation.
    /// </summary>
    [DefaultExecutionOrder(20)] // Après InteractionsMains : on sait déjà si le pincement a attrapé quelque chose
    public class TeleportationMains : MonoBehaviour
    {
        public MainsJoueur mains;
        public InteractionsMains interactions;
        public PlacerJoueur placerJoueur;
        [Tooltip("La tête du joueur (Main Camera). Vide = la caméra principale.")]
        public Transform tete;
        [Tooltip("Le corps du joueur (XR Origin) : l'arc ne s'arrête pas sur lui.")]
        public Transform joueur;
        public LineRenderer arc;
        [Tooltip("Le disque posé là où on va arriver.")]
        public Transform cible;
        public Material materiauValide;
        public Material materiauInvalide;

        [Tooltip("Vitesse de départ de l'arc (m/s) : plus grande = on vise plus loin.")]
        public float vitesse = 7f;
        [Tooltip("Il faut garder le pincement un court moment avant que l'arc apparaisse (pas de téléportation par erreur).")]
        public float delaiVisee = 0.25f;
        [Tooltip("Distance maximale d'une téléportation (m).")]
        public float porteeMax = 10f;
        [Tooltip("Seule la main droite se téléporte (la gauche porte la montre). La gauche peut le faire si la droite tient un objet.")]
        public bool mainDroiteSeulement = true;

        /// <summary>Une main vise (l'arc est affiché).</summary>
        public bool Vise => mainQuiVise >= 0;
        /// <summary>L'arc tombe sur un endroit où on peut aller.</summary>
        public bool CibleValide { get; private set; }
        public Vector3 PointVise { get; private set; }
        /// <summary>Nombre de téléportations faites avec les mains.</summary>
        public int Teleportations { get; private set; }

        private static readonly Vector3 Gravite = new Vector3(0f, -9.81f, 0f);
        private const float Pas = 0.04f;

        private int mainQuiVise = -1;
        private readonly bool[] pinceLibre = new bool[2];
        private readonly float[] debutPince = new float[2];
        private readonly Vector3[] points = new Vector3[70];
        private Transform ancreVisee;

        private void Awake()
        {
            if (mains == null) mains = FindAnyObjectByType<MainsJoueur>();
            if (interactions == null) interactions = FindAnyObjectByType<InteractionsMains>();
            if (placerJoueur == null) placerJoueur = FindAnyObjectByType<PlacerJoueur>();
            if (tete == null && Camera.main != null) tete = Camera.main.transform;
            if (joueur == null && placerJoueur != null && placerJoueur.origine != null) joueur = placerJoueur.origine.transform;
            Cacher();
        }

        private void OnDisable() => Cacher();

        private void Update()
        {
            if (mains == null || placerJoueur == null || tete == null) return;
            bool permis = Permis();
            for (int i = 0; i < 2; i++)
            {
                MainsJoueur.EtatMain main = mains.Main(i);
                if (main.pinceCommence)
                {
                    // Un nouveau pincement : libre s'il n'a rien attrapé et qu'il n'est pas tout près de l'autre poignet (la montre)
                    debutPince[i] = Time.time;
                    pinceLibre[i] = permis && interactions != null && interactions.Tenu(i) == null && !interactions.PinceUtilisee(i)
                                    && MainPermise(i) && LoinDeLAutreMain(i, main);
                }

                if (mainQuiVise == i)
                {
                    if (!main.suivie || !permis || interactions.Tenu(i) != null)
                    {
                        pinceLibre[i] = false; // Annulé : ce pincement ne vise plus
                        Cacher();
                    }
                    else if (!main.pince) Partir();
                    else Viser(i, main);
                }
                else if (mainQuiVise < 0 && permis && main.suivie && main.pince && pinceLibre[i]
                         && Time.time - debutPince[i] >= delaiVisee && interactions.Tenu(i) == null)
                {
                    mainQuiVise = i;
                    Viser(i, main);
                }
            }
        }

        private bool Permis()
        {
            if (placerJoueur.EnDeplacement || interactions == null) return false;
            ScenarioManager scenario = ScenarioManager.Instance;
            if (scenario == null) return true;
            if (scenario.CurrentStep == ScenarioStepId.Cpr) return false; // Les mains sont sur la poitrine
            Evacuation evacuation = Evacuation.Instance;
            return !(scenario.CurrentStep == ScenarioStepId.End && evacuation != null && evacuation.EtapeEvacuation >= Evacuation.Phase.Chargement);
        }

        // Main droite (1) ; la gauche (0) seulement si la droite est occupée (elle porte le DEA, par exemple)
        private bool MainPermise(int cote)
        {
            if (!mainDroiteSeulement || cote == 1) return true;
            return interactions != null && interactions.Tenu(1) != null;
        }

        private bool LoinDeLAutreMain(int cote, MainsJoueur.EtatMain main)
        {
            MainsJoueur.EtatMain autre = mains.Main(1 - cote);
            return !autre.suivie || Vector3.Distance(main.PointDePince, autre.poignet.position) > 0.2f;
        }

        // L'arc part de la main, dans la direction épaule → main (stable, même si la main tremble un peu)
        private void Viser(int cote, MainsJoueur.EtatMain main)
        {
            Vector3 droite = Vector3.ProjectOnPlane(tete.right, Vector3.up).normalized;
            Vector3 epaule = tete.position + Vector3.down * 0.2f + droite * (cote == 1 ? 0.17f : -0.17f);
            Vector3 depart = main.PointDePince;
            Vector3 direction = depart - epaule;
            if (direction.sqrMagnitude < 0.0001f) direction = tete.forward;
            Vector3 lancer = direction.normalized * vitesse;

            int n = 0;
            points[n++] = depart;
            CibleValide = false;
            ancreVisee = null;
            Vector3 avant = depart;
            for (int k = 1; k < points.Length; k++)
            {
                float t = k * Pas;
                Vector3 suivant = depart + lancer * t + 0.5f * t * t * Gravite;
                if (Toucher(avant, suivant, out RaycastHit touche))
                {
                    points[n++] = touche.point;
                    PointVise = touche.point;
                    CibleValide = Valide(touche);
                    break;
                }
                points[n++] = suivant;
                avant = suivant;
            }

            if (arc != null)
            {
                arc.enabled = true;
                arc.positionCount = n;
                for (int k = 0; k < n; k++) arc.SetPosition(k, points[k]);
                Material materiau = CibleValide ? materiauValide : materiauInvalide;
                if (materiau != null && arc.sharedMaterial != materiau) arc.sharedMaterial = materiau;
            }
            if (cible != null)
            {
                if (cible.gameObject.activeSelf != CibleValide) cible.gameObject.SetActive(CibleValide);
                if (CibleValide) cible.SetPositionAndRotation(PointVise + Vector3.up * 0.01f, Quaternion.identity);
            }
        }

        // Le premier obstacle sur ce bout d'arc (en ignorant le joueur lui-même)
        private bool Toucher(Vector3 a, Vector3 b, out RaycastHit premier)
        {
            premier = default;
            Vector3 segment = b - a;
            float longueur = segment.magnitude;
            if (longueur < 1e-5f) return false;
            float plusPres = float.MaxValue;
            bool trouve = false;
            foreach (RaycastHit touche in Physics.RaycastAll(a, segment / longueur, longueur, ~0, QueryTriggerInteraction.Ignore))
            {
                if (touche.distance >= plusPres) continue;
                if (joueur != null && touche.collider.transform.IsChildOf(joueur)) continue;
                plusPres = touche.distance;
                premier = touche;
                trouve = true;
            }
            return trouve;
        }

        // On peut y aller : un sol plat, pas trop loin, où les manettes aussi peuvent téléporter
        private bool Valide(RaycastHit touche)
        {
            if (touche.normal.y < 0.7f) return false;
            Vector3 plat = Vector3.ProjectOnPlane(touche.point - tete.position, Vector3.up);
            if (plat.magnitude > porteeMax) return false;
            var zone = touche.collider.GetComponentInParent<BaseTeleportationInteractable>();
            if (zone == null || !zone.isActiveAndEnabled) return false;
            if (zone.colliders.Count > 0 && !zone.colliders.Contains(touche.collider)) return false; // Ex. le toit d'un immeuble de la rue
            if (zone is TeleportationAnchor ancre)
                ancreVisee = ancre.teleportAnchorTransform != null ? ancre.teleportAnchorTransform : ancre.transform;
            return true;
        }

        // La main s'ouvre : on y va
        private void Partir()
        {
            bool valide = CibleValide;
            Vector3 point = PointVise;
            Transform ancre = ancreVisee;
            pinceLibre[mainQuiVise] = false;
            Cacher();
            if (!valide) return;
            Vector3 regard = ancre != null ? ancre.forward : Vector3.ProjectOnPlane(tete.forward, Vector3.up);
            placerJoueur.Aller(ancre != null ? ancre.position : point, regard);
            Teleportations++;
        }

        private void Cacher()
        {
            mainQuiVise = -1;
            CibleValide = false;
            ancreVisee = null;
            if (arc != null)
            {
                arc.positionCount = 0;
                arc.enabled = false;
            }
            if (cible != null && cible.gameObject.activeSelf) cible.gameObject.SetActive(false);
        }
    }
}
