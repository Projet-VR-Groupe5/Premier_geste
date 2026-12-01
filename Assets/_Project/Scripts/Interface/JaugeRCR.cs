using PremiersGestes.Interactions;
using PremiersGestes.Scenario;
using UnityEngine;

namespace PremiersGestes.Interface
{
    /// <summary>
    /// Pendant la RCR : une jauge au-dessus de la victime et un métronome.
    /// - La jauge se remplit à chaque compression (0 à 30) et prend la couleur de la dernière :
    ///   vert = bonne, orange = mauvais rythme, rouge = pas assez profonde.
    /// - En mode Guidé, un métronome bat à 110 par minute pour donner le bon rythme.
    /// À placer sur l'objet « PanneauRCR », avec le texte du compteur.
    /// </summary>
    public class JaugeRCR : MonoBehaviour
    {
        [Tooltip("Le compteur de compressions de la victime.")]
        public CompteurCompressions compteur;

        [Tooltip("Rythme du métronome (compressions par minute).")]
        public float rythmeMetronome = 110f;

        [Range(0f, 1f)]
        public float volumeMetronome = 0.5f;

        private static readonly Color Vert = new Color(0.2f, 0.85f, 0.3f);
        private static readonly Color Orange = new Color(1f, 0.6f, 0.1f);
        private static readonly Color Rouge = new Color(0.95f, 0.2f, 0.2f);

        private Transform remplissage;
        private Renderer rendu;
        private GameObject jauge;
        private AudioSource source;
        private float prochainBip;
        private const float Largeur = 0.45f;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            if (source == null) source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0.6f; // Le métronome vient de la victime, mais reste bien audible
            CreerJauge();
        }

        private void OnEnable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged += OnStepChanged;
            if (compteur != null) compteur.CompressionComptee += OnCompression;
            OnStepChanged(ScenarioManager.Instance != null ? ScenarioManager.Instance.CurrentStep : ScenarioStepId.Welcome);
        }

        private void OnDisable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
            if (compteur != null) compteur.CompressionComptee -= OnCompression;
        }

        private void OnStepChanged(ScenarioStepId step)
        {
            bool rcr = step == ScenarioStepId.Cpr;
            jauge.SetActive(rcr && !ModeJeu.EstExamen); // En mode Examen : aucune aide visuelle
            Remplir(0, Vert);
            prochainBip = Time.time + 0.5f;
        }

        private void OnCompression(bool bonne, float profondeur, float rythme)
        {
            Color couleur = bonne ? Vert : (compteur != null && profondeur < compteur.profondeurCible ? Rouge : Orange);
            Remplir(compteur != null ? compteur.Total : 0, couleur);
        }

        private void Update()
        {
            if (ScenarioManager.Instance == null || ScenarioManager.Instance.CurrentStep != ScenarioStepId.Cpr) return;
            if (ModeJeu.EstExamen || Time.time < prochainBip) return;

            prochainBip = Time.time + 60f / Mathf.Max(rythmeMetronome, 30f);
            source.PlayOneShot(SonsSynthetiques.Bip, volumeMetronome);
        }

        private void Remplir(int nombre, Color couleur)
        {
            int objectif = compteur != null ? Mathf.Max(compteur.compressionsAFaire, 1) : 30;
            float part = Mathf.Clamp01(nombre / (float)objectif);
            remplissage.localScale = new Vector3(Largeur * part, 0.035f, 0.012f);
            remplissage.localPosition = new Vector3(-Largeur / 2f + Largeur * part / 2f, -0.12f, -0.002f);
            remplissage.gameObject.SetActive(part > 0f);
            rendu.material.SetColor("_BaseColor", couleur);
            rendu.material.color = couleur;
        }

        // Une barre de fond grise et une barre de couleur qui se remplit
        private void CreerJauge()
        {
            jauge = new GameObject("Jauge");
            jauge.transform.SetParent(transform, false);

            GameObject fond = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fond.name = "Fond";
            Destroy(fond.GetComponent<Collider>());
            fond.transform.SetParent(jauge.transform, false);
            fond.transform.localPosition = new Vector3(0f, -0.12f, 0f);
            fond.transform.localScale = new Vector3(Largeur, 0.035f, 0.01f);
            fond.GetComponent<Renderer>().material = Materiau(new Color(0.15f, 0.15f, 0.15f));

            GameObject barre = GameObject.CreatePrimitive(PrimitiveType.Cube);
            barre.name = "Remplissage";
            Destroy(barre.GetComponent<Collider>());
            barre.transform.SetParent(jauge.transform, false);
            remplissage = barre.transform;
            rendu = barre.GetComponent<Renderer>();
            rendu.material = Materiau(Vert);
        }

        private static Material Materiau(Color couleur)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            var materiau = new Material(shader) { color = couleur };
            materiau.SetColor("_BaseColor", couleur);
            return materiau;
        }
    }
}
