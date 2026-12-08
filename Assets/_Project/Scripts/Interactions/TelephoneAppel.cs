using System.Collections;
using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace PremiersGestes.Interactions
{
    /// <summary>
    /// Étape « Alerter » (CallForHelp) : quand le joueur touche « APPELER LE 911 » sur sa montre (ou prend le téléphone,
    /// s'il est encore dans la poche), le répartiteur du 911 parle, puis l'étape est terminée.
    /// Ce qu'il dit s'affiche en sous-titres et sur l'écran de la montre (RepliqueEnCours).
    /// À placer sur le téléphone (Telephone_VR), avec un XR Grab Interactable, un Rigidbody et un Collider.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class TelephoneAppel : MonoBehaviour
    {
        [Tooltip("Répliques du répartiteur, dans l'ordre (Repartiteur_01 à Repartiteur_04).")]
        public AudioClip[] repliques;

        [Tooltip("Haut-parleur du téléphone. Vide = l'AudioSource de cet objet (ajoutée si besoin).")]
        public AudioSource hautParleur;

        [Tooltip("Pause entre deux répliques (en secondes).")]
        [Range(0f, 3f)]
        public float pauseEntreRepliques = 0.6f;

        [Tooltip("Optionnel : bulle de sous-titres au-dessus du téléphone (le dialogue s'affiche même sans voix enregistrée).")]
        public SousTitres sousTitres;

        [Tooltip("Ce que dit le répartiteur, affiché en sous-titres pendant l'appel.")]
        [TextArea(1, 3)]
        public string[] textesRepliques =
        {
            "9-1-1, quelle est votre urgence ?",
            "Quelle est l'adresse exacte où vous vous trouvez ?",
            "La personne est-elle consciente ? Respire-t-elle normalement ?",
            "Une ambulance est en route. Commencez le massage cardiaque, je reste avec vous."
        };

        [Tooltip("Durée minimale d'affichage d'une réplique (en secondes).")]
        public float dureeMinReplique = 3f;

        private XRGrabInteractable grab;
        private Coroutine appel;
        private bool enAppel;

        /// <summary>Vrai pendant que le répartiteur parle (l'aide automatique attend la fin de l'appel).</summary>
        public bool AppelEnCours => appel != null;

        /// <summary>Ce que dit le répartiteur en ce moment (affiché aussi sur l'écran de la montre).</summary>
        public string RepliqueEnCours { get; private set; } = "";

        /// <summary>Quand l'appel a commencé (Time.time), pour afficher sa durée.</summary>
        public float DebutAppel { get; private set; }

        private void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            if (hautParleur == null) hautParleur = GetComponent<AudioSource>();
            if (hautParleur == null) hautParleur = gameObject.AddComponent<AudioSource>();
            hautParleur.playOnAwake = false;
            hautParleur.spatialBlend = 1f; // Son 3D : la voix vient du téléphone
        }

        private void OnEnable()
        {
            grab.selectEntered.AddListener(OnPris);
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged += OnStepChanged;
        }

        private void OnDisable()
        {
            grab.selectEntered.RemoveListener(OnPris);
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
        }

        private void OnPris(SelectEnterEventArgs args) => Decrocher();

        // Si on change d'étape (ou si on la recommence), l'appel s'arrête
        private void OnStepChanged(ScenarioStepId step) => Raccrocher();

        public void Decrocher()
        {
            if (appel != null || ScenarioManager.Instance == null) return;
            if (ScenarioManager.Instance.CurrentStep != ScenarioStepId.CallForHelp) return;
            appel = StartCoroutine(Appel());
        }

        private IEnumerator Appel()
        {
            if (GuideVocal.Instance != null) GuideVocal.Instance.Arreter(); // Une seule voix à la fois
            enAppel = true;
            DebutAppel = Time.time;
            RepliqueEnCours = "";

            // Une voix par sous-titre (Repartiteur_01, _02…) : chaque phrase s'affiche pendant qu'elle est dite
            int nombreVoix = 0;
            if (repliques != null)
                foreach (AudioClip replique in repliques)
                    if (replique != null) nombreVoix++;
            if (sousTitres != null && textesRepliques != null && nombreVoix > 0 && nombreVoix == textesRepliques.Length && nombreVoix == repliques.Length)
            {
                for (int i = 0; i < repliques.Length; i++)
                {
                    Dire(textesRepliques[i]);
                    hautParleur.clip = repliques[i];
                    hautParleur.Play();
                    yield return new WaitForSeconds(Mathf.Max(repliques[i].length + pauseEntreRepliques, 1.5f));
                }
                Finir();
                yield break;
            }

            // Sinon : une seule voix pour tout l'appel, les sous-titres se partagent sa durée
            float dureeVoix = 0f;
            if (repliques != null)
                foreach (AudioClip replique in repliques)
                    if (replique != null) dureeVoix += replique.length + pauseEntreRepliques;

            float dureeSousTitres = 0f;
            int nombreTextes = textesRepliques != null ? textesRepliques.Length : 0;
            if (sousTitres != null && nombreTextes > 0)
            {
                float parReplique = Mathf.Max(dureeMinReplique, dureeVoix / nombreTextes);
                dureeSousTitres = parReplique * nombreTextes;
                StartCoroutine(AfficherSousTitres(parReplique));
            }

            bool aParle = false;
            if (repliques != null)
            {
                foreach (AudioClip replique in repliques)
                {
                    if (replique == null) continue;
                    hautParleur.clip = replique;
                    hautParleur.Play();
                    aParle = true;
                    yield return new WaitForSeconds(replique.length + pauseEntreRepliques);
                }
            }

            // On attend la fin des sous-titres (ou 1 s s'il n'y a ni voix ni texte)
            float reste = Mathf.Max(dureeSousTitres - dureeVoix, aParle ? 0f : 1f);
            if (reste > 0f) yield return new WaitForSeconds(reste);
            Finir();
        }

        // Fin de l'appel : les sous-titres disparaissent et l'étape Alerter est terminée
        private void Finir()
        {
            enAppel = false;
            RepliqueEnCours = "";
            if (sousTitres != null) sousTitres.Masquer();

            appel = null;
            if (ScenarioManager.Instance != null)
                ScenarioManager.Instance.TryCompleteStep(ScenarioStepId.CallForHelp);
        }

        private IEnumerator AfficherSousTitres(float parReplique)
        {
            foreach (string texte in textesRepliques)
            {
                if (!enAppel) yield break; // Appel interrompu (étape changée ou recommencée)
                Dire(texte);
                yield return new WaitForSeconds(parReplique);
            }
        }

        private void Dire(string texte)
        {
            RepliqueEnCours = texte;
            if (sousTitres != null) sousTitres.Dire(texte);
        }

        private void Raccrocher()
        {
            enAppel = false;
            RepliqueEnCours = "";
            if (appel != null) StopCoroutine(appel);
            appel = null;
            hautParleur.Stop();
            if (sousTitres != null) sousTitres.Masquer();
        }

        [ContextMenu("Test : décrocher")]
        private void TestDecrocher() => Decrocher();
    }
}