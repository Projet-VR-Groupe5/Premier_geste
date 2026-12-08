using PremiersGestes.Characters;
using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace PremiersGestes.Interactions
{
    /// <summary>
    /// Les gestes avec les vraies mains (manettes posées), pour toutes les étapes :
    /// - Vérifier : toucher l'épaule de la victime avec la main (aussi avec une manette, sans bouton).
    /// - Alerter : pincer le téléphone (pouce + index) pour le sortir de la poche et appeler le 911 ;
    ///   montrer un passant du doigt et pincer pour l'envoyer chercher le DEA.
    /// - Aller chercher le DEA soi-même : pincer sa poignée verte dans la borne, le porter, le lâcher dans le cercle vert (PorterDEA).
    /// - DEA : pincer une électrode orange, la lâcher sur un rond vert ; toucher le bouton rouge pour le choc.
    /// (La RCR avec les vraies mains est gérée par CompteurCompressions.)
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class InteractionsMains : MonoBehaviour
    {
        [Header("Références")]
        public MainsJoueur mains;
        [Tooltip("Le compteur de la RCR : il connaît les manettes (toucher l'épaule ou le bouton avec une manette).")]
        public CompteurCompressions compteur;
        [Tooltip("L'épaule de la victime (étape Vérifier).")]
        public ValiderEtapeInteraction epaule;
        public DeaController dea;
        public TelephonePoche telephone;
        [Tooltip("Caméra du joueur (ses yeux).")]
        public Transform tete;

        [Header("Distances (en mètres)")]
        [Tooltip("Toucher : distance entre le doigt (ou la manette) et l'objet.")]
        public float distanceToucher = 0.06f;
        [Tooltip("Prendre : distance entre le point de pincement et l'objet.")]
        public float distancePrise = 0.12f;
        [Tooltip("Portée du doigt qui montre un passant.")]
        public float porteeDoigt = 20f;

        [Header("Tolérance (en secondes)")]
        [Tooltip("La main peut sortir de la vue du casque ce temps sans lâcher (bras tendu de l'autre côté de la victime).")]
        public float graceSuivi = 0.6f;
        [Tooltip("Les doigts peuvent s'écarter ce temps sans lâcher (le suivi des doigts tremble quand la main est loin).")]
        public float graceOuverture = 0.12f;

        // Ce que tient chaque main (0 = gauche, 1 = droite)
        private readonly Component[] tenus = new Component[2];
        // Depuis quand la main n'est plus suivie / ne pince plus (-1 = tout va bien)
        private readonly float[] perdueDepuis = { -1f, -1f };
        private readonly float[] ouverteDepuis = { -1f, -1f };
        private AudioSource son;

        /// <summary>Ce que tient une main (le téléphone, une électrode) ou null.</summary>
        public Component Tenu(int cote) => tenus[Mathf.Clamp(cote, 0, 1)];

        private readonly bool[] pinceUtilisee = new bool[2];

        /// <summary>
        /// Le pincement en cours a servi à quelque chose (attraper un objet, désigner un passant) :
        /// il ne doit pas aussi téléporter le joueur (TeleportationMains).
        /// </summary>
        public bool PinceUtilisee(int cote) => pinceUtilisee[Mathf.Clamp(cote, 0, 1)];

        private void Awake()
        {
            if (mains == null) mains = FindAnyObjectByType<MainsJoueur>();
            if (tete == null && Camera.main != null) tete = Camera.main.transform;
            son = gameObject.AddComponent<AudioSource>();
            son.playOnAwake = false;
            son.spatialBlend = 0f;
            son.volume = 0.5f;
        }

        private void OnEnable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged += OnStepChanged;
        }

        private void OnDisable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
            for (int i = 0; i < 2; i++) Lacher(i, false);
        }

        // Changement d'étape : les mains ne gardent rien (le téléphone retourne dans la poche),
        // sauf le DEA qu'on porte (l'appel peut se terminer pendant qu'on va le chercher)
        private void OnStepChanged(ScenarioStepId step)
        {
            for (int i = 0; i < 2; i++)
            {
                if (step != ScenarioStepId.Welcome && tenus[i] is Poignee poignee && poignee.garderEntreEtapes && poignee.Active) continue;
                Lacher(i, false);
            }
        }

        private void Update()
        {
            if (ScenarioManager.Instance == null || mains == null) return;
            ScenarioStepId etape = ScenarioManager.Instance.CurrentStep;

            for (int i = 0; i < 2; i++)
            {
                MainsJoueur.EtatMain main = mains.Main(i);
                if (!main.suivie)
                {
                    // La main sort de la vue du casque : l'objet reste où il est un court moment, puis elle le lâche
                    if (tenus[i] != null && Attendu(perdueDepuis, i, graceSuivi)) Lacher(i, true);
                    continue;
                }
                perdueDepuis[i] = -1f;

                Toucher(etape, main.boutIndex);
                Toucher(etape, main.paume);

                if (main.pinceCommence)
                {
                    pinceUtilisee[i] = false;
                    Prendre(i, etape, main);
                    if (tenus[i] != null) pinceUtilisee[i] = true;
                }
                if (tenus[i] != null)
                {
                    if (main.pince)
                    {
                        ouverteDepuis[i] = -1f;
                        Porter(i, main);
                    }
                    else if (Attendu(ouverteDepuis, i, graceOuverture)) Lacher(i, true);
                }
                else ouverteDepuis[i] = -1f;
            }

            // Les manettes aussi peuvent toucher l'épaule ou le bouton (une petite tape suffit)
            if (compteur != null)
            {
                foreach (Transform manette in new[] { compteur.mainGauche, compteur.mainDroite })
                {
                    if (manette != null && manette.gameObject.activeInHierarchy) Toucher(etape, manette.position);
                }
            }
        }

        // Vrai quand la situation dure depuis « duree » secondes (le chrono démarre au premier appel)
        private static bool Attendu(float[] depuis, int cote, float duree)
        {
            if (depuis[cote] < 0f) depuis[cote] = Time.time;
            if (Time.time - depuis[cote] < duree) return false;
            depuis[cote] = -1f;
            return true;
        }

        // --- Toucher ---

        private void Toucher(ScenarioStepId etape, Vector3 point)
        {
            if (etape == ScenarioStepId.CheckVictim && epaule != null && Proche(epaule.transform, point, RayonEpaule()))
            {
                epaule.Valider();
                Retour(0.6f);
            }
            else if (etape == ScenarioStepId.Aed && dea != null && dea.Pret && dea.boutonChoc != null
                     && Proche(dea.boutonChoc.transform, point, distanceToucher))
            {
                dea.Choc();
                Retour(0.9f);
            }
        }

        private float RayonEpaule()
        {
            var zone = epaule.GetComponent<SphereCollider>();
            if (zone == null) return distanceToucher + 0.06f;
            float echelle = Mathf.Max(epaule.transform.lossyScale.x, epaule.transform.lossyScale.y, epaule.transform.lossyScale.z);
            return zone.radius * echelle + 0.02f;
        }

        private static bool Proche(Transform objet, Vector3 point, float distance)
        {
            return objet != null && objet.gameObject.activeInHierarchy && Vector3.Distance(objet.position, point) <= distance;
        }

        // --- Prendre, porter, lâcher ---

        private void Prendre(int cote, ScenarioStepId etape, MainsJoueur.EtatMain main)
        {
            if (tenus[cote] != null) return;
            Vector3 point = main.PointDePince;

            // Le téléphone, à l'étape Alerter
            if (etape == ScenarioStepId.CallForHelp && telephone != null && telephone.Visible && !telephone.EnMain
                && Vector3.Distance(point, telephone.Centre) <= distancePrise + 0.04f)
            {
                tenus[cote] = telephone;
                Porter(cote, main);
                TelephoneAppel appel = telephone.GetComponent<TelephoneAppel>();
                if (appel != null) appel.Decrocher();
                Retour(0.5f);
                return;
            }

            // Une électrode, à l'étape DEA (le DEA doit être à côté de la victime)
            if (etape == ScenarioStepId.Aed && dea != null && dea.PeutServir)
            {
                XRGrabInteractable meilleure = null;
                float plusPres = distancePrise;
                foreach (XRGrabInteractable electrode in dea.Electrodes)
                {
                    if (electrode == null || !electrode.gameObject.activeInHierarchy || EstTenue(electrode)) continue;
                    // Déjà dans une manette : on ne la lui vole pas (mais sur la poitrine, on peut la reprendre)
                    if (electrode.isSelected && dea.EmplacementDe(electrode) == null) continue;
                    float d = Vector3.Distance(point, electrode.transform.position);
                    if (d > plusPres) continue;
                    plusPres = d;
                    meilleure = electrode;
                }
                if (meilleure != null)
                {
                    dea.Tenir(meilleure, true);
                    tenus[cote] = meilleure;
                    Porter(cote, main);
                    Retour(0.5f);
                    return;
                }
            }

            // Une poignée verte : le DEA dans sa borne (de près) ; à la fin, les jambes du patient, puis la barre de la civière
            // (de près, ou montrée du doigt)
            if (Poignee.Actives.Count > 0)
            {
                Poignee poignee = PoigneeProche(point);
                if (poignee == null) poignee = PoigneeMontree(main);
                if (poignee != null)
                {
                    tenus[cote] = poignee;
                    Porter(cote, main);
                    Retour(0.5f);
                    return;
                }
            }

            // Un passant montré du doigt, à l'étape Alerter (ou plus tard s'il n'a pas encore été envoyé)
            if (etape >= ScenarioStepId.CallForHelp && etape <= ScenarioStepId.Aed)
            {
                DesignerPassant passant = PassantMontre(main);
                if (passant != null && passant.passant != null && !passant.passant.AEteEnvoye)
                {
                    passant.Designer();
                    pinceUtilisee[cote] = true;
                    Retour(0.6f);
                }
            }
        }

        private bool EstTenue(Component objet) => tenus[0] == objet || tenus[1] == objet;

        // La poignée verte la plus proche de la main (pincée dessus)
        private Poignee PoigneeProche(Vector3 point)
        {
            Poignee meilleure = null;
            float plusPres = distancePrise + 0.05f;
            foreach (Poignee poignee in Poignee.Actives)
            {
                if (poignee == null) continue;
                float d = Vector3.Distance(point, poignee.PointLePlusProche(point));
                if (d > plusPres) continue;
                plusPres = d;
                meilleure = poignee;
            }
            return meilleure;
        }

        // Une poignée verte montrée du doigt (comme le passant) : on l'attrape de loin, sans se pencher
        private Poignee PoigneeMontree(MainsJoueur.EtatMain main)
        {
            RaycastHit[] touches = Physics.SphereCastAll(main.baseIndex, 0.1f, main.DirectionIndex, Mathf.Min(porteeDoigt, 8f), ~0, QueryTriggerInteraction.Collide);
            Poignee meilleure = null;
            float plusPres = float.MaxValue;
            foreach (RaycastHit touche in touches)
            {
                Poignee poignee = touche.collider.GetComponentInParent<Poignee>();
                if (poignee == null || !poignee.Active || !poignee.prendreDeLoin || touche.distance >= plusPres) continue;
                plusPres = touche.distance;
                meilleure = poignee;
            }
            return meilleure;
        }

        // Le doigt montre-t-il un passant ? Un rayon part de la base de l'index, dans la direction du doigt
        private DesignerPassant PassantMontre(MainsJoueur.EtatMain main)
        {
            Vector3 depart = main.baseIndex;
            Vector3 direction = main.DirectionIndex;
            RaycastHit[] touches = Physics.SphereCastAll(depart, 0.15f, direction, porteeDoigt, ~0, QueryTriggerInteraction.Collide);
            DesignerPassant meilleur = null;
            float plusPres = float.MaxValue;
            foreach (RaycastHit touche in touches)
            {
                DesignerPassant passant = touche.collider.GetComponentInParent<DesignerPassant>();
                if (passant == null || touche.distance >= plusPres) continue;
                plusPres = touche.distance;
                meilleur = passant;
            }
            return meilleur;
        }

        private void Porter(int cote, MainsJoueur.EtatMain main)
        {
            Component tenu = tenus[cote];
            if (tenu == null) return;
            Vector3 point = main.PointDePince;

            if (tenu is TelephonePoche poche)
            {
                Vector3 yeux = tete != null ? tete.position : point + Vector3.back;
                poche.TenirALaMain(point, yeux);
                return;
            }

            if (tenu is Poignee poignee)
            {
                if (!poignee.Active) { tenus[cote] = null; return; } // Éteinte (le patient est posé, la civière arrivée) : la main la lâche
                poignee.TenirALaMain(cote, point);
                return;
            }

            if (tenu is XRGrabInteractable electrode)
            {
                // Une électrode approchée d'un rond vert peut y être attrapée toute seule : elle est alors posée
                if (electrode.isSelected && dea != null && dea.EmplacementDe(electrode) != null)
                {
                    dea.Tenir(electrode, false);
                    tenus[cote] = null;
                    Retour(0.7f);
                    return;
                }
                electrode.transform.position = point;
            }
        }

        private void Lacher(int cote, bool avecRetour)
        {
            Component tenu = tenus[cote];
            tenus[cote] = null;
            if (tenu == null) return;

            if (tenu is TelephonePoche poche)
            {
                poche.LacherDeLaMain();
                return;
            }

            if (tenu is Poignee poignee)
            {
                poignee.LacherDeLaMain(cote);
                return;
            }

            if (tenu is XRGrabInteractable electrode && dea != null)
            {
                dea.Tenir(electrode, false);
                if (electrode.isSelected) return; // Déjà posée sur la poitrine
                XRSocketInteractor emplacement = dea.EmplacementLibre(electrode.transform.position, dea.distancePose);
                if (emplacement != null && dea.Poser(electrode, emplacement))
                {
                    if (avecRetour) Retour(0.7f);
                }
                else
                {
                    dea.RemettreSurLeDEA(electrode); // Lâchée à côté : elle retourne sur le DEA
                }
            }
        }

        private void Retour(float volume)
        {
            if (son != null) son.PlayOneShot(SonsSynthetiques.Bip, volume);
        }
    }
}
