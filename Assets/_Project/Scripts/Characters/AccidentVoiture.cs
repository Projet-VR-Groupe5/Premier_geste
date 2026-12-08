using System.Collections;
using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using UnityEngine;

namespace PremiersGestes.Characters
{
    /// <summary>
    /// L'accident qui lance le scénario : devant l'entrée du parc, un piéton traverse sur le passage piéton
    /// et une voiture le renverse. Il tombe en arrière sur la chaussée, la voiture s'arrête un peu plus loin
    /// (feux de détresse), la conductrice sort, choquée, et des passants s'approchent. C'est là que le joueur intervient.
    /// - À l'accueil : le piéton est debout sur le trottoir, la voiture attend au loin.
    /// - Au début de l'étape Sécuriser (bouton Commencer) : l'accident se déroule (environ 5 s).
    /// - Aux étapes suivantes : tout est dans l'état « après l'accident », même si on a sauté la scène.
    /// La victime couchée garde exactement la pose préparée par l'installateur : les gestes (épaule, poitrine,
    /// électrodes) restent au bon endroit. Sa chute est une bascule en arrière autour des pieds, en attendant
    /// une animation de chute (Mixamo).
    /// </summary>
    public class AccidentVoiture : MonoBehaviour
    {
        [Header("Victime")]
        [Tooltip("La victime (racine du modèle) : sa position dans la scène est sa position couchée après l'accident.")]
        public Transform victime;
        [Tooltip("Pour la faire marcher jusqu'au passage piéton.")]
        public ProceduralWalker marcheVictime;
        [Tooltip("Où elle attend, sur le trottoir devant le portail.")]
        public Transform departVictime;
        public float vitesseVictime = 1.3f;

        [Header("Voiture")]
        public Transform voiture;
        [Tooltip("Où la voiture attend, au loin (elle roule vers l'avant de ce point).")]
        public Transform departVoiture;
        [Tooltip("Où elle s'arrête après le choc.")]
        public Transform arretVoiture;
        [Tooltip("Vitesse en m/s (11 m/s ≈ 40 km/h).")]
        public float vitesseVoiture = 11f;
        [Tooltip("Distance entre le centre de la voiture et son pare-chocs avant (en mètres).")]
        public float demiLongueurVoiture = 2.1f;
        [Tooltip("Feux de détresse qui clignotent une fois la voiture arrêtée.")]
        public GameObject[] feuxDetresse;
        public AudioSource sonVoiture;
        public AudioSource sonImpact;

        [Header("Témoins")]
        [Tooltip("La conductrice : elle sort de la voiture, choquée.")]
        public ProceduralWalker conducteur;
        public SousTitres bulleConducteur;
        public Transform placeConducteur;
        [TextArea] public string repliqueConducteur = "Oh non ! Je ne l'ai pas vu traverser… Il faut appeler les secours !";
        [Tooltip("Des passants du parc qui s'approchent après l'accident.")]
        public ProceduralWalker[] badauds = new ProceduralWalker[0];
        public Transform[] placesBadauds = new Transform[0];
        [Tooltip("Le passage du portail, côté parc puis côté rue (avant = du parc vers la rue). Les passants passent par le milieu " +
                 "du portail au lieu de traverser la grille. Vide = tout droit.")]
        public Transform entreePortail, sortiePortail;

        [Header("Dégager la vue")]
        [Tooltip("Visibles seulement à l'accueil (ex. le panneau de la zone d'entraînement, qui cache le portail).")]
        public GameObject[] seulementALAccueil = new GameObject[0];

        /// <summary>Vrai quand l'accident a eu lieu (victime au sol, voiture arrêtée).</summary>
        public bool Termine { get; private set; }

        /// <summary>Le moteur tourne encore (il s'éteint quand la conductrice sort : plus de bruit de fond pendant l'exercice).</summary>
        public bool MoteurAllume => sonVoiture != null && sonVoiture.isPlaying;

        private Pose couchee;
        private float volumeMoteur = 1f;
        private Pose[] departsBadauds = new Pose[0];
        private Coroutine scene;
        private Coroutine clignotant;
        private Coroutine coupureMoteur;

        private void Awake()
        {
            if (victime != null) couchee = new Pose(victime.position, victime.rotation);
            if (sonVoiture != null) volumeMoteur = sonVoiture.volume;
            departsBadauds = new Pose[badauds.Length];
            for (int i = 0; i < badauds.Length; i++)
                if (badauds[i] != null) departsBadauds[i] = new Pose(badauds[i].transform.position, badauds[i].transform.rotation);
        }

        private void OnEnable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged += OnStepChanged;
        }

        private void OnDisable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
        }

        private void Start()
        {
            ScenarioManager scenario = ScenarioManager.Instance;
            if (scenario == null || scenario.CurrentStep == ScenarioStepId.Welcome) Reinitialiser();
            else Finir();
        }

        private void OnStepChanged(ScenarioStepId step)
        {
            foreach (GameObject objet in seulementALAccueil)
                if (objet != null) objet.SetActive(step == ScenarioStepId.Welcome);
            if (step == ScenarioStepId.Welcome) Reinitialiser();
            else if (step == ScenarioStepId.SecureArea && !Termine && scene == null) scene = StartCoroutine(Scene());
            else if (!Termine) Finir(); // Étape sautée : on passe directement à « après l'accident »
        }

        // --- Avant l'accident ---

        /// <summary>Piéton debout sur le trottoir, voiture au loin, personne autour.</summary>
        public void Reinitialiser()
        {
            if (scene != null) StopCoroutine(scene);
            scene = null;
            Termine = false;
            ArreterClignotant();
            if (coupureMoteur != null) StopCoroutine(coupureMoteur);
            coupureMoteur = null;
            if (sonVoiture != null)
            {
                sonVoiture.Stop();
                sonVoiture.volume = volumeMoteur;
                sonVoiture.pitch = 1f;
            }

            if (victime != null && departVictime != null)
            {
                Vector3 pied = departVictime.position;
                if (marcheVictime != null) marcheVictime.PlaceAt(pied, Debout());
                else victime.SetPositionAndRotation(pied, Debout());
            }
            if (voiture != null && departVoiture != null) voiture.SetPositionAndRotation(departVoiture.position, departVoiture.rotation);
            if (conducteur != null)
            {
                if (bulleConducteur != null) bulleConducteur.Masquer();
                conducteur.gameObject.SetActive(false);
            }
            for (int i = 0; i < badauds.Length; i++)
            {
                if (badauds[i] == null) continue;
                badauds[i].gameObject.SetActive(true);
                badauds[i].PlaceAt(departsBadauds[i].position, departsBadauds[i].rotation);
            }
        }

        // Debout, prête à tomber en arrière : elle regarde à l'opposé de sa tête couchée
        private Quaternion Debout()
        {
            Vector3 tete = Vector3.ProjectOnPlane(couchee.rotation * Vector3.up, Vector3.up);
            if (tete.sqrMagnitude < 0.0001f) tete = Vector3.back;
            return Quaternion.LookRotation(-tete.normalized, Vector3.up);
        }

        // --- L'accident ---

        private IEnumerator Scene()
        {
            // Le piéton traverse : ses pieds iront exactement où ils seront une fois couché
            Vector3 impact = new Vector3(couchee.position.x, departVictime.position.y, couchee.position.z);
            float dureeMarche = Vector3.Distance(departVictime.position, impact) / Mathf.Max(0.1f, vitesseVictime);
            if (marcheVictime != null) marcheVictime.WalkTo(new[] { impact }, null, vitesseVictime);

            // La voiture part pour toucher le piéton quand il arrive sur la chaussée
            Vector3 depart = departVoiture.position, arret = arretVoiture.position;
            Vector3 sens = (arret - depart).normalized;
            float distanceChoc = Vector3.Dot(impact - depart, sens) - demiLongueurVoiture;
            float distanceArret = Vector3.Distance(depart, arret);
            float dureeAvantChoc = distanceChoc / vitesseVoiture;
            float attente = Mathf.Max(0f, dureeMarche - dureeAvantChoc - 0.15f);
            yield return new WaitForSeconds(attente);

            Jouer(sonVoiture, SonsSynthetiques.Moteur, true);
            float parcouru = 0f;
            bool crisse = false;
            while (parcouru < distanceChoc)
            {
                parcouru = Mathf.Min(distanceChoc, parcouru + vitesseVoiture * Time.deltaTime);
                voiture.position = depart + sens * parcouru;
                if (!crisse && distanceChoc - parcouru < vitesseVoiture * 0.6f)
                {
                    crisse = true;
                    Jouer(sonImpact, SonsSynthetiques.Crissement, false); // Il freine trop tard
                }
                yield return null;
            }

            // Le choc : le piéton bascule en arrière, la voiture freine jusqu'à l'arrêt
            Jouer(sonImpact, SonsSynthetiques.Choc, false);
            if (marcheVictime != null) marcheVictime.Stop();
            StartCoroutine(Chute());
            float restant = Mathf.Max(0.5f, distanceArret - distanceChoc);
            float vitesse = vitesseVoiture * 0.7f;
            float freinage = vitesse * vitesse / (2f * restant);
            while (vitesse > 0.05f)
            {
                vitesse = Mathf.Max(0f, vitesse - freinage * Time.deltaTime);
                parcouru = Mathf.Min(distanceArret, parcouru + vitesse * Time.deltaTime);
                voiture.position = depart + sens * parcouru;
                if (sonVoiture != null) sonVoiture.pitch = 0.6f + 0.4f * vitesse / vitesseVoiture;
                yield return null;
            }
            voiture.SetPositionAndRotation(arret, arretVoiture.rotation);
            if (sonVoiture != null) sonVoiture.volume = volumeMoteur * 0.5f; // Moteur au ralenti
            clignotant = StartCoroutine(Clignoter());

            yield return new WaitForSeconds(1.2f);
            Temoins();
            CouperMoteur(); // La conductrice coupe le moteur en sortant
            Termine = true;
            scene = null;
        }

        // Le moteur s'éteint doucement (le son baisse et ralentit) : sinon il ronronnerait pendant tout l'exercice
        private void CouperMoteur()
        {
            if (sonVoiture == null || !sonVoiture.isPlaying || coupureMoteur != null) return;
            coupureMoteur = StartCoroutine(Eteindre(sonVoiture, 1.2f));
        }

        private IEnumerator Eteindre(AudioSource source, float duree)
        {
            float volume = source.volume, regime = source.pitch;
            for (float t = 0f; t < duree; t += Time.deltaTime)
            {
                float k = t / duree;
                source.volume = Mathf.Lerp(volume, 0f, k);
                source.pitch = Mathf.Lerp(regime, 0.4f, k);
                yield return null;
            }
            source.Stop();
            source.volume = volumeMoteur;
            source.pitch = 1f;
            coupureMoteur = null;
        }

        // Bascule en arrière autour des pieds, de plus en plus vite (comme une chute), jusqu'à la pose couchée
        private IEnumerator Chute()
        {
            const float duree = 0.6f;
            Vector3 pied = victime.position;
            Quaternion debout = Debout();
            for (float t = 0f; t < duree; t += Time.deltaTime)
            {
                float k = (t / duree) * (t / duree);
                victime.SetPositionAndRotation(Vector3.Lerp(pied, couchee.position, k), Quaternion.Slerp(debout, couchee.rotation, k));
                yield return null;
            }
            victime.SetPositionAndRotation(couchee.position, couchee.rotation);
        }

        // --- Après l'accident ---

        /// <summary>Tout de suite dans l'état « après l'accident ».</summary>
        public void Finir()
        {
            if (scene != null) StopCoroutine(scene);
            scene = null;
            if (marcheVictime != null) marcheVictime.Stop();
            if (victime != null) victime.SetPositionAndRotation(couchee.position, couchee.rotation);
            if (voiture != null && arretVoiture != null) voiture.SetPositionAndRotation(arretVoiture.position, arretVoiture.rotation);
            if (clignotant == null) clignotant = StartCoroutine(Clignoter());
            Temoins();
            CouperMoteur(); // Accident interrompu en route : le moteur ne doit pas tourner en boucle
            for (int i = 0; i < badauds.Length; i++)
            {
                if (badauds[i] == null || i >= placesBadauds.Length || placesBadauds[i] == null) continue;
                badauds[i].PlaceAt(placesBadauds[i].position, placesBadauds[i].rotation);
                if (victime != null) badauds[i].FaceTowards(couchee.position);
            }
            Termine = true;
        }

        // La conductrice sort, choquée ; les passants s'approchent du trottoir
        private void Temoins()
        {
            if (conducteur != null && placeConducteur != null && !conducteur.gameObject.activeSelf)
            {
                conducteur.gameObject.SetActive(true);
                conducteur.PlaceAt(placeConducteur.position, placeConducteur.rotation);
                conducteur.FaceTowards(couchee.position);
                if (bulleConducteur != null) bulleConducteur.Dire(repliqueConducteur, 6f);
            }
            for (int i = 0; i < badauds.Length; i++)
            {
                if (badauds[i] == null || i >= placesBadauds.Length || placesBadauds[i] == null || badauds[i].IsWalking) continue;
                ProceduralWalker badaud = badauds[i];
                // Par le portail (pas à travers la grille) ; chacun un peu sur son côté pour ne pas se rentrer dedans
                float decalage = i % 2 == 0 ? -0.35f : 0.35f;
                badaud.WalkTo(Chemin(badaud.transform.position, placesBadauds[i].position, decalage), () => badaud.FaceTowards(couchee.position));
            }
        }

        /// <summary>
        /// Le chemin de « depuis » à « vers » : par le milieu du portail si l'un est dans le parc et l'autre dans la rue
        /// (la grille et le mur ne se traversent pas), sinon tout droit. « decalage » : de côté dans le portail (m).
        /// </summary>
        public Vector3[] Chemin(Vector3 depuis, Vector3 vers, float decalage = 0f)
        {
            if (entreePortail == null || sortiePortail == null) return new[] { vers };
            Vector3 dehors = Vector3.ProjectOnPlane(sortiePortail.position - entreePortail.position, Vector3.up);
            if (dehors.sqrMagnitude < 0.0001f) return new[] { vers };
            dehors.Normalize();
            Vector3 milieu = (entreePortail.position + sortiePortail.position) * 0.5f;
            float a = Vector3.Dot(depuis - milieu, dehors), b = Vector3.Dot(vers - milieu, dehors);
            Vector3 cote = Vector3.Cross(Vector3.up, dehors) * decalage;
            if (a < 0f && b > 0f) return new[] { entreePortail.position + cote, sortiePortail.position + cote, vers };
            if (a > 0f && b < 0f) return new[] { sortiePortail.position + cote, entreePortail.position + cote, vers };
            return new[] { vers };
        }

        private IEnumerator Clignoter()
        {
            bool allume = false;
            while (true)
            {
                allume = !allume;
                foreach (GameObject feu in feuxDetresse)
                    if (feu != null) feu.SetActive(allume);
                yield return new WaitForSeconds(0.45f);
            }
        }

        private void ArreterClignotant()
        {
            if (clignotant != null) StopCoroutine(clignotant);
            clignotant = null;
            foreach (GameObject feu in feuxDetresse)
                if (feu != null) feu.SetActive(false);
        }

        private static void Jouer(AudioSource source, AudioClip clip, bool boucle)
        {
            if (source == null || clip == null) return;
            source.loop = boucle;
            source.pitch = 1f;
            if (boucle)
            {
                source.clip = clip;
                source.Play();
            }
            else source.PlayOneShot(clip);
        }

        [ContextMenu("Test : rejouer l'accident")]
        private void TestAccident()
        {
            Reinitialiser();
            scene = StartCoroutine(Scene());
        }
    }
}
