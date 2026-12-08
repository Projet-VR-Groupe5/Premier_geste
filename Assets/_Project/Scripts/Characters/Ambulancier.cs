using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using UnityEngine;

namespace PremiersGestes.Characters
{
    /// <summary>
    /// L'ambulancier : invisible pendant le scénario. À l'étape Fin, l'ambulance arrive en roulant (sirène, gyrophares),
    /// se gare ses portes arrière à environ 5 m de la victime et ouvre ses portes ; l'ambulancier en descend,
    /// contourne la victime et prend le relais :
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

        [Header("Arrivée en roulant")]
        [Tooltip("Où l'ambulance se gare : ses portes arrière à environ 5 m de la victime (rempli par l'installateur).")]
        public Transform placeAmbulance;
        [Tooltip("D'où elle arrive, loin dans la rue (rempli par l'installateur).")]
        public Transform departAmbulance;
        [Tooltip("Vitesse de l'ambulance avant de freiner (en m/s).")]
        public float vitesseAmbulance = 11f;
        [Tooltip("Distance de freinage (en mètres).")]
        public float freinage = 12f;
        [Tooltip("Sirène sur le toit de l'ambulance (son 3D) : elle se tait une fois l'ambulance garée.")]
        public AudioSource sirene;
        [Range(0f, 1f)]
        public float volumeSirene = 0.9f;
        [Tooltip("Portes arrière ouvertes (et l'intérieur sombre) : visibles une fois l'ambulance garée.")]
        public GameObject portesOuvertes;

        /// <summary>L'ambulance roule vers la victime.</summary>
        public bool AmbulanceEnRoute { get; private set; }
        /// <summary>L'ambulance est garée près de la victime, portes ouvertes.</summary>
        public bool AmbulanceGaree { get; private set; }
        /// <summary>Vrai si l'ambulance arrive en roulant, sirène sur le toit (sinon : elle apparaît garée, la sirène vient de FinScenario).</summary>
        public bool ArriveeEnRoulant => ambulance != null && placeAmbulance != null && departAmbulance != null;

        [Tooltip("État d'animation du massage cardiaque (contrôleur Ambulancier, animation « Administering CPR » de Yohann).")]
        public string etatMassage = "Massage";

        [Tooltip("État d'animation debout (contrôleur Ambulancier) : quand il se relève après le massage.")]
        public string etatAttente = "Attente";

        /// <summary>Vrai quand il fait le massage cardiaque.</summary>
        public bool EnTrainDeMasser { get; private set; }

        private Coroutine poseMains;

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
            StopAllCoroutines();
            if (ArriveeEnRoulant)
            {
                StartCoroutine(Rouler());
                return;
            }
            if (ambulance != null)
            {
                ambulance.SetActive(true);
                if (gyrophares.Length > 0) StartCoroutine(Gyrophares());
            }
            Descendre();
        }

        // L'ambulance roule sur l'autre voie, passe à côté de la victime, freine et se gare ; la sirène se tait,
        // les portes arrière s'ouvrent, puis l'ambulancier descend
        private System.Collections.IEnumerator Rouler()
        {
            AmbulanceEnRoute = true;
            AmbulanceGaree = false;
            if (portesOuvertes != null) portesOuvertes.SetActive(false);
            Transform vehicule = ambulance.transform;
            Vector3 depart = departAmbulance.position, arrivee = placeAmbulance.position;
            Quaternion cap = placeAmbulance.rotation;
            vehicule.SetPositionAndRotation(depart, cap);
            ambulance.SetActive(true);
            if (gyrophares.Length > 0) StartCoroutine(Gyrophares());
            if (sirene != null)
            {
                sirene.clip = SonsSynthetiques.Sirene;
                sirene.loop = true;
                sirene.volume = volumeSirene;
                sirene.Play();
            }

            // Elle roule tout droit au milieu de sa voie, puis se range vers la victime en freinant
            Vector3 axe = cap * Vector3.forward;
            Vector3 decalage = Vector3.ProjectOnPlane(depart - arrivee, axe);
            Vector3 departDroit = depart - decalage;
            float total = Mathf.Max(Vector3.Distance(departDroit, arrivee), 0.01f);
            float rangement = Mathf.Min(total, freinage * 1.2f);
            float deceleration = vitesseAmbulance * vitesseAmbulance / (2f * Mathf.Max(freinage, 0.5f));
            for (float parcouru = 0f; parcouru < total;)
            {
                float reste = total - parcouru;
                float vitesse = reste > freinage ? vitesseAmbulance : Mathf.Max(0.8f, Mathf.Sqrt(2f * deceleration * reste));
                parcouru = Mathf.Min(total, parcouru + vitesse * Time.deltaTime);
                float range = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(total - rangement, total, parcouru));
                Vector3 avant = vehicule.position;
                vehicule.position = Vector3.Lerp(departDroit, arrivee, parcouru / total) + decalage * (1f - range);
                Vector3 deplacement = Vector3.ProjectOnPlane(vehicule.position - avant, Vector3.up);
                if (deplacement.sqrMagnitude > 1e-6f) vehicule.rotation = Quaternion.LookRotation(deplacement, Vector3.up); // Elle braque un peu en se rangeant
                yield return null;
            }
            vehicule.SetPositionAndRotation(arrivee, cap);
            AmbulanceEnRoute = false;
            AmbulanceGaree = true;

            if (sirene != null) StartCoroutine(EteindreSirene(1.5f)); // Garée : la sirène se tait, les gyrophares continuent
            yield return new WaitForSeconds(0.6f);
            if (portesOuvertes != null) portesOuvertes.SetActive(true);
            yield return new WaitForSeconds(0.5f);
            Descendre();
        }

        private System.Collections.IEnumerator EteindreSirene(float duree)
        {
            float depart = sirene.volume;
            for (float t = 0f; t < duree; t += Time.deltaTime)
            {
                sirene.volume = Mathf.Lerp(depart, 0f, t / duree);
                yield return null;
            }
            sirene.Stop();
            sirene.volume = volumeSirene;
        }

        // L'ambulancier descend par l'arrière de l'ambulance et rejoint la victime
        private void Descendre()
        {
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
                if (regarde != null) poseMains = StartCoroutine(PoserLesMains(animateur));
            }
            else if (regarde != null)
            {
                personnage.FaceTowards(regarde.position); // Sans l'animation : il se tourne vers la victime
            }
        }

        /// <summary>Il arrête le massage et se relève (le cœur de la victime est reparti) : la suite, c'est la civière.</summary>
        public void ArreterMassage()
        {
            if (!EnTrainDeMasser) return;
            EnTrainDeMasser = false;
            if (poseMains != null) StopCoroutine(poseMains);
            poseMains = null;
            Animator animateur = personnage != null ? personnage.GetComponentInChildren<Animator>() : null;
            if (animateur != null && animateur.runtimeAnimatorController != null
                && animateur.HasState(0, Animator.StringToHash(etatAttente)))
                animateur.CrossFadeInFixedTime(etatAttente, 0.6f);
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
            StopAllCoroutines(); // Gyrophares, trajet de l'ambulance
            AmbulanceEnRoute = AmbulanceGaree = false;
            if (sirene != null) sirene.Stop();
            if (portesOuvertes != null) portesOuvertes.SetActive(false);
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
