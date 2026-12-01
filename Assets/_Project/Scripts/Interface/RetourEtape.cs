using PremiersGestes.Scenario;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace PremiersGestes.Interface
{
    /// <summary>
    /// Retour immédiat quand une étape est réussie : un petit son de validation
    /// et une vibration des deux manettes. Le joueur sait tout de suite qu'il a bien fait.
    /// </summary>
    public class RetourEtape : MonoBehaviour
    {
        [Range(0f, 1f)]
        public float volume = 0.6f;

        [Range(0f, 1f)]
        public float forceVibration = 0.5f;

        private AudioSource source;
        private HapticImpulsePlayer[] vibreurs;
        private ScenarioStepId? etapePrecedente;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            if (source == null) source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }

        private void Start()
        {
            vibreurs = FindObjectsByType<HapticImpulsePlayer>(FindObjectsInactive.Exclude);
        }

        private void OnEnable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged += OnStepChanged;
        }

        private void OnDisable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
        }

        private void OnStepChanged(ScenarioStepId step)
        {
            bool reussite = etapePrecedente.HasValue && step > etapePrecedente.Value && step != ScenarioStepId.Welcome;
            etapePrecedente = step;
            if (!reussite) return;

            source.PlayOneShot(SonsSynthetiques.Validation, volume);
            if (vibreurs == null) return;
            foreach (HapticImpulsePlayer vibreur in vibreurs)
            {
                if (vibreur != null) vibreur.SendHapticImpulse(forceVibration, 0.12f);
            }
        }
    }
}
