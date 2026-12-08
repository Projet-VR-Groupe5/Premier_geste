using System.Collections.Generic;
using PremiersGestes.Characters;
using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace PremiersGestes.Interactions
{
    /// <summary>
    /// Aller chercher le DEA soi-même, au lieu d'envoyer le passant :
    /// - dans sa borne, une poignée verte brille sur le DEA (à partir de l'étape Alerter) ;
    /// - on l'attrape de près : pincer avec la vraie main, ou bouton de saisie de la manette ;
    /// - on le porte (il suit la main) en marchant ou en se téléportant (avec l'autre main si la droite le tient) ;
    /// - un cercle vert montre où le poser, à côté de la victime : lâché dedans, il se pose à sa place.
    ///   Lâché ailleurs, il tombe au sol, et on peut le reprendre.
    /// Si le joueur prend le DEA, le passant n'y va pas (ou fait demi-tour s'il était en route).
    /// En mode Guidé, une balise verte (flèche « DEA ») flotte au-dessus de la borne tant qu'on peut aller le chercher :
    /// on voit de loin où il est (vidéo du 7 décembre : l'option passait inaperçue).
    /// </summary>
    [DefaultExecutionOrder(15)] // Après InteractionsMains et Poignee : on sait déjà si la main tient la poignée
    public class PorterDEA : MonoBehaviour
    {
        [Tooltip("Ce qui déplace le DEA (modèle + électrodes).")]
        public ApporterDEA dea;

        [Tooltip("La poignée verte posée sur le DEA (elle le suit).")]
        public Poignee poignee;

        [Tooltip("Le cercle vert à côté de la victime : là où poser le DEA.")]
        public Transform cercle;

        [Tooltip("Le passant qui peut aussi aller le chercher.")]
        public PassantDEA passant;

        [Tooltip("La balise verte au-dessus de la borne (flèche + « DEA ») : visible en mode Guidé tant qu'on peut aller chercher le DEA.")]
        public Transform balise;

        /// <summary>La balise verte au-dessus de la borne est visible.</summary>
        public bool BaliseVisible => balise != null && balise.gameObject.activeInHierarchy;

        [Tooltip("Lâché à moins de cette distance (en mètres) du cercle, le DEA se pose à sa place à côté de la victime.")]
        public float rayonDepot = 1.5f;

        [Tooltip("À partir de cette étape, on peut aller chercher le DEA (jusqu'à l'étape DEA).")]
        public ScenarioStepId premiereEtape = ScenarioStepId.CallForHelp;

        /// <summary>Le joueur porte le DEA en ce moment.</summary>
        public bool Porte { get; private set; }

        /// <summary>Le joueur a pris le DEA au moins une fois (depuis l'accueil).</summary>
        public bool DejaPris { get; private set; }

        /// <summary>Le joueur a posé lui-même le DEA à côté de la victime.</summary>
        public bool PoseParLeJoueur { get; private set; }

        /// <summary>La poignée du DEA brille : on peut aller le chercher.</summary>
        public bool Disponible { get; private set; }

        private Vector3 decalage;     // Du point tenu au centre du DEA
        private Vector3 tailleCercle = Vector3.one;
        private Vector3 placeBalise;
        private AudioSource son;

        private void Awake()
        {
            if (cercle != null)
            {
                tailleCercle = cercle.localScale;
                cercle.gameObject.SetActive(false);
            }
            if (balise != null)
            {
                placeBalise = balise.localPosition;
                balise.gameObject.SetActive(false);
            }
            son = gameObject.AddComponent<AudioSource>();
            son.playOnAwake = false;
            son.spatialBlend = 0f;
            son.volume = 0.5f;
        }

        private void Start()
        {
            if (passant == null) passant = FindAnyObjectByType<PassantDEA>();
            IgnorerLeJoueur();
            if (poignee != null) poignee.Activer(false);
            PlacerPoignee();
        }

        private void OnEnable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged += OnStepChanged;
        }

        private void OnDisable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
        }

        // Retour à l'accueil : tout recommence (le DEA est remis dans sa borne par ObjetReinitialisable)
        private void OnStepChanged(ScenarioStepId step)
        {
            if (step != ScenarioStepId.Welcome) return;
            Porte = false;
            DejaPris = false;
            PoseParLeJoueur = false;
            Disponible = false;
            if (poignee != null) poignee.Activer(false);
            if (cercle != null) cercle.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (dea == null || poignee == null) return;
            ScenarioManager scenario = ScenarioManager.Instance;
            ScenarioStepId etape = scenario != null ? scenario.CurrentStep : ScenarioStepId.Welcome;

            // On peut le prendre tant qu'il n'est pas à côté de la victime, et que le passant ne le porte pas
            bool disponible = etape >= premiereEtape && etape <= ScenarioStepId.Aed
                              && (passant == null || passant.Actuel != PassantDEA.Etat.Revient)
                              && (Porte || !dea.ACoteDeLaVictime);
            if (disponible != Disponible || disponible != poignee.Active)
            {
                Disponible = disponible;
                poignee.Activer(disponible);
            }

            bool tenue = disponible && poignee.Tenue;
            if (tenue && !Porte) Prendre();
            else if (!tenue && Porte) Lacher();

            if (Porte) dea.Porter(poignee.PointTenu + decalage);
            PlacerPoignee();
            MontrerLeCercle(Porte || (DejaPris && disponible));
            MontrerLaBalise(disponible && !Porte && !ModeJeu.EstExamen && (passant == null || passant.Actuel == PassantDEA.Etat.Attente));
        }

        // La balise monte et descend doucement au-dessus de la borne : « le DEA est ici »
        private void MontrerLaBalise(bool visible)
        {
            if (balise == null) return;
            if (balise.gameObject.activeSelf != visible) balise.gameObject.SetActive(visible);
            if (visible) balise.localPosition = placeBalise + Vector3.up * (0.08f * Mathf.Sin(Time.time * 2.5f));
        }

        private void Prendre()
        {
            Porte = true;
            DejaPris = true;
            Bounds forme = dea.Forme;
            decalage = forme.center - poignee.PointTenu;
            // Attrapé un peu loin (rayon de la manette) : le DEA vient pendre sous la main
            if (decalage.magnitude > 0.3f) decalage = Vector3.down * (forme.extents.y + 0.04f);
            Bip(0.5f);
            Debug.Log("[DEA] Le joueur prend le DEA.");
        }

        private void Lacher()
        {
            Porte = false;
            Vector3 centre = dea.Forme.center;
            Vector3 place = cercle != null ? cercle.position : (dea.positionCible != null ? dea.positionCible.position : centre);
            Vector3 ecart = centre - place;
            ecart.y = 0f;
            if (ecart.magnitude <= rayonDepot)
            {
                dea.Apporter();
                PoseParLeJoueur = true;
                Bip(0.8f);
                Debug.Log("[DEA] Le joueur a posé le DEA à côté de la victime.");
            }
            else
            {
                dea.PoserIci(centre);
            }
        }

        // La poignée verte reste sur le dessus du DEA, tournée comme lui
        private void PlacerPoignee()
        {
            if (dea == null || poignee == null || dea.modeleDEA == null) return;
            Bounds forme = dea.Forme;
            Vector3 dessus = forme.center + Vector3.up * (forme.extents.y + 0.03f);
            Quaternion rotation = Quaternion.Euler(0f, dea.modeleDEA.eulerAngles.y, 0f);
            if ((poignee.transform.position - dessus).sqrMagnitude > 0.000001f || Quaternion.Angle(poignee.transform.rotation, rotation) > 0.1f)
                poignee.transform.SetPositionAndRotation(dessus, rotation);
        }

        // Le cercle vert bat doucement à côté de la victime : « pose-le ici »
        private void MontrerLeCercle(bool visible)
        {
            if (cercle == null) return;
            if (cercle.gameObject.activeSelf != visible) cercle.gameObject.SetActive(visible);
            if (visible) cercle.localScale = tailleCercle * (1f + 0.06f * Mathf.Sin(Time.time * 4f));
        }

        // Le joueur traverse le DEA et sa poignée en marchant (sinon il les pousse, ou se bloque en le portant)
        private void IgnorerLeJoueur()
        {
            XROrigin origine = FindAnyObjectByType<XROrigin>();
            CharacterController corps = origine != null ? origine.GetComponent<CharacterController>() : null;
            if (corps == null) return;
            var colliders = new List<Collider>();
            if (dea != null && dea.modeleDEA != null) colliders.AddRange(dea.modeleDEA.GetComponentsInChildren<Collider>(true));
            if (dea != null && dea.piecesDEA != null) colliders.AddRange(dea.piecesDEA.GetComponentsInChildren<Collider>(true));
            if (poignee != null) colliders.AddRange(poignee.GetComponentsInChildren<Collider>(true));
            foreach (Collider c in colliders)
                if (c != null && c != corps) Physics.IgnoreCollision(corps, c, true);
        }

        private void Bip(float volume)
        {
            if (son != null) son.PlayOneShot(SonsSynthetiques.Bip, volume);
        }

        [ContextMenu("Test : poser le DEA à côté de la victime")]
        private void TestPoser()
        {
            DejaPris = true;
            PoseParLeJoueur = true;
            if (dea != null) dea.Apporter();
        }
    }
}
