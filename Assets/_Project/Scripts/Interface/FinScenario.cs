using System.Collections;
using PremiersGestes.Scenario;
using UnityEngine;

namespace PremiersGestes.Interface
{
    /// <summary>
    /// Fin du scénario : une sirène d'ambulance approche (son 3D qui se rapproche du joueur),
    /// pendant que le bilan apparaît. Une fin forte, au lieu d'un simple panneau.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class FinScenario : MonoBehaviour
    {
        [Tooltip("La caméra du joueur. Vide = la caméra principale (Main Camera).")]
        public Transform cameraJoueur;

        [Tooltip("Distance de départ de l'ambulance (en mètres).")]
        public float distanceDepart = 35f;

        [Tooltip("Durée de l'approche (en secondes).")]
        public float dureeApproche = 9f;

        [Range(0f, 1f)]
        public float volume = 0.8f;

        private AudioSource source;
        private Coroutine sirene;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 1f;
            source.minDistance = 4f;
            source.maxDistance = 80f;
            source.dopplerLevel = 0.5f;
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
            if (sirene != null) StopCoroutine(sirene);
            sirene = null;
            source.Stop();
            // L'ambulance qui arrive en roulant porte sa propre sirène : celle-ci (un son seul qui approche) ne sert plus
            if (step == ScenarioStepId.End && !AmbulanceAvecSirene()) sirene = StartCoroutine(Approcher());
        }

        private static bool AmbulanceAvecSirene()
        {
            var ambulancier = FindAnyObjectByType<PremiersGestes.Characters.Ambulancier>();
            return ambulancier != null && ambulancier.ArriveeEnRoulant && ambulancier.sirene != null;
        }

        private IEnumerator Approcher()
        {
            Transform cam = cameraJoueur;
            if (cam == null && Camera.main != null) cam = Camera.main.transform;
            if (cam == null) yield break;

            // L'ambulance arrive de devant, un peu sur la droite
            Vector3 devant = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            if (devant.sqrMagnitude < 0.01f) devant = Vector3.forward;
            Vector3 direction = Quaternion.Euler(0f, 50f, 0f) * devant;
            Vector3 depart = cam.position + direction * distanceDepart;
            Vector3 arrivee = cam.position + direction * 6f;

            source.clip = SonsSynthetiques.Sirene;
            source.volume = volume;
            source.Play();

            for (float t = 0f; t < dureeApproche; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(depart, arrivee, t / dureeApproche);
                yield return null;
            }

            yield return new WaitForSeconds(2f);
            for (float t = 0f; t < 2f; t += Time.deltaTime)
            {
                source.volume = Mathf.Lerp(volume, 0f, t / 2f); // La sirène s'arrête doucement
                yield return null;
            }
            source.Stop();
            sirene = null;
        }
    }
}
