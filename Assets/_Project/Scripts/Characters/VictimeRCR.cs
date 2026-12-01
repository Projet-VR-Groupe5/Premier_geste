using System.Collections.Generic;
using PremiersGestes.Interactions;
using PremiersGestes.Scenario;
using UnityEngine;

namespace PremiersGestes.Characters
{
    /// <summary>
    /// La victime réagit au massage cardiaque, comme un vrai corps : à chaque compression, la poitrine s'enfonce
    /// sous les mains, le haut du corps suit un peu, la tête rebondit et les bras bougent légèrement.
    /// - Pendant la RCR du joueur : d'après l'enfoncement mesuré des mains (manettes ou vraies mains)
    ///   ou les mains croisées affichées sur la poitrine.
    /// - À la fin : sous les mains de l'ambulancier qui prend le relais.
    /// Les os sont décalés à chaque image puis remis exactement en place à l'image suivante :
    /// la pose de la victime (couchée, bras posés, animation éventuelle) n'est jamais abîmée.
    /// </summary>
    [DefaultExecutionOrder(-100)] // Update tôt : on remet la pose d'origine avant les autres scripts
    public class VictimeRCR : MonoBehaviour
    {
        [Header("Os de la victime")]
        public Transform hanches;
        public Transform basDuDos;     // Spine
        public Transform poitrine;     // Chest (Spine1)
        public Transform hautPoitrine; // UpperChest (Spine2)
        public Transform tete;
        public Transform brasGauche;   // LeftUpperArm
        public Transform brasDroit;    // RightUpperArm

        [Header("Ce qui appuie")]
        public CompteurCompressions compteur;
        public MainsRCR mainsCroisees;
        public Ambulancier ambulancier;

        [Header("Réglages")]
        [Tooltip("Enfoncement maximal de la poitrine (en mètres) : 5 à 6 cm pour une vraie RCR.")]
        public float enfoncementMax = 0.06f;
        [Tooltip("Part de l'enfoncement des mains que suit la poitrine.")]
        [Range(0f, 1f)]
        public float suivi = 0.85f;
        [Tooltip("Rebond de la tête à chaque compression (en degrés).")]
        public float rebondTete = 7f;
        [Tooltip("Mouvement des bras à chaque compression (en degrés).")]
        public float mouvementBras = 4f;

        /// <summary>Enfoncement actuel de la poitrine (en mètres).</summary>
        public float Enfoncement { get; private set; }

        /// <summary>Ce qui fait bouger la victime en ce moment (pour le test automatique).</summary>
        public string Source { get; private set; } = "rien";

        /// <summary>De combien les mains de l'ambulancier montent et descendent (dernière seconde, en mètres).</summary>
        public float AmplitudeAmbulancier { get; private set; }

        // Pose avant décalage (remise à l'image suivante)
        private Transform[] os;
        private Vector3[] positionsAvant;
        private Quaternion[] rotationsAvant;
        private bool decale;

        // Ressort : la tête et les bras suivent la poitrine avec un petit retard, puis oscillent
        private float ressort, vitesseRessort;
        // Hauteur des mains de l'ambulancier pendant la dernière seconde (x = temps, y = hauteur)
        private const float FenetreMains = 1f;
        private readonly Queue<Vector2> mainsRecentes = new Queue<Vector2>();
        private float debutMassage = -1f;

        private void Awake()
        {
            os = new[] { hanches, basDuDos, poitrine, hautPoitrine, tete, brasGauche, brasDroit };
            positionsAvant = new Vector3[os.Length];
            rotationsAvant = new Quaternion[os.Length];
        }

        private void OnEnable()
        {
            if (compteur != null) compteur.CompressionComptee += OnCompression;
        }

        private void OnDisable()
        {
            if (compteur != null) compteur.CompressionComptee -= OnCompression;
            Remettre();
        }

        // Une compression comptée (aussi au clavier, F8) : la tête reçoit une petite secousse
        private void OnCompression(bool bonne, float profondeur, float rythme)
        {
            vitesseRessort -= 2.5f;
        }

        private void Update()
        {
            Remettre(); // La pose d'origine, avant que l'Animator ou les autres scripts ne s'en servent
        }

        private void LateUpdate()
        {
            float cible = Mathf.Clamp(Mesurer(), 0f, enfoncementMax);
            // La poitrine suit les mains presque tout de suite, la tête et les bras avec un ressort amorti
            Enfoncement = Mathf.Lerp(Enfoncement, cible, 1f - Mathf.Exp(-25f * Time.deltaTime));
            float normalise = Enfoncement / Mathf.Max(enfoncementMax, 0.001f);
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            vitesseRessort += (-90f * (ressort - normalise) - 9f * vitesseRessort) * dt;
            ressort += vitesseRessort * dt;

            if (Enfoncement < 0.0005f && Mathf.Abs(ressort) < 0.01f && Mathf.Abs(vitesseRessort) < 0.01f) return;
            Appliquer(normalise);
        }

        // De combien on appuie sur la poitrine en ce moment (en mètres)
        private float Mesurer()
        {
            ScenarioStepId etape = ScenarioManager.Instance != null ? ScenarioManager.Instance.CurrentStep : ScenarioStepId.Welcome;
            float enfoncement = 0f;
            Source = "rien";
            if (etape == ScenarioStepId.Cpr)
            {
                Source = "mains du joueur";
                if (compteur != null) enfoncement = compteur.Enfoncement;
                // Les mains croisées affichées sur la poitrine (manettes, ou démonstration)
                if (mainsCroisees != null && mainsCroisees.Visible && compteur != null && compteur.pointCompression != null)
                    enfoncement = Mathf.Max(enfoncement, compteur.pointCompression.position.y - mainsCroisees.transform.position.y);
            }
            else if (etape == ScenarioStepId.End && ambulancier != null && ambulancier.EnTrainDeMasser)
            {
                enfoncement = EnfoncementAmbulancier();
            }
            else
            {
                mainsRecentes.Clear();
                AmplitudeAmbulancier = 0f;
                debutMassage = -1f;
            }
            return enfoncement;
        }

        // Les mains de l'ambulancier : on ne regarde que la dernière seconde (2 compressions environ).
        // Leur point le plus haut sert de repère : la poitrine s'enfonce quand elles descendent, remonte quand elles remontent.
        // (Avant, un repère gardé longtemps restait collé à la hauteur de ses mains quand il se mettait à genoux :
        // la poitrine restait enfoncée au maximum, sans bouger.)
        // Si ses mains bougent trop peu ou beaucoup trop (il s'installe), la poitrine suit le rythme d'un vrai massage : 110 par minute.
        private float EnfoncementAmbulancier()
        {
            if (debutMassage < 0f) debutMassage = Time.time;
            Animator anim = ambulancier.personnage != null ? ambulancier.personnage.GetComponentInChildren<Animator>() : null;
            Transform g = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftHand) : null;
            Transform d = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (g != null && d != null)
            {
                float y = (g.position.y + d.position.y) * 0.5f;
                mainsRecentes.Enqueue(new Vector2(Time.time, y));
                while (mainsRecentes.Count > 0 && Time.time - mainsRecentes.Peek().x > FenetreMains) mainsRecentes.Dequeue();
                float haut = float.MinValue, bas = float.MaxValue;
                foreach (Vector2 mesure in mainsRecentes)
                {
                    haut = Mathf.Max(haut, mesure.y);
                    bas = Mathf.Min(bas, mesure.y);
                }
                AmplitudeAmbulancier = haut - bas;

                // De vraies compressions : les mains montent et descendent de 1 à 15 cm
                bool compressions = Time.time - debutMassage > FenetreMains && AmplitudeAmbulancier > 0.012f && AmplitudeAmbulancier < 0.15f;
                if (compressions)
                {
                    Source = "mains de l'ambulancier";
                    // Ramené à un vrai massage (5 cm au plus), quelle que soit l'amplitude de l'animation
                    return (haut - y) / AmplitudeAmbulancier * Mathf.Min(AmplitudeAmbulancier, 0.05f);
                }
            }
            Source = "rythme de l'ambulancier (110 / min)";
            float phase = (Time.time - debutMassage) * (110f / 60f) * 2f * Mathf.PI;
            return 0.045f * (0.5f - 0.5f * Mathf.Cos(phase));
        }

        private void Appliquer(float normalise)
        {
            for (int i = 0; i < os.Length; i++)
            {
                if (os[i] == null) continue;
                positionsAvant[i] = os[i].localPosition;
                rotationsAvant[i] = os[i].localRotation;
            }
            decale = true;

            // La poitrine descend vers le sol (la victime est couchée sur le dos) ; le bas du dos en fait un tiers,
            // le haut de la poitrine (enfant du bas du dos) le reste : au total, la poitrine suit les mains
            Vector3 bas = Vector3.down * (Enfoncement * suivi);
            if (basDuDos != null) basDuDos.position += bas * 0.3f;
            Transform haut = hautPoitrine != null ? hautPoitrine : poitrine;
            if (haut != null) haut.position += basDuDos != null ? bas * 0.7f : bas;

            // La tête rebondit (elle part en arrière quand la poitrine descend), les bras bougent un peu
            float rebond = ressort - normalise;
            if (tete != null)
                tete.rotation = Quaternion.AngleAxis(rebondTete * (normalise * 0.6f + rebond), CoteDuCorps()) * tete.rotation;
            if (brasGauche != null)
                brasGauche.rotation = Quaternion.AngleAxis(mouvementBras * rebond, CoteDuCorps()) * brasGauche.rotation;
            if (brasDroit != null)
                brasDroit.rotation = Quaternion.AngleAxis(-mouvementBras * rebond, CoteDuCorps()) * brasDroit.rotation;
        }

        // L'axe gauche-droite du corps (la tête « hoche » autour de lui)
        private Vector3 CoteDuCorps()
        {
            if (brasGauche != null && brasDroit != null)
            {
                Vector3 axe = brasDroit.position - brasGauche.position;
                if (axe.sqrMagnitude > 1e-4f) return axe.normalized;
            }
            return transform.right;
        }

        private void Remettre()
        {
            if (!decale || os == null) return;
            for (int i = 0; i < os.Length; i++)
            {
                if (os[i] == null) continue;
                os[i].localPosition = positionsAvant[i];
                os[i].localRotation = rotationsAvant[i];
            }
            decale = false;
        }

        /// <summary>Hauteur actuelle du haut de la poitrine (pour le test automatique).</summary>
        public float HauteurPoitrine => hautPoitrine != null ? hautPoitrine.position.y : poitrine != null ? poitrine.position.y : 0f;
    }
}
