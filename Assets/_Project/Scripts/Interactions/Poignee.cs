using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace PremiersGestes.Interactions
{
    /// <summary>
    /// Une poignée à attraper : le DEA dans sa borne (pour le porter jusqu'à la victime, PorterDEA), et à la fin du scénario
    /// les jambes du patient (pour le soulever avec l'ambulancier) ou la barre de la civière (pour la pousser jusqu'à l'ambulance).
    /// - Avec la manette : bouton de saisie, de près ou avec le rayon.
    /// - Avec la vraie main : pincer dessus, ou la montrer du doigt et pincer (InteractionsMains).
    /// Elle brille en vert (et bat doucement) quand c'est elle qu'il faut attraper.
    /// </summary>
    public class Poignee : MonoBehaviour
    {
        /// <summary>Les poignées à attraper en ce moment (utilisé par les vraies mains).</summary>
        public static readonly List<Poignee> Actives = new List<Poignee>();

        [Tooltip("Pour la manette : bouton de saisie, de près ou avec le rayon.")]
        public XRSimpleInteractable interactable;

        [Tooltip("La zone où on l'attrape (main ou manette).")]
        public Collider zone;

        [Tooltip("Ce qui brille en vert quand il faut l'attraper.")]
        public Transform lueur;

        [Tooltip("Vrai : on peut l'attraper de loin (rayon de la manette, doigt pointé). Faux : il faut aller jusqu'à elle (le DEA dans sa borne).")]
        public bool prendreDeLoin = true;

        [Tooltip("Vrai : la main la garde quand l'étape change (le DEA qu'on porte pendant qu'on fait autre chose).")]
        public bool garderEntreEtapes;

        [Tooltip("Sans prise de loin : distance maximum (en mètres) entre la manette et la poignée pour l'attraper.")]
        public float distancePriseManette = 0.5f;

        /// <summary>C'est à elle qu'il faut toucher (elle brille).</summary>
        public bool Active { get; private set; }

        /// <summary>Le joueur la tient (main ou manette).</summary>
        public bool Tenue => Active && (mainsQuiTiennent != 0 || (interactable != null && interactable.isSelected));

        /// <summary>Où est la main (ou la manette) qui la tient.</summary>
        public Vector3 PointTenu { get; private set; }

        /// <summary>Nombre de fois où elle a été attrapée.</summary>
        public int Prises { get; private set; }

        private int mainsQuiTiennent; // 1 = main gauche, 2 = main droite
        private Vector3 tailleLueur = Vector3.one;
        private bool tenueAvant;
        private bool initialisee;

        private void Awake()
        {
            Initialiser();
            if (!Active) Activer(false);
        }

        private void Initialiser()
        {
            if (initialisee) return;
            initialisee = true;
            if (lueur != null) tailleLueur = lueur.localScale;
        }

        private void OnDisable()
        {
            Actives.Remove(this);
            mainsQuiTiennent = 0;
        }

        private void OnEnable()
        {
            if (Active && !Actives.Contains(this)) Actives.Add(this);
        }

        /// <summary>Allume (ou éteint) la poignée. Éteinte, elle est lâchée tout de suite (main et manette).</summary>
        public void Activer(bool active)
        {
            Initialiser();
            Active = active;
            mainsQuiTiennent = 0;
            tenueAvant = false;
            if (active && isActiveAndEnabled) { if (!Actives.Contains(this)) Actives.Add(this); }
            else Actives.Remove(this);
            if (lueur != null)
            {
                lueur.localScale = tailleLueur;
                lueur.gameObject.SetActive(active);
            }
            if (zone != null) zone.enabled = active;
            if (interactable != null) interactable.enabled = active; // Désactivée : la manette la lâche
        }

        /// <summary>La vraie main la tient (pincée).</summary>
        public void TenirALaMain(int cote, Vector3 point)
        {
            if (!Active) return;
            mainsQuiTiennent |= 1 << Mathf.Clamp(cote, 0, 1);
            PointTenu = point;
        }

        public void LacherDeLaMain(int cote)
        {
            mainsQuiTiennent &= ~(1 << Mathf.Clamp(cote, 0, 1));
        }

        /// <summary>Le point de la poignée le plus proche (pour savoir si la main est dessus).</summary>
        public Vector3 PointLePlusProche(Vector3 point)
        {
            if (zone != null && zone.enabled) return zone.ClosestPoint(point);
            return transform.position;
        }

        private void Update()
        {
            if (!Active) return;
            if (interactable != null && interactable.isSelected && interactable.interactorsSelecting.Count > 0)
            {
                Vector3 manette = interactable.interactorsSelecting[0].transform.position;
                // Attrapée de loin avec le rayon alors qu'il faut aller jusqu'à elle : la manette la lâche
                if (!prendreDeLoin && !tenueAvant && mainsQuiTiennent == 0
                    && Vector3.Distance(manette, PointLePlusProche(manette)) > distancePriseManette && interactable.interactionManager != null)
                {
                    interactable.interactionManager.CancelInteractableSelection((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)interactable);
                    return;
                }
                PointTenu = manette;
            }

            bool tenue = Tenue;
            if (tenue && !tenueAvant) Prises++;
            tenueAvant = tenue;

            if (lueur != null)
            {
                // Elle bat doucement tant qu'on ne la tient pas
                float battement = tenue ? 1.08f : 1f + 0.1f * Mathf.Sin(Time.time * 5f);
                lueur.localScale = tailleLueur * battement;
            }
        }
    }
}
