using System.Collections.Generic;
using PremiersGestes.Scenario;
using UnityEngine;

namespace PremiersGestes.Interface
{
    /// <summary>
    /// Place un objet (ex. le panneau de consignes) là où se passe l'action : à l'accueil, à sa place dans la scène
    /// (ou caché) ; à partir de l'étape Sécuriser, près de l'accident, sur le côté.
    /// Il ne reste ni loin du joueur, ni en travers de son regard.
    /// </summary>
    public class DeplacerSelonEtape : MonoBehaviour
    {
        [Tooltip("Où se trouve l'objet pendant le scénario (à partir de Sécuriser). Vide = il ne bouge pas.")]
        public Transform placeScenario;

        [Tooltip("Sa place pendant l'étape Sécuriser seulement (le joueur regarde l'accident depuis le parc). Vide = placeScenario.")]
        public Transform placeSecuriser;

        [Tooltip("Caché à l'accueil (le panneau d'entraînement dit déjà quoi faire) : rien devant le joueur au départ.")]
        public bool cacherALAccueil;

        private Pose accueil;
        private readonly List<GameObject> enfants = new List<GameObject>();

        private void Awake()
        {
            accueil = new Pose(transform.position, transform.rotation);
            // On cache ses enfants (le support, le texte) : lui reste actif pour entendre les changements d'étape
            foreach (Transform enfant in transform)
                if (enfant.gameObject.activeSelf) enfants.Add(enfant.gameObject);
        }

        private void OnEnable()
        {
            if (ScenarioManager.Instance == null) return;
            ScenarioManager.Instance.StepChanged += OnStepChanged;
            OnStepChanged(ScenarioManager.Instance.CurrentStep);
        }

        private void OnDisable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
        }

        private void OnStepChanged(ScenarioStepId step)
        {
            bool aLAccueil = step == ScenarioStepId.Welcome;
            Transform place = step == ScenarioStepId.SecureArea && placeSecuriser != null ? placeSecuriser : placeScenario;
            if (aLAccueil || place == null) transform.SetPositionAndRotation(accueil.position, accueil.rotation);
            else transform.SetPositionAndRotation(place.position, place.rotation);

            bool visible = !(aLAccueil && cacherALAccueil);
            foreach (GameObject enfant in enfants)
                if (enfant != null && enfant.activeSelf != visible) enfant.SetActive(visible);
        }
    }
}
