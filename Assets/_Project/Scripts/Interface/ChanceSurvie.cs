using PremiersGestes.Interactions;
using PremiersGestes.Scenario;
using UnityEngine;

namespace PremiersGestes.Interface
{
    /// <summary>
    /// « Chance de survie » de la victime, affichée au poignet et dans le bilan.
    /// - Elle baisse avec le temps tant que la victime n'a pas de bon massage cardiaque.
    /// - Elle baisse beaucoup moins pendant des compressions de bonne qualité.
    /// - Le choc du DEA la fait remonter.
    /// Valeurs pédagogiques simplifiées : environ 10 % de moins par minute sans RCR ni défibrillation.
    /// </summary>
    public class ChanceSurvie : MonoBehaviour
    {
        public static ChanceSurvie Instance { get; private set; }

        [Tooltip("Perte par minute sans massage cardiaque de qualité (en %).")]
        public float perteSansRCR = 10f;

        [Tooltip("Perte par minute pendant un massage cardiaque de bonne qualité (en %).")]
        public float perteAvecBonneRCR = 2f;

        [Tooltip("Gain apporté par le choc du DEA (en %).")]
        public float gainChoc = 15f;

        public float Valeur { get; private set; } = 100f;

        /// <summary>Exemple : « 74 % ».</summary>
        public string Texte => $"{Mathf.RoundToInt(Valeur)} %";

        private bool enCours;
        private float derniereBonneCompression = -10f;
        private ScenarioStepId? etapePrecedente;
        private CompteurCompressions compteur;

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged += OnStepChanged;
            compteur = FindAnyObjectByType<CompteurCompressions>();
            if (compteur != null) compteur.CompressionComptee += OnCompression;
        }

        private void OnDisable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
            if (compteur != null) compteur.CompressionComptee -= OnCompression;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnStepChanged(ScenarioStepId step)
        {
            // Nouvelle partie : retour à l'accueil, ou début du scénario (depuis l'accueil ou après le bilan)
            bool nouvellePartie = step == ScenarioStepId.Welcome
                                  || (step == ScenarioStepId.SecureArea
                                      && (etapePrecedente == null
                                          || etapePrecedente == ScenarioStepId.Welcome
                                          || etapePrecedente == ScenarioStepId.End));
            if (nouvellePartie)
            {
                Valeur = 100f;
                derniereBonneCompression = -10f;
            }

            if (step == ScenarioStepId.End && etapePrecedente == ScenarioStepId.Aed)
                Valeur = Mathf.Min(100f, Valeur + gainChoc); // Le choc du DEA

            enCours = NomsEtapes.EstEtapeDeSecours(step);
            etapePrecedente = step;
        }

        private void OnCompression(bool bonne, float profondeur, float rythme)
        {
            if (bonne) derniereBonneCompression = Time.time;
        }

        private void Update()
        {
            if (!enCours) return;
            bool bonMassage = ScenarioManager.Instance != null
                              && ScenarioManager.Instance.CurrentStep == ScenarioStepId.Cpr
                              && Time.time - derniereBonneCompression < 1.5f;
            float perteParMinute = bonMassage ? perteAvecBonneRCR : perteSansRCR;
            Valeur = Mathf.Max(0f, Valeur - perteParMinute / 60f * Time.deltaTime);
        }
    }
}
