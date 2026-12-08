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
    /// Si personne ne l'a envoyé, à l'étape DEA il laisse d'abord au joueur le temps d'y aller lui-même (« Le DEA est dans
    /// la borne verte : allez-y, ou je cours le chercher ! »), puis il y va (sauf si le joueur est en route vers la borne) :
    /// le choix reste au joueur, sans bloquer le scénario.
    /// Le joueur peut aussi aller chercher le DEA lui-même (PorterDEA) : le passant n'y va pas, ou fait demi-tour.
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

        [Tooltip("Le joueur peut aussi aller chercher le DEA lui-même : s'il l'a pris, le passant n'y va pas (ou fait demi-tour).")]
        public PorterDEA porteur;

        [Tooltip("À l'étape DEA, si personne n'est allé le chercher : le temps laissé au joueur pour y aller lui-même (s), avant que le passant y coure.")]
        public float attenteAvantDeCourir = 6f;

        [Tooltip("Si le joueur est à moins de cette distance de la borne (il y va), le passant le laisse faire (m).")]
        public float distanceJoueurBorne = 6f;

        [Tooltip("Attente maximale à l'étape DEA, même si le joueur traîne près de la borne sans prendre le DEA (s).")]
        public float attenteMax = 25f;

        [Tooltip("Après avoir posé le DEA, il s'écarte de cette distance (vidéo du 7 décembre : la caméra du joueur penché entrait dans sa jambe).")]
        public float reculApresDepot = 1.2f;

        [Tooltip("Plus près que cette distance de la tête du joueur, il s'écarte (en mètres, à l'horizontale).")]
        public float distanceTeteJoueur = 0.5f;

        /// <summary>Vrai quand il s'est écarté après avoir posé le DEA.</summary>
        public bool ARecule { get; private set; }

        /// <summary>Où il va (ou est allé) en s'écartant.</summary>
        public Vector3 PlaceEcartee { get; private set; }

        /// <summary>À l'étape DEA : il laisse au joueur le temps d'aller chercher le DEA lui-même.</summary>
        public bool LaisseLeChoix => attente != null;

        public Etat Actuel { get; private set; } = Etat.Attente;
        public bool AEteEnvoye => Actuel != Etat.Attente;

        // Le joueur a déjà pris le DEA dans sa borne
        private bool JoueurLAPris => porteur != null && porteur.DejaPris;

        private Vector3 positionAttente;
        private Quaternion rotationAttente;
        private Coroutine trajet, attente;
        private bool invitationFaite;
        private float prochainEcart;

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
                if (bulle != null) bulle.Dire("Je peux aider ! Pointez-moi et appuyez pour m'envoyer chercher le DEA, ou allez-y vous-même.", 8f);
            }

            // Étape DEA : si personne n'est allé le chercher, il laisse d'abord le choix au joueur, puis il y va de lui-même
            // (s'il est déjà en route, il continue)
            if (step == ScenarioStepId.Aed && Actuel == Etat.Attente && !JoueurLAPris && attente == null)
                attente = StartCoroutine(LaisserLeChoix());
        }

        private IEnumerator LaisserLeChoix()
        {
            if (bulle != null)
                bulle.Dire(ModeJeu.EstExamen ? "Il faut un DEA ! Qui va le chercher ?"
                                             : "Le DEA est dans la borne verte, à l'entrée du parc. Allez-y, ou je cours le chercher !", attenteAvantDeCourir);
            float debut = Time.time, fin = Time.time + attenteAvantDeCourir;
            while (Actuel == Etat.Attente && !JoueurLAPris)
            {
                // Le joueur va vers la borne : il le laisse faire (sans attendre plus de « attenteMax »)
                if (JoueurPresDeLaBorne()) fin = Mathf.Max(fin, Time.time + 2f);
                if (Time.time >= fin || Time.time - debut >= attenteMax) break;
                yield return null;
            }
            attente = null;
            if (Actuel == Etat.Attente && !JoueurLAPris) Partir("Je cours chercher le DEA ! Continuez le massage.");
        }

        private bool JoueurPresDeLaBorne()
        {
            Camera cam = Camera.main;
            if (cam == null || borne == null) return false;
            Vector3 ecart = cam.transform.position - borne.position;
            ecart.y = 0f;
            return ecart.magnitude < distanceJoueurBorne;
        }

        /// <summary>Le joueur désigne le passant.</summary>
        public void Envoyer()
        {
            ScenarioManager scenario = ScenarioManager.Instance;
            if (Actuel != Etat.Attente || personnage == null || borne == null) return;
            if (scenario != null && (scenario.CurrentStep < ScenarioStepId.SecureArea || scenario.CurrentStep > ScenarioStepId.Aed))
            {
                if (bulle != null) bulle.Dire("Il fait beau aujourd'hui !", 2.5f);
                return;
            }
            if (JoueurLAPris)
            {
                if (bulle != null) bulle.Dire("Vous avez déjà le DEA !", 2.5f);
                return;
            }

            Partir("D'accord ! Je cours chercher le DEA à l'entrée du parc.");
        }

        private void Partir(string phrase)
        {
            if (personnage == null || borne == null) return;
            if (attente != null) StopCoroutine(attente);
            attente = null;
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

            // Le joueur a pris le DEA avant lui : il fait demi-tour
            if (Actuel == Etat.VaChercher && JoueurLAPris) Renoncer();

            // Il ne reste jamais collé à la tête du joueur (vidéo du 7 décembre, 63 s et 129 s)
            if ((Actuel == Etat.Livre || Actuel == Etat.Attente) && personnage != null && !personnage.IsWalking && Time.time >= prochainEcart)
            {
                prochainEcart = Time.time + 0.5f;
                if (TropPresDeLaTete()) Reculer(0.8f);
            }
        }

        /// <summary>Vrai quand la tête du joueur est à moins de <see cref="distanceTeteJoueur"/> de son corps.</summary>
        public bool TropPresDeLaTete()
        {
            Camera cam = Camera.main;
            if (cam == null || personnage == null) return false;
            Vector3 tete = cam.transform.position;
            Vector3 pieds = personnage.transform.position;
            if (tete.y > pieds.y + 1.95f) return false; // Plus haut que lui
            return Vector3.ProjectOnPlane(tete - pieds, Vector3.up).magnitude < distanceTeteJoueur;
        }

        /// <summary>Il s'écarte de la victime et du joueur, sans traverser d'obstacle (la grille, un banc).</summary>
        private void Reculer(float distance)
        {
            if (personnage == null || distance <= 0f) return;
            Vector3 depart = personnage.transform.position;
            Vector3 loin = Vector3.zero;
            if (regarde != null) loin += Vector3.ProjectOnPlane(depart - regarde.position, Vector3.up).normalized;
            if (Camera.main != null) loin += Vector3.ProjectOnPlane(depart - Camera.main.transform.position, Vector3.up).normalized;
            loin = Vector3.ProjectOnPlane(loin, Vector3.up);
            if (loin.sqrMagnitude < 0.0001f) loin = -personnage.transform.forward;
            loin.Normalize();
            foreach (float angle in new[] { 0f, 35f, -35f, 70f, -70f, 110f, -110f })
            {
                Vector3 sens = Quaternion.AngleAxis(angle, Vector3.up) * loin;
                if (Physics.Raycast(depart + Vector3.up * 0.5f, sens, distance + 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                PlaceEcartee = depart + sens * distance;
                ARecule = true;
                personnage.WalkTo(new[] { PlaceEcartee }, () => { if (regarde != null) personnage.FaceTowards(regarde.position); }, 0.9f);
                return;
            }
        }

        private void Renoncer()
        {
            if (trajet != null) StopCoroutine(trajet);
            trajet = null;
            Actuel = Etat.Attente;
            if (bulle != null) bulle.Dire("Ah, vous l'avez pris ! D'accord, je reste là.", 3f);
            Debug.Log("[Passant] Le joueur a pris le DEA : il revient à sa place.");
            if (personnage == null) return;
            // Il revient par le même détour, à l'envers
            int n = cheminAller != null ? cheminAller.Length : 0;
            var retour = new Vector3[n];
            for (int i = 0; i < n; i++) retour[i] = cheminAller[n - 1 - i];
            personnage.WalkTo(Trajet(retour, positionAttente), () =>
            {
                if (regarde != null) personnage.FaceTowards(regarde.position);
            });
        }

        private void Deposer()
        {
            Actuel = Etat.Livre;
            if (dea != null) dea.Apporter();
            if (regarde != null) personnage.FaceTowards(regarde.position);
            if (bulle != null) bulle.Dire("Voici le DEA ! Je le pose à côté de vous.", 4f);
            Debug.Log("[Passant] DEA livré à côté de la victime.");
            Reculer(reculApresDepot); // Puis il laisse la place au joueur
        }

        /// <summary>Le DEA est livré tout de suite (étape DEA atteinte sans l'avoir envoyé).</summary>
        public void LivrerMaintenant()
        {
            if (trajet != null) StopCoroutine(trajet);
            if (attente != null) StopCoroutine(attente);
            trajet = attente = null;
            if (personnage != null && pointDepot != null)
            {
                personnage.PlaceAt(pointDepot.position, pointDepot.rotation);
                if (regarde != null) personnage.FaceTowards(regarde.position);
            }
            Actuel = Etat.Livre;
            if (dea != null) dea.Apporter();
            if (bulle != null) bulle.Dire("Je vous ai apporté le DEA !", 4f);
            Reculer(reculApresDepot);
        }

        /// <summary>Le passant retourne à sa place (le DEA est remis en place par ObjetReinitialisable).</summary>
        public void Reinitialiser()
        {
            if (trajet != null) StopCoroutine(trajet);
            if (attente != null) StopCoroutine(attente);
            trajet = attente = null;
            if (personnage != null) personnage.PlaceAt(positionAttente, rotationAttente);
            if (bulle != null) bulle.Masquer();
            Actuel = Etat.Attente;
            invitationFaite = false;
            ARecule = false;
        }

        [ContextMenu("Test : envoyer chercher le DEA")]
        private void TestEnvoyer() => Envoyer();
    }
}
