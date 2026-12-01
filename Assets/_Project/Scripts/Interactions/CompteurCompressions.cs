using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace PremiersGestes.Interactions
{
    /// <summary>
    /// Étape « RCR » (Cpr) : compte les compressions quand le joueur pousse avec les mains sur la poitrine de la victime.
    /// Les deux mains doivent être posées l'une sur l'autre au centre de la poitrine : les deux manettes,
    /// ou les vraies mains suivies par le casque (manettes posées). Si une vraie main est cachée par l'autre
    /// et n'est plus suivie, une seule suffit.
    /// Mesure la profondeur (mouvement vers le bas des mains) et le rythme (compressions par minute).
    /// Après 30 compressions, l'étape est terminée et le résultat est envoyé au bilan.
    /// Touche de test : F8 = une compression parfaite.
    /// </summary>
    public class CompteurCompressions : MonoBehaviour
    {
        [Header("Références")]
        [Tooltip("Objet vide placé à la surface de la poitrine, au centre (entre les seins).")]
        public Transform pointCompression;
        [Tooltip("XR Origin > Camera Offset > Left Controller")]
        public Transform mainGauche;
        [Tooltip("XR Origin > Camera Offset > Right Controller")]
        public Transform mainDroite;
        [Tooltip("Optionnel : texte près de la victime qui affiche le compteur et le rythme.")]
        public TMP_Text affichage;
        [Tooltip("Vraies mains suivies par le casque : XR Origin > Camera Offset > Main gauche (suivi) / Main droite (suivi).")]
        public XRHandTrackingEvents[] mainsSuivies;

        [Header("Réglages")]
        public int compressionsAFaire = 30;
        [Tooltip("Distance horizontale maximale entre la main et le point de compression (en mètres).")]
        public float rayon = 0.2f;
        [Tooltip("Hauteur maximale de la main au-dessus du point (en mètres).")]
        public float hauteurMax = 0.4f;
        [Tooltip("Mouvement vers le bas minimal pour compter une compression (en mètres).")]
        public float seuil = 0.03f;
        [Tooltip("Profondeur d'une bonne compression (en mètres) : au moins 5 cm.")]
        public float profondeurCible = 0.05f;
        public float rythmeMin = 100f;
        public float rythmeMax = 120f;
        [Tooltip("Jusqu'où la main peut descendre sous le point de compression (en mètres) : on peut « enfoncer » la poitrine.")]
        public float profondeurSousPoint = 0.3f;

        /// <summary>À chaque compression : bonne ou non, profondeur (m) et rythme (compressions/min, 0 pour la première).</summary>
        public event System.Action<bool, float, float> CompressionComptee;

        /// <summary>Moment (Time.time) de la première compression de l'étape, -1 s'il n'y en a pas encore.</summary>
        public float PremiereCompression { get; private set; } = -1f;
        public int Total => total;
        public int Bonnes => bonnes;
        public float RythmeMoyen => nombreIntervalles > 0 ? 60f / (sommeIntervalles / nombreIntervalles) : 0f;

        /// <summary>Vrai quand les mains sont posées sur la poitrine (pendant l'étape RCR).</summary>
        public bool MainsPosees { get; private set; }
        /// <summary>Vrai si ce sont les manettes qui servent (faux avec les vraies mains suivies par le casque).</summary>
        public bool AvecManettes { get; private set; } = true;
        /// <summary>De combien les mains sont descendues depuis le haut de la compression en cours (en mètres).</summary>
        public float Enfoncement { get; private set; }

        private Transform[] paumes;
        private int total;
        private int bonnes;
        private float derniereCompression = -1f;
        private float sommeIntervalles;
        private int nombreIntervalles;
        private bool enfonce;
        private float haut = float.NaN;
        private float bas;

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
            if (step == ScenarioStepId.Cpr) Reinitialiser(); // Au début ou si on recommence l'étape
            // Le compteur et ses conseils sont une aide : cachés en mode Examen
            if (affichage != null) affichage.gameObject.SetActive(step == ScenarioStepId.Cpr && !ModeJeu.EstExamen);
        }

        private void Update()
        {
            if (ScenarioManager.Instance == null || ScenarioManager.Instance.CurrentStep != ScenarioStepId.Cpr)
            {
                MainsPosees = false;
                Enfoncement = 0f;
                return;
            }

            if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
                CompterCompression(profondeurCible); // Test sans casque

            float y = 0f;
            MainsPosees = pointCompression != null && MainsSurLaPoitrine(out y);
            if (!MainsPosees)
            {
                enfonce = false;
                haut = float.NaN;
                Enfoncement = 0f;
                return;
            }

            if (float.IsNaN(haut))
            {
                haut = y;
                Enfoncement = 0f;
                return;
            }
            Enfoncement = Mathf.Max(0f, haut - y);

            if (!enfonce)
            {
                if (y > haut) haut = y;                          // La main remonte : nouveau point haut
                else if (haut - y >= seuil) { enfonce = true; bas = y; } // La main descend : compression en cours
            }
            else
            {
                if (y < bas) bas = y;                            // Point le plus bas de la compression
                else if (y - bas >= seuil * 0.5f)                // La main remonte : la compression est finie
                {
                    CompterCompression(haut - bas);
                    enfonce = false;
                    haut = y;
                }
            }
        }

        // Les deux mains sont-elles posées sur la poitrine ? « y » est alors leur hauteur moyenne.
        // Avec les vraies mains suivies par le casque, on n'utilise qu'elles (les manettes sont posées).
        // Sinon, on utilise les manettes tenues en main (actives).
        private bool MainsSurLaPoitrine(out float y)
        {
            int disponibles = 0, posees = 0;
            float somme = 0f;

            bool vraiesMains = false;
            for (int i = 0; mainsSuivies != null && i < mainsSuivies.Length; i++)
            {
                if (Paume(i) != null) vraiesMains = true;
            }

            if (vraiesMains)
            {
                for (int i = 0; i < mainsSuivies.Length; i++)
                {
                    Transform paume = Paume(i);
                    if (paume == null) continue;
                    disponibles++;
                    if (!SurLaPoitrine(paume.position)) continue;
                    posees++;
                    somme += paume.position.y;
                }
            }
            else
            {
                for (int i = 0; i < 2; i++)
                {
                    Transform main = i == 0 ? mainGauche : mainDroite;
                    if (main == null || !main.gameObject.activeInHierarchy) continue;
                    disponibles++;
                    if (!SurLaPoitrine(main.position)) continue;
                    posees++;
                    somme += main.position.y;
                }
            }

            AvecManettes = !vraiesMains;
            y = posees > 0 ? somme / posees : 0f;
            // Les deux mains l'une sur l'autre ; une seule si l'autre n'est pas disponible
            return posees > 0 && posees >= Mathf.Min(2, disponibles);
        }

        private bool SurLaPoitrine(Vector3 position)
        {
            Vector3 ecart = position - pointCompression.position;
            float horizontal = new Vector2(ecart.x, ecart.z).magnitude;
            return horizontal <= rayon && ecart.y >= -profondeurSousPoint && ecart.y <= hauteurMax;
        }

        // Le centre de la paume d'une vraie main, ou null si le casque ne la suit pas en ce moment
        private Transform Paume(int index)
        {
            XRHandTrackingEvents main = mainsSuivies[index];
            if (main == null || !main.isActiveAndEnabled || !main.handIsTracked) return null;

            if (paumes == null || paumes.Length != mainsSuivies.Length) paumes = new Transform[mainsSuivies.Length];
            if (paumes[index] == null)
            {
                foreach (Transform t in main.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.EndsWith("Palm")) { paumes[index] = t; break; }
                }
            }
            return paumes[index];
        }

        private void CompterCompression(float profondeur)
        {
            float rythme = 0f;
            if (derniereCompression > 0f)
            {
                float intervalle = Time.time - derniereCompression;
                rythme = 60f / Mathf.Max(intervalle, 0.01f);
                if (intervalle < 2f) // Une pause plus longue ne compte pas dans le rythme moyen
                {
                    sommeIntervalles += intervalle;
                    nombreIntervalles++;
                }
            }
            derniereCompression = Time.time;
            if (PremiereCompression < 0f) PremiereCompression = Time.time;

            total++;
            bool bonneProfondeur = profondeur >= profondeurCible;
            bool bonRythme = rythme == 0f || (rythme >= rythmeMin && rythme <= rythmeMax);
            if (bonneProfondeur && bonRythme) bonnes++;
            CompressionComptee?.Invoke(bonneProfondeur && bonRythme, profondeur, rythme);

            Vibrer(mainGauche);
            Vibrer(mainDroite);
            Afficher(rythme, bonneProfondeur);

            if (total >= compressionsAFaire) Terminer();
        }

        private void Afficher(float rythme, bool bonneProfondeur)
        {
            if (affichage == null) return;
            string conseil = !bonneProfondeur ? "Appuie plus fort !"
                : rythme > 0f && rythme < rythmeMin ? "Plus vite !"
                : rythme > rythmeMax ? "Moins vite !"
                : "Bien !";
            affichage.text = $"{total} / {compressionsAFaire}\n{(rythme > 0f ? $"{rythme:0} /min" : "")}\n{conseil}";
        }

        private void Terminer()
        {
            float rythmeMoyen = nombreIntervalles > 0 ? 60f / (sommeIntervalles / nombreIntervalles) : 0f;
            string resultat = $"{bonnes} / {total} bonnes, rythme moyen {rythmeMoyen:0} /min";
            Debug.Log($"[RCR] {resultat}");

            BilanController bilan = FindAnyObjectByType<BilanController>();
            if (bilan != null) bilan.AfficherCompressions(resultat);

            ScenarioManager.Instance.TryCompleteStep(ScenarioStepId.Cpr);
        }

        private static void Vibrer(Transform main)
        {
            if (main == null) return;
            HapticImpulsePlayer vibreur = main.GetComponent<HapticImpulsePlayer>();
            if (vibreur != null) vibreur.SendHapticImpulse(0.4f, 0.05f);
        }

        private void Reinitialiser()
        {
            total = 0;
            bonnes = 0;
            derniereCompression = -1f;
            sommeIntervalles = 0f;
            nombreIntervalles = 0;
            enfonce = false;
            haut = float.NaN;
            PremiereCompression = -1f;
            if (affichage != null) affichage.text = $"0 / {compressionsAFaire}";
        }

        [ContextMenu("Test : 30 compressions parfaites")]
        private void TestTrenteCompressions()
        {
            for (int i = 0; i < compressionsAFaire; i++) CompterCompression(profondeurCible);
        }
    }
}