using System.Collections;
using System.Collections.Generic;
using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace PremiersGestes.Interactions
{
    /// <summary>
    /// Étape « DEA » (Aed) : le joueur pose les 2 électrodes sur la poitrine, le DEA analyse,
    /// puis le joueur appuie sur le bouton « Choc ». L'étape est alors terminée.
    /// À placer sur le DEA. Les électrodes sont des XR Grab Interactable ; leurs emplacements sur la poitrine
    /// sont des XR Socket Interactor.
    /// - On prend une électrode avec le bouton de prise de la manette, ou en pinçant avec une vraie main (InteractionsMains).
    /// - En mode Guidé, les électrodes encore sur le DEA « respirent » (grossissent un peu, puis reviennent) : on voit quoi prendre.
    /// - L'écran du DEA dit quoi faire à chaque moment, comme un vrai appareil.
    /// </summary>
    public class DeaController : MonoBehaviour
    {
        [Tooltip("Les 2 emplacements des électrodes sur la poitrine (XR Socket Interactor) : sous la clavicule droite, et côté gauche sous l'aisselle.")]
        public XRSocketInteractor[] emplacements;

        [Tooltip("Le bouton « Choc » du DEA (XR Simple Interactable). On peut aussi appeler Choc() depuis un bouton d'interface.")]
        public XRBaseInteractable boutonChoc;

        [Tooltip("Optionnel : voyant allumé quand le DEA est prêt pour le choc.")]
        public GameObject voyantPret;

        [Tooltip("Haut-parleur du DEA (AudioSource, son 3D).")]
        public AudioSource hautParleur;
        [Tooltip("« Analyse en cours. Ne touchez pas le patient. »")]
        public AudioClip annonceAnalyse;
        [Tooltip("« Choc conseillé. Écartez-vous et appuyez sur le bouton. »")]
        public AudioClip annonceChoc;

        [Tooltip("Durée de l'analyse (en secondes).")]
        public float dureeAnalyse = 3f;

        [Tooltip("Optionnel : petit écran du DEA qui affiche ses instructions, comme un vrai appareil.")]
        public TMP_Text ecran;

        [Tooltip("En mode Guidé, les électrodes à prendre grossissent et rapetissent doucement (0 = pas d'effet).")]
        [Range(0f, 0.4f)]
        public float pulsation = 0.15f;

        [Tooltip("Une électrode lâchée à moins de cette distance (en mètres) d'un rond vert libre va dessus (main ou manette).")]
        public float distancePose = 0.3f;

        [Tooltip("Le rond vert visé grossit quand l'électrode tenue est assez près : on sait qu'on peut lâcher.")]
        public float grossissementCible = 1.8f;

        [Tooltip("Ce qui déplace le DEA : les électrodes ne se prennent que quand il est posé à côté de la victime.")]
        public ApporterDEA apporter;

        /// <summary>Le rond vert où ira l'électrode tenue si on la lâche maintenant (ou null).</summary>
        public XRSocketInteractor Cible { get; private set; }

        /// <summary>
        /// Le DEA est posé à côté de la victime : on peut prendre ses électrodes.
        /// (Encore dans sa borne, ou porté par le joueur : non, il faut d'abord l'apporter.)
        /// </summary>
        public bool PeutServir => apporter == null || apporter.ACoteDeLaVictime;

        private bool peutServirAvant = true;

        private bool pret;
        private Coroutine analyse;
        private int dernierNombrePosees = -1;

        // Les électrodes et leur place sur le DEA (pour les y remettre quand on les lâche ailleurs)
        private XRGrabInteractable[] electrodes;
        private readonly Dictionary<XRGrabInteractable, Pose> placesSurDEA = new Dictionary<XRGrabInteractable, Pose>();
        private readonly Dictionary<XRGrabInteractable, Vector3> taillesNormales = new Dictionary<XRGrabInteractable, Vector3>();
        private readonly HashSet<XRGrabInteractable> tenues = new HashSet<XRGrabInteractable>();
        // Le rond vert de chaque emplacement et sa taille normale (pour le faire grossir quand il est visé)
        private readonly Dictionary<XRSocketInteractor, (Transform rond, Vector3 taille)> ronds = new Dictionary<XRSocketInteractor, (Transform, Vector3)>();

        /// <summary>Les électrodes à poser (objets « Electrode… » du DEA).</summary>
        public XRGrabInteractable[] Electrodes
        {
            get
            {
                if (electrodes == null) ChercherElectrodes();
                return electrodes;
            }
        }

        /// <summary>Nombre d'électrodes posées sur la poitrine (0, 1 ou 2).</summary>
        public int ElectrodesPosees
        {
            get
            {
                int n = 0;
                if (emplacements != null)
                    foreach (XRSocketInteractor emplacement in emplacements)
                        if (emplacement != null && emplacement.hasSelection) n++;
                return n;
            }
        }

        /// <summary>Le DEA analyse le cœur (ne pas toucher la victime).</summary>
        public bool EnAnalyse => analyse != null;

        /// <summary>L'analyse est finie : il attend l'appui sur le bouton rouge.</summary>
        public bool Pret => pret;

        private void Awake()
        {
            if (apporter == null) apporter = FindAnyObjectByType<ApporterDEA>();
            ChercherElectrodes();
            if (emplacements == null) return;
            foreach (XRSocketInteractor emplacement in emplacements)
            {
                Transform rond = emplacement != null ? emplacement.transform.Find("Repere") : null;
                if (rond != null) ronds[emplacement] = (rond, rond.localScale);
            }
        }

        private void ChercherElectrodes()
        {
            var liste = new List<XRGrabInteractable>();
            foreach (XRGrabInteractable grab in GetComponentsInChildren<XRGrabInteractable>(true))
            {
                if (!grab.name.StartsWith("Electrode")) continue;
                liste.Add(grab);
                placesSurDEA[grab] = new Pose(grab.transform.localPosition, grab.transform.localRotation);
                taillesNormales[grab] = grab.transform.localScale;
            }
            electrodes = liste.ToArray();
        }

        private void OnEnable()
        {
            if (boutonChoc != null) boutonChoc.selectEntered.AddListener(OnBoutonChoc);
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged += OnStepChanged;
            foreach (XRGrabInteractable electrode in Electrodes)
                if (electrode != null) electrode.selectExited.AddListener(OnElectrodeLachee);
        }

        private void OnDisable()
        {
            if (boutonChoc != null) boutonChoc.selectEntered.RemoveListener(OnBoutonChoc);
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
            foreach (XRGrabInteractable electrode in Electrodes)
                if (electrode != null) electrode.selectExited.RemoveListener(OnElectrodeLachee);
            Viser(null);
        }

        // Une manette lâche une électrode : comme avec la main, elle va sur le rond vert libre proche, sinon elle retourne sur le DEA
        private void OnElectrodeLachee(SelectExitEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor) return; // Retirée d'un rond vert : rien à faire
            if (args.interactableObject is XRGrabInteractable electrode && isActiveAndEnabled)
                StartCoroutine(ApresLacher(electrode));
        }

        private IEnumerator ApresLacher(XRGrabInteractable electrode)
        {
            // Deux images : le rond vert sous l'électrode a le temps de la prendre lui-même
            yield return null;
            yield return null;
            if (electrode == null || electrode.isSelected || tenues.Contains(electrode)) yield break;
            if (ScenarioManager.Instance == null || ScenarioManager.Instance.CurrentStep != ScenarioStepId.Aed) yield break;
            XRSocketInteractor emplacement = EmplacementLibre(electrode.transform.position, distancePose);
            if (emplacement == null || !Poser(electrode, emplacement)) RemettreSurLeDEA(electrode);
        }

        // Le rond vert visé grossit pendant qu'on tient une électrode assez près : « lâche ici »
        private void LateUpdate()
        {
            XRSocketInteractor cible = null;
            if (electrodes != null && ScenarioManager.Instance != null && ScenarioManager.Instance.CurrentStep == ScenarioStepId.Aed)
            {
                float plusPres = float.MaxValue;
                foreach (XRGrabInteractable electrode in electrodes)
                {
                    if (electrode == null || !EstPortee(electrode)) continue;
                    XRSocketInteractor emplacement = EmplacementLibre(electrode.transform.position, distancePose);
                    if (emplacement == null) continue;
                    float d = Vector3.Distance(electrode.transform.position, emplacement.transform.position);
                    if (d >= plusPres) continue;
                    plusPres = d;
                    cible = emplacement;
                }
            }
            Viser(cible);
        }

        // Tenue par une vraie main, ou par une manette (mais pas posée sur la poitrine)
        private bool EstPortee(XRGrabInteractable electrode)
        {
            return tenues.Contains(electrode) || (electrode.isSelected && EmplacementDe(electrode) == null);
        }

        private void Viser(XRSocketInteractor cible)
        {
            if (Cible != null && Cible != cible && ronds.TryGetValue(Cible, out var ancien) && ancien.rond != null)
                ancien.rond.localScale = ancien.taille;
            Cible = cible;
            if (Cible != null && ronds.TryGetValue(Cible, out var rond) && rond.rond != null)
                rond.rond.localScale = rond.taille * grossissementCible;
        }

        private void Start() => Reinitialiser();

        private void OnStepChanged(ScenarioStepId step)
        {
            tenues.Clear();
            Reinitialiser();
        }

        private void Update()
        {
            bool etapeDEA = ScenarioManager.Instance != null && ScenarioManager.Instance.CurrentStep == ScenarioStepId.Aed;
            bool peutServir = PeutServir;
            if (peutServir != peutServirAvant)
            {
                peutServirAvant = peutServir;
                dernierNombrePosees = -1; // L'écran se remet à jour
            }
            // Loin de la victime (dans sa borne, porté) : on ne peut pas prendre ses électrodes, ni avec la main ni avec la manette.
            // Vérifié à chaque image : une électrode encore sur la poitrine quand le DEA est rangé (retour à l'accueil) est lâchée plus tard.
            foreach (XRGrabInteractable electrode in Electrodes)
                if (electrode != null && !electrode.isSelected && electrode.enabled != peutServir) electrode.enabled = peutServir;
            Pulser(etapeDEA && peutServir && !ModeJeu.EstExamen && !pret && analyse == null);
            if (!etapeDEA) return;
            if (!peutServir)
            {
                if (dernierNombrePosees != -2) Ecrire("Apporte-moi à côté\nde la victime\n(cercle vert)");
                dernierNombrePosees = -2;
                return;
            }

            // Test sans casque : F10 = poser les 2 électrodes, puis (analyse finie) donner le choc
            if (Keyboard.current != null && Keyboard.current.f10Key.wasPressedThisFrame)
            {
                if (pret) Choc();
                else PoserLesElectrodes();
            }

            int posees = ElectrodesPosees;
            bool electrodesPosees = emplacements != null && emplacements.Length > 0 && posees == emplacements.Length;
            if (electrodesPosees && !pret && analyse == null)
                analyse = StartCoroutine(Analyser());
            else if (!electrodesPosees && (pret || analyse != null))
                Reinitialiser(); // Une électrode a été retirée : on recommence l'analyse
            else if (!electrodesPosees && posees != dernierNombrePosees)
                Ecrire(posees == 0 ? "DEA allumé\nPrends une électrode orange\net pose-la sur un rond vert"
                                   : "Pose la 2e électrode\nsur l'autre rond vert");
            dernierNombrePosees = posees;
        }

        // Les électrodes encore sur le DEA grossissent et rapetissent doucement : « prends-moi »
        private void Pulser(bool actif)
        {
            if (electrodes == null) return;
            float facteur = 1f + pulsation * (0.5f + 0.5f * Mathf.Sin(Time.time * 6f));
            foreach (XRGrabInteractable electrode in electrodes)
            {
                if (electrode == null || !taillesNormales.TryGetValue(electrode, out Vector3 normale)) continue;
                bool surLeDEA = actif && !electrode.isSelected && !tenues.Contains(electrode) && EstSurLeDEA(electrode);
                electrode.transform.localScale = surLeDEA ? normale * facteur : normale;
            }
        }

        private bool EstSurLeDEA(XRGrabInteractable electrode)
        {
            return placesSurDEA.TryGetValue(electrode, out Pose place)
                   && electrode.transform.parent == transform
                   && (electrode.transform.localPosition - place.position).sqrMagnitude < 0.02f * 0.02f;
        }

        /// <summary>
        /// Pose chaque électrode libre sur un emplacement vide, comme si le joueur l'y avait lâchée
        /// (touche F10, pour tester dans Unity sans casque).
        /// </summary>
        public void PoserLesElectrodes()
        {
            if (emplacements == null) return;
            foreach (XRSocketInteractor emplacement in emplacements)
            {
                if (emplacement == null || emplacement.hasSelection || emplacement.interactionManager == null) continue;
                foreach (XRGrabInteractable electrode in Electrodes)
                {
                    if (electrode == null || electrode.isSelected) continue;
                    Poser(electrode, emplacement);
                    break;
                }
            }
        }

        /// <summary>Pose une électrode sur un emplacement de la poitrine (elle s'y accroche, comme lâchée dessus).</summary>
        public bool Poser(XRGrabInteractable electrode, XRSocketInteractor emplacement)
        {
            if (electrode == null || emplacement == null || emplacement.hasSelection || emplacement.interactionManager == null) return false;
            tenues.Remove(electrode);
            if (taillesNormales.TryGetValue(electrode, out Vector3 normale)) electrode.transform.localScale = normale;
            emplacement.interactionManager.SelectEnter((IXRSelectInteractor)emplacement, (IXRSelectInteractable)electrode);
            return emplacement.hasSelection;
        }

        /// <summary>L'emplacement libre le plus proche d'un point, à moins de « distanceMax » mètres (ou null).</summary>
        public XRSocketInteractor EmplacementLibre(Vector3 point, float distanceMax)
        {
            XRSocketInteractor meilleur = null;
            float plusPres = distanceMax;
            if (emplacements == null) return null;
            foreach (XRSocketInteractor emplacement in emplacements)
            {
                if (emplacement == null || emplacement.hasSelection) continue;
                float d = Vector3.Distance(point, emplacement.transform.position);
                if (d > plusPres) continue;
                plusPres = d;
                meilleur = emplacement;
            }
            return meilleur;
        }

        /// <summary>L'emplacement de la poitrine qui tient cette électrode (ou null).</summary>
        public XRSocketInteractor EmplacementDe(XRGrabInteractable electrode)
        {
            if (emplacements == null || electrode == null) return null;
            foreach (XRSocketInteractor emplacement in emplacements)
            {
                if (emplacement != null && emplacement.hasSelection && emplacement.IsSelecting((IXRSelectInteractable)electrode))
                    return emplacement;
            }
            return null;
        }

        /// <summary>Une vraie main tient (ou lâche) cette électrode : elle ne « respire » plus pendant ce temps.</summary>
        public void Tenir(XRGrabInteractable electrode, bool tenue)
        {
            if (electrode == null) return;
            if (tenue)
            {
                tenues.Add(electrode);
                XRSocketInteractor emplacement = EmplacementDe(electrode);
                if (emplacement != null && emplacement.interactionManager != null)
                    emplacement.interactionManager.SelectExit((IXRSelectInteractor)emplacement, (IXRSelectInteractable)electrode);
                if (taillesNormales.TryGetValue(electrode, out Vector3 normale)) electrode.transform.localScale = normale;
            }
            else
            {
                tenues.Remove(electrode);
            }
        }

        /// <summary>Remet une électrode à sa place sur le DEA (lâchée à côté de la poitrine).</summary>
        public void RemettreSurLeDEA(XRGrabInteractable electrode)
        {
            if (electrode == null || !placesSurDEA.TryGetValue(electrode, out Pose place)) return;
            tenues.Remove(electrode);
            if (electrode.transform.parent != transform) electrode.transform.SetParent(transform, true);
            electrode.transform.localPosition = place.position;
            electrode.transform.localRotation = place.rotation;
            if (taillesNormales.TryGetValue(electrode, out Vector3 normale)) electrode.transform.localScale = normale;
        }

        private IEnumerator Analyser()
        {
            Ecrire("Analyse en cours…\nNe touchez pas la victime");
            Annoncer(annonceAnalyse);
            yield return new WaitForSeconds(dureeAnalyse);
            analyse = null;
            pret = true;
            if (voyantPret != null) voyantPret.SetActive(true);
            Ecrire("Choc conseillé\nÉcartez-vous et appuyez\nsur le bouton rouge");
            Annoncer(annonceChoc);
        }

        private void Ecrire(string message)
        {
            if (ecran != null) ecran.text = message;
        }

        private void OnBoutonChoc(SelectEnterEventArgs args) => Choc();

        /// <summary>Bouton « Choc » : seulement quand le DEA est prêt.</summary>
        public void Choc()
        {
            if (!pret || ScenarioManager.Instance == null || ScenarioManager.Instance.CurrentStep != ScenarioStepId.Aed)
            {
                Debug.Log("[DEA] Pas encore prêt : pose les 2 électrodes et attends la fin de l'analyse.");
                return;
            }
            Debug.Log("[DEA] Choc délivré.");
            ScenarioManager.Instance.TryCompleteStep(ScenarioStepId.Aed);
        }

        private void Annoncer(AudioClip annonce)
        {
            if (hautParleur == null) return;
            hautParleur.Stop();
            if (annonce == null)
            {
                hautParleur.PlayOneShot(SonsSynthetiques.BipAigu); // Pas d'enregistrement : un bip, comme un vrai DEA
                return;
            }
            hautParleur.clip = annonce;
            hautParleur.Play();
        }

        private void Reinitialiser()
        {
            if (analyse != null) StopCoroutine(analyse);
            analyse = null;
            pret = false;
            dernierNombrePosees = -1;
            if (voyantPret != null) voyantPret.SetActive(false);
            if (hautParleur != null) hautParleur.Stop();

            ScenarioStepId etape = ScenarioManager.Instance != null ? ScenarioManager.Instance.CurrentStep : ScenarioStepId.Welcome;
            Ecrire(etape == ScenarioStepId.Aed && !PeutServir ? "Apporte-moi à côté\nde la victime\n(cercle vert)"
                 : etape == ScenarioStepId.Aed ? "DEA allumé\nPrends une électrode orange\net pose-la sur un rond vert"
                 : etape == ScenarioStepId.End ? "Choc délivré\nLes secours arrivent"
                 : "");
        }

        [ContextMenu("Test : électrodes posées et analyse terminée")]
        private void TestPret()
        {
            Reinitialiser();
            pret = true;
            if (voyantPret != null) voyantPret.SetActive(true);
        }

        [ContextMenu("Test : choc")]
        private void TestChoc() => Choc();
    }
}
