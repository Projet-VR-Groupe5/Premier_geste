using PremiersGestes.Scenario;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace PremiersGestes.Interactions
{
    /// <summary>
    /// Remet l'objet à sa place de départ : au retour à l'accueil, et au début de son étape
    /// (y compris quand on la recommence). Indispensable pour enchaîner les joueurs pendant une démo.
    /// Exemples : le téléphone (étape Alerter), les électrodes (étape DEA).
    /// </summary>
    public class ObjetReinitialisable : MonoBehaviour
    {
        [Tooltip("L'objet revient aussi à sa place au début de cette étape. « Welcome » = seulement au retour à l'accueil.")]
        public ScenarioStepId etapeLiee = ScenarioStepId.Welcome;

        private Transform parentDepart;
        private Vector3 positionDepart;
        private Quaternion rotationDepart;

        private void Awake()
        {
            parentDepart = transform.parent;
            positionDepart = transform.localPosition;
            rotationDepart = transform.localRotation;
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
            if (step == ScenarioStepId.Welcome || step == etapeLiee) Remettre();
        }

        /// <summary>Lâche l'objet s'il est tenu (main ou emplacement), puis le remet à sa place.</summary>
        public void Remettre()
        {
            var interactable = GetComponent<XRBaseInteractable>();
            if (interactable != null && interactable.isSelected && interactable.interactionManager != null)
                interactable.interactionManager.CancelInteractableSelection((IXRSelectInteractable)interactable);

            if (transform.parent != parentDepart) transform.SetParent(parentDepart, false);
            transform.localPosition = positionDepart;
            transform.localRotation = rotationDepart;

            var corps = GetComponent<Rigidbody>();
            if (corps != null && !corps.isKinematic)
            {
                corps.linearVelocity = Vector3.zero;
                corps.angularVelocity = Vector3.zero;
            }
        }
    }
}
