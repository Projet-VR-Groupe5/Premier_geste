using System.Collections;
using PremiersGestes.Interactions;
using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using UnityEngine;

namespace PremiersGestes.Characters
{
    /// <summary>
    /// Le passant : il attend près de la victime. Quand le joueur le désigne (rayon + bouton),
    /// il court chercher le DEA dans sa borne (à l'entrée du parc), revient en le portant et le pose à côté de la victime.
    /// Il contourne la victime au lieu de lui marcher dessus (détours calculés par l'installateur).
    /// Si personne ne l'a envoyé, il y va de lui-même au début de l'étape DEA : on continue le massage en attendant.
    /// C'est le geste « envoyer quelqu'un chercher le DEA » de la chaîne de survie.
    /// Adapté de BystanderController (copie du projet, 23 novembre).
    /// </summary>
    public class PassantDEA : MonoBehaviour
    {
        public enum Etat { Attente, VaChercher, Revient, Livre }

        [Tooltip("Le personnage (avec un ProceduralWalker).")]
        public ProceduralWalker personnage;

        [Tooltip("Bulle de dialogue au-dessus de sa tête.")]
        public SousTitres bulle;

        [Tooltip("Ce qui déplace le DEA.")]
        public ApporterDEA dea;

        [Tooltip("Où se trouve le DEA au départ (la « borne »).")]
        public Transform borne;

        [Tooltip("Où le passant s'arrête pour poser le DEA, à côté de la victime.")]
        public Transform pointDepot;

        [Tooltip("Ce qu'il regarde quand il attend (la victime).")]
        public Transform regarde;

        public float pauseALaBorne = 1.2f;

        [Tooltip("Il court chercher le DEA (en m/s) : chaque seconde compte.")]
        public float vitesseCourse = 3f;

        [Tooltip("Détour pour aller à la borne sans passer sur la victime (rempli par l'installateur).")]
        public Vector3[] cheminAller = new Vector3[0];

        [Tooltip("Détour pour revenir de la borne (rempli par l'installateur).")]
        public Vector3[] cheminRetour = new Vector3[0];

        public Etat Actuel { get; private set; } = Etat.Attente;
        public bool AEteEnvoye => Actuel != Etat.Attente;

        private Vector3 positionAttente;
        private Quaternion rotationAttente;
        private Coroutine trajet;
        private bool invitationFaite;

        private void Awake()
        {
            if (personnage != null)
            {
                positionAttente = personnage.transform.position;
                rotationAttente = personnage.transform.rotation;
            }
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
            if (step == ScenarioStepId.Welcome || (step == ScenarioStepId.SecureArea && Actuel != Etat.Attente))
            {
                Reinitialiser();
                return;
            }

            // Au moment d'alerter, en mode Guidé, il propose son aide
            if (step == ScenarioStepId.CallForHelp && Actuel == Etat.Attente && !invitationFaite && !ModeJeu.EstExamen)
            {
                invitationFaite = true;
                if (bulle != null) bulle.Dire("Je peux aider ! Pointez-moi et appuyez pour m'envoyer chercher le DEA.", 8f);
            }

            // Étape DEA : si personne ne l'a envoyé, il y va de lui-même (s'il est déjà en route, il continue)
            if (step == ScenarioStepId.Aed && Actuel == Etat.Attente) Partir("Je cours chercher le DEA ! Continuez le massage.");
        }

        /// <summary>Le joueur désigne le passant.</summary>
        public void Envoyer()
        {
            ScenarioManager scenario = ScenarioManager.Instance;
            if (Actuel != Etat.Attente || personnage == null || borne == null) return;
            if (scenario != null && (scenario.CurrentStep < ScenarioStepId.SecureArea || scenario.CurrentStep >= ScenarioStepId.Aed))
            {
                if (bulle != null) bulle.Dire("Il fait beau aujourd'hui !", 2.5f);
                return;
            }

            Partir("D'accord ! Je cours chercher le DEA à l'entrée du parc.");
        }

        private void Partir(string phrase)
        {
            if (personnage == null || borne == null) return;
            Actuel = Etat.VaChercher;
            if (bulle != null) bulle.Dire(phrase, 3f);
            Debug.Log("[Passant] Part chercher le DEA.");
            personnage.WalkTo(Trajet(cheminAller, borne.position), () => trajet = StartCoroutine(PrendreEtRevenir()), vitesseCourse);
        }

        private IEnumerator PrendreEtRevenir()
        {
            if (personnage != null && borne != null) personnage.FaceTowards(borne.position + borne.forward); // Face à la borne
            yield return new WaitForSeconds(pauseALaBorne);
            Actuel = Etat.Revient;
            // Il revient un peu moins vite : il porte le DEA
            personnage.WalkTo(Trajet(cheminRetour, pointDepot.position), Deposer, vitesseCourse * 0.8f);
            trajet = null;
        }

        private static Vector3[] Trajet(Vector3[] detour, Vector3 arrivee)
        {
            int n = detour != null ? detour.Length : 0;
            var points = new Vector3[n + 1];
            for (int i = 0; i < n; i++) points[i] = detour[i];
            points[n] = arrivee;
            return points;
        }

        private void Update()
        {
            // Pendant le retour, il porte le DEA devant lui
            if (Actuel == Etat.Revient && dea != null && personnage != null)
                dea.Porter(personnage.transform.position + personnage.transform.forward * 0.35f + Vector3.up * 0.85f);
        }

        private void Deposer()
        {
            Actuel = Etat.Livre;
            if (dea != null) dea.Apporter();
            if (regarde != null) personnage.FaceTowards(regarde.position);
            if (bulle != null) bulle.Dire("Voici le DEA ! Je le pose à côté de vous.", 4f);
            Debug.Log("[Passant] DEA livré à côté de la victime.");
        }

        /// <summary>Le DEA est livré tout de suite (étape DEA atteinte sans l'avoir envoyé).</summary>
        public void LivrerMaintenant()
        {
            if (trajet != null) StopCoroutine(trajet);
            trajet = null;
            if (personnage != null && pointDepot != null)
            {
                personnage.PlaceAt(pointDepot.position, pointDepot.rotation);
                if (regarde != null) personnage.FaceTowards(regarde.position);
            }
            Actuel = Etat.Livre;
            if (dea != null) dea.Apporter();
            if (bulle != null) bulle.Dire("Je vous ai apporté le DEA !", 4f);
        }

        /// <summary>Le passant retourne à sa place (le DEA est remis en place par ObjetReinitialisable).</summary>
        public void Reinitialiser()
        {
            if (trajet != null) StopCoroutine(trajet);
            trajet = null;
            if (personnage != null) personnage.PlaceAt(positionAttente, rotationAttente);
            if (bulle != null) bulle.Masquer();
            Actuel = Etat.Attente;
            invitationFaite = false;
        }

        [ContextMenu("Test : envoyer chercher le DEA")]
        private void TestEnvoyer() => Envoyer();
    }
}
