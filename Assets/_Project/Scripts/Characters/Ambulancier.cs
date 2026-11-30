using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using UnityEngine;

namespace PremiersGestes.Characters
{
    /// <summary>
    /// L'ambulancier : invisible pendant le scénario. À l'étape Fin, pendant que la sirène approche,
    /// il arrive d'un pas pressé depuis l'entrée du parc, contourne la victime et prend le relais :
    /// il s'agenouille et fait le massage cardiaque (animation « Administering CPR » apportée par Yohann).
    /// Adapté de ParamedicController (copie du projet, 23 novembre).
    /// </summary>
    public class Ambulancier : MonoBehaviour
    {
        [Tooltip("Le personnage (avec un ProceduralWalker).")]
        public ProceduralWalker personnage;

        [Tooltip("Bulle de dialogue au-dessus de sa tête.")]
        public SousTitres bulle;

        [Tooltip("D'où il arrive (entrée du parc).")]
        public Transform pointDepart;

        [Tooltip("Où il s'arrête, à côté de la victime.")]
        public Transform pointArrivee;

        [Tooltip("Ce qu'il regarde en arrivant (la victime).")]
        public Transform regarde;

        [Tooltip("Délai avant qu'il apparaisse (la sirène s'approche d'abord).")]
        public float delaiArrivee = 2f;

        [Tooltip("Il marche d'un pas pressé (en m/s).")]
        public float vitesse = 2f;

        [Tooltip("Détour pour rejoindre la victime sans lui marcher dessus (rempli par l'installateur).")]
        public Vector3[] chemin = new Vector3[0];

        [Tooltip("L'ambulance garée dans la rue : elle apparaît à l'arrivée des secours.")]
        public GameObject ambulance;

        [Tooltip("Gyrophares de l'ambulance : ils clignotent en alternance.")]
        public GameObject[] gyrophares = new GameObject[0];

        [Tooltip("État d'animation du massage cardiaque (contrôleur Ambulancier, animation « Administering CPR » de Yohann).")]
        public string etatMassage = "Massage";

        /// <summary>Vrai quand il fait le massage cardiaque.</summary>
        public bool EnTrainDeMasser { get; private set; }

        [TextArea]
        public string replique = "Ambulanciers ! Bravo, vous avez fait les bons gestes. On prend le relais.";

        private void OnEnable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged += OnStepChanged;
        }

        private void OnDisable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
        }

        private void Start() => Cacher();

        private void OnStepChanged(ScenarioStepId step)
        {
            CancelInvoke();
            if (step == ScenarioStepId.End) Invoke(nameof(Arriver), delaiArrivee);
            else Cacher();
        }

        public void Arriver()
        {
            if (ambulance != null)
            {
                ambulance.SetActive(true);
                if (gyrophares.Length > 0) StartCoroutine(Gyrophares());
            }
            if (personnage == null || pointDepart == null || pointArrivee == null) return;
            personnage.gameObject.SetActive(true);
            personnage.PlaceAt(pointDepart.position, pointDepart.rotation);
            var points = new System.Collections.Generic.List<Vector3>();
            if (chemin != null) points.AddRange(chemin);
            points.Add(pointArrivee.position);
            personnage.WalkTo(points, () =>
            {
                Masser();
                if (bulle != null) bulle.Dire(replique, 10f);
            }, vitesse);
        }

        // Il prend le relais : à genoux à côté de la victime, les mains sur sa poitrine, il fait le massage cardiaque.
        // Sa place exacte (point d'arrivée) est calculée par l'installateur pour que ses mains tombent sur la poitrine.
        private void Masser()
        {
            personnage.transform.SetPositionAndRotation(pointArrivee.position, pointArrivee.rotation);
            Animator animateur = personnage.GetComponentInChildren<Animator>();
            if (animateur != null && animateur.runtimeAnimatorController != null
                && animateur.HasState(0, Animator.StringToHash(etatMassage)))
            {
                animateur.CrossFadeInFixedTime(etatMassage, 0.5f);
                EnTrainDeMasser = true;
                if (regarde != null) StartCoroutine(PoserLesMains(animateur));
            }
            else if (regarde != null)
            {
                personnage.FaceTowards(regarde.position); // Sans l'animation : il se tourne vers la victime
            }
        }

        // Une fois à genoux, on regarde où sont vraiment ses mains (moyenne sur un moment : elles montent et descendent)
        // et il glisse doucement pour les poser sur la poitrine
        private System.Collections.IEnumerator PoserLesMains(Animator animateur)
        {
            Transform gauche = animateur.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform droite = animateur.GetBoneTransform(HumanBodyBones.RightHand);
            if (gauche == null || droite == null) yield break;

            yield return new WaitForSeconds(0.7f); // Fin du passage « debout → à genoux »
            Vector3 somme = Vector3.zero;
            int mesures = 0;
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                somme += (gauche.position + droite.position) * 0.5f;
                mesures++;
                yield return null;
            }
            Vector3 mains = somme / Mathf.Max(1, mesures);
            Vector3 ecart = Vector3.ProjectOnPlane(regarde.position - mains, Vector3.up);
            if (ecart.magnitude < 0.03f || ecart.magnitude > 1f) yield break; // Déjà bien placé, ou mesure aberrante

            Vector3 debut = personnage.transform.position;
            for (float t = 0f; t < 0.4f; t += Time.deltaTime)
            {
                personnage.transform.position = debut + ecart * Mathf.SmoothStep(0f, 1f, t / 0.4f);
                yield return null;
            }
            personnage.transform.position = debut + ecart;
        }

        // Rouge et bleu en alternance, tant que l'ambulance est là
        private System.Collections.IEnumerator Gyrophares()
        {
            int i = 0;
            while (ambulance != null && ambulance.activeSelf)
            {
                for (int k = 0; k < gyrophares.Length; k++)
                    if (gyrophares[k] != null) gyrophares[k].SetActive(k % 2 == i % 2);
                i++;
                yield return new WaitForSeconds(0.3f);
            }
        }

        private void Cacher()
        {
            StopAllCoroutines(); // Gyrophares
            if (ambulance != null) ambulance.SetActive(false);
            EnTrainDeMasser = false; // Caché puis réaffiché, son animation repart de l'attente
            if (bulle != null) bulle.Masquer();
            if (personnage == null) return;
            if (pointDepart != null && personnage.gameObject.activeSelf) personnage.PlaceAt(pointDepart.position, pointDepart.rotation);
            personnage.gameObject.SetActive(false);
        }

        [ContextMenu("Test : faire arriver l'ambulancier")]
        private void TestArriver() => Arriver();
    }
}
