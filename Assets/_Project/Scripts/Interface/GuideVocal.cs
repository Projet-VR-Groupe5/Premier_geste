using System.Collections;
using PremiersGestes.Scenario;
using UnityEngine;

namespace PremiersGestes.Interface
{
    /// <summary>
    /// Voix qui guide le joueur : à chaque étape du scénario, joue la consigne enregistrée.
    /// - Une nouvelle consigne coupe la précédente (jamais deux voix en même temps).
    /// - Repeter() rejoue la consigne de l'étape en cours (bouton « Répéter la consigne »).
    /// - S'il manque un enregistrement, rien n'est joué : le panneau de consignes reste la référence.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class GuideVocal : MonoBehaviour
    {
        /// <summary>Accès depuis n'importe quel script : GuideVocal.Instance</summary>
        public static GuideVocal Instance { get; private set; }

        [Tooltip("Une voix par étape, dans l'ordre : Accueil, Sécuriser, Vérifier, Alerter, RCR, DEA, Fin.\n" +
                 "Rempli automatiquement par le menu « Premiers Gestes → Installer le guidage dans Main ».")]
        public AudioClip[] voixParEtape = new AudioClip[7];

        [Tooltip("Voix du bilan, à la toute fin (dans l'ambulance) : 08_Bilan. Vide = pas de voix à ce moment-là.")]
        public AudioClip voixBilan;

        [Tooltip("Petite pause avant de parler (en secondes), pour ne pas couper le son du bouton ou de l'action.")]
        [Range(0f, 2f)]
        public float delaiAvantVoix = 0.4f;

        private AudioSource source;
        private Coroutine voix;

        /// <summary>La voix de l'instructeur parle en ce moment (ou va parler, après la petite pause).</summary>
        public bool Parle => voix != null || (source != null && source.isPlaying);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[Guide vocal] Un deuxième GuideVocal a été trouvé : il est ignoré.", this);
                enabled = false;
                return;
            }
            Instance = this;

            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f; // Voix de l'instructeur : entendue « dans les oreilles », pas depuis un point de la scène
        }

        private void OnEnable()
        {
            if (ScenarioManager.Instance != null)
                ScenarioManager.Instance.StepChanged += OnStepChanged;
            // Les voix sont chargées dès le départ : sur le casque, une voix pas encore chargée pouvait rester muette
            if (voixParEtape != null)
                foreach (AudioClip clip in voixParEtape)
                    if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            if (voixBilan != null && voixBilan.loadState == AudioDataLoadState.Unloaded) voixBilan.LoadAudioData();
        }

        private void OnDisable()
        {
            if (ScenarioManager.Instance != null)
                ScenarioManager.Instance.StepChanged -= OnStepChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnStepChanged(ScenarioStepId step)
        {
            JouerEtape(step);
        }

        /// <summary>Rejoue la consigne de l'étape en cours.</summary>
        public void Repeter()
        {
            if (ScenarioManager.Instance != null)
                JouerEtape(ScenarioManager.Instance.CurrentStep);
        }

        /// <summary>La voix du bilan, à la toute fin (le joueur est monté dans l'ambulance).</summary>
        public void JouerBilan()
        {
            if (source == null) return;
            Arreter();
            if (voixBilan != null && isActiveAndEnabled) voix = StartCoroutine(Jouer(voixBilan, ScenarioStepId.End));
        }

        /// <summary>Coupe la voix (par exemple quand le répartiteur du 911 parle).</summary>
        public void Arreter()
        {
            if (voix != null) StopCoroutine(voix);
            voix = null;
            if (source != null) source.Stop();
        }

        private void JouerEtape(ScenarioStepId step)
        {
            if (source == null) return;
            Arreter(); // La nouvelle consigne coupe toujours l'ancienne

            // Mode Examen : pas de consignes vocales pendant les gestes, seulement à l'accueil et à la fin
            if (ModeJeu.EstExamen && NomsEtapes.EstEtapeDeSecours(step)) return;

            int index = (int)step;
            if (voixParEtape == null || index >= voixParEtape.Length || voixParEtape[index] == null)
            {
                Debug.Log($"[Guide vocal] Pas encore d'enregistrement pour l'étape {step}.");
                return;
            }
            if (isActiveAndEnabled) voix = StartCoroutine(Jouer(voixParEtape[index], step));
        }

        // Comme le téléphone (qui marche sur le casque) : la voix est chargée, puis lancée avec Play()
        // (avant : PlayDelayed, qui pouvait rester muet sur le casque avec une voix pas encore chargée)
        private IEnumerator Jouer(AudioClip clip, ScenarioStepId step)
        {
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            float limite = Time.unscaledTime + 3f;
            while (clip.loadState == AudioDataLoadState.Loading && Time.unscaledTime < limite) yield return null;

            // Au lancement de l'appli, le casque affiche encore son écran de chargement : l'accueil attend un peu
            yield return new WaitForSecondsRealtime(Mathf.Max(delaiAvantVoix, 2.5f - Time.realtimeSinceStartup));

            source.clip = clip;
            source.Play();
            Debug.Log($"[Guide vocal] Étape {step} : « {clip.name} » ({clip.length:0.0} s, chargement : {clip.loadState}, joue : {source.isPlaying}).");
            voix = null;
        }
    }
}
