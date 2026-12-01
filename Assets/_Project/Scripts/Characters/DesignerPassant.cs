using PremiersGestes.Scenario;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace PremiersGestes.Characters
{
    /// <summary>
    /// Désigner le passant : le viser avec le rayon de la manette et appuyer (bouton de prise ou gâchette).
    /// Au survol, une petite vibration montre qu'on peut lui parler.
    /// À placer sur le personnage, avec un XR Simple Interactable et un Collider.
    /// Adapté de BystanderDesignation (copie du projet, 23 novembre).
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class DesignerPassant : MonoBehaviour
    {
        public PassantDEA passant;

        private XRSimpleInteractable interactable;

        private void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
        }

        private void OnEnable()
        {
            interactable.hoverEntered.AddListener(OnSurvol);
            interactable.selectEntered.AddListener(OnSelection);
            interactable.activated.AddListener(OnActivation);
        }

        private void OnDisable()
        {
            interactable.hoverEntered.RemoveListener(OnSurvol);
            interactable.selectEntered.RemoveListener(OnSelection);
            interactable.activated.RemoveListener(OnActivation);
        }

        private void OnSurvol(HoverEnterEventArgs args)
        {
            if (passant == null || passant.AEteEnvoye || ScenarioManager.Instance == null) return;
            if (ScenarioManager.Instance.CurrentStep < ScenarioStepId.SecureArea) return;
            // Petite vibration de la manette qui vise : « on peut lui parler »
            if (args.interactorObject is UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor manette)
                manette.SendHapticImpulse(0.2f, 0.04f);
        }

        private void OnSelection(SelectEnterEventArgs args) => Designer();
        private void OnActivation(ActivateEventArgs args) => Designer();

        public void Designer()
        {
            if (passant != null) passant.Envoyer();
        }
    }
}
