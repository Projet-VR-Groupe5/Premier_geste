using System.Collections.Generic;
using PremiersGestes.Scenario;
using UnityEngine;

namespace PremiersGestes.Interface
{
    /// <summary>Les repères (sphères colorées) d'une étape.</summary>
    [System.Serializable]
    public class ReperesEtape
    {
        public ScenarioStepId etape;
        public GameObject[] reperes;
    }

    /// <summary>
    /// Aide visuelle du mode Guidé :
    /// - seuls les repères de l'étape en cours sont visibles (la scène reste propre) ;
    /// - si le joueur ne progresse pas pendant un moment, les repères clignotent et la consigne est répétée.
    /// En mode Examen, aucun repère et aucune aide.
    /// </summary>
    public class GuideVisuel : MonoBehaviour
    {
        [Tooltip("Rempli par le menu « Premiers Gestes → Installer le guidage dans Main ».")]
        public ReperesEtape[] reperesParEtape;

        [Tooltip("Après combien de secondes sans progrès l'aide se déclenche.")]
        public float delaiAide = 20f;

        private readonly Dictionary<GameObject, Vector3> echelles = new Dictionary<GameObject, Vector3>();
        private ScenarioStepId etapeActuelle;
        private float debutAttente;
        private bool aideActive;
        private PremiersGestes.Interactions.TelephoneAppel telephone;

        private void Awake()
        {
            if (reperesParEtape == null) return;
            foreach (ReperesEtape groupe in reperesParEtape)
            {
                if (groupe.reperes == null) continue;
                foreach (GameObject repere in groupe.reperes)
                {
                    if (repere != null && !echelles.ContainsKey(repere)) echelles[repere] = repere.transform.localScale;
                }
            }
        }

        private void OnEnable()
        {
            if (ScenarioManager.Instance != null)
            {
                ScenarioManager.Instance.StepChanged += OnStepChanged;
                etapeActuelle = ScenarioManager.Instance.CurrentStep;
            }
            ModeJeu.Change += OnModeChange;
            MettreAJour();
        }

        private void OnDisable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
            ModeJeu.Change -= OnModeChange;
        }

        private void OnStepChanged(ScenarioStepId step)
        {
            etapeActuelle = step;
            debutAttente = Time.time;
            aideActive = false;
            MettreAJour();
        }

        private void OnModeChange(Mode mode) => MettreAJour();

        private void MettreAJour()
        {
            if (reperesParEtape == null) return;
            foreach (ReperesEtape groupe in reperesParEtape)
            {
                bool visible = !ModeJeu.EstExamen && groupe.etape == etapeActuelle;
                if (groupe.reperes == null) continue;
                foreach (GameObject repere in groupe.reperes)
                {
                    if (repere == null) continue;
                    repere.SetActive(visible);
                    if (echelles.TryGetValue(repere, out Vector3 echelle)) repere.transform.localScale = echelle;
                }
            }
        }

        private void Update()
        {
            if (ModeJeu.EstExamen || !NomsEtapes.EstEtapeDeSecours(etapeActuelle)) return;

            // Pendant l'appel au 911, le joueur écoute le répartiteur : ce n'est pas un blocage
            if (telephone == null) telephone = FindAnyObjectByType<PremiersGestes.Interactions.TelephoneAppel>();
            if (telephone != null && telephone.AppelEnCours)
            {
                debutAttente = Time.time;
                return;
            }

            // Pas de progrès depuis un moment : on répète la consigne et les repères clignotent
            if (Time.time - debutAttente > delaiAide)
            {
                debutAttente = Time.time;
                aideActive = true;
                if (GuideVocal.Instance != null) GuideVocal.Instance.Repeter();
                Debug.Log($"[Aide] Le joueur semble bloqué à l'étape {etapeActuelle} : consigne répétée.");
            }

            if (!aideActive || reperesParEtape == null) return;
            float pulsation = 1f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 4f));
            foreach (ReperesEtape groupe in reperesParEtape)
            {
                if (groupe.etape != etapeActuelle || groupe.reperes == null) continue;
                foreach (GameObject repere in groupe.reperes)
                {
                    if (repere != null && echelles.TryGetValue(repere, out Vector3 echelle))
                        repere.transform.localScale = echelle * pulsation;
                }
            }
        }
    }
}
