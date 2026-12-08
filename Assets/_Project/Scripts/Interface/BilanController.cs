using System.Collections.Generic;
using PremiersGestes.Interactions;
using PremiersGestes.Scenario;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PremiersGestes.Interface
{
    /// <summary>
    /// Écran de bilan, à placer sur le prefab PanneauBilan.
    /// - Caché pendant le scénario, il apparaît devant le joueur à l'étape Fin.
    /// - Affiche le temps total, le délai avant la 1re compression, une note en étoiles par étape,
    ///   la qualité des compressions, la chance de survie finale et un « Le savais-tu ? ».
    /// - « Recommencer » relance le scénario (sans l'entraînement), « Accueil » revient au début.
    /// Les textes et les boutons sont trouvés par leur nom : TexteTemps, TexteEtapes, TexteCompressions,
    /// TexteDemonstration, BoutonRecommencer, BoutonAccueil.
    /// </summary>
    public class BilanController : MonoBehaviour
    {
        [Tooltip("Ce qu'on affiche ou cache. Vide = le Canvas enfant de cet objet.")]
        public GameObject panneau;

        [Tooltip("La caméra du joueur. Vide = la caméra principale (Main Camera).")]
        public Transform cameraJoueur;

        [Tooltip("Distance entre le joueur et le bilan quand il apparaît (en mètres).")]
        [Range(0.8f, 3f)]
        public float distance = 1.3f;

        [Tooltip("Décalage sur le côté (en degrés, vers la gauche) : la scène reste visible devant le joueur (l'ambulancier qui masse).")]
        [Range(0f, 60f)]
        public float decalageCote = 10f;

        private static readonly string[] Faits =
        {
            "Le savais-tu ? Une RCR commencée tout de suite par un témoin peut doubler, voire tripler, les chances de survie.",
            "Le savais-tu ? Chaque minute sans RCR ni défibrillation réduit les chances de survie d'environ 10 %.",
            "Le savais-tu ? Un DEA analyse lui-même le cœur : il ne donne un choc que si c'est nécessaire.",
            "Le savais-tu ? On vise 100 à 120 compressions par minute, d'au moins 5 cm de profondeur."
        };

        private TMP_Text texteTemps;
        private TMP_Text texteEtapes;
        private TMP_Text texteCompressions;
        private TMP_Text texteDemonstration;
        private CompteurCompressions compteur;

        private readonly Dictionary<ScenarioStepId, float> durees = new Dictionary<ScenarioStepId, float>();
        private float debut = -1f;
        private float fin = -1f; // Le choc du DEA : le chronomètre s'arrête (la suite, c'est l'évacuation)
        private float debutEtape;
        private int recommencements;
        private ScenarioStepId? derniereEtape;

        private void Awake()
        {
            if (panneau == null)
            {
                Canvas canvas = GetComponentInChildren<Canvas>(true);
                panneau = canvas != null ? canvas.gameObject : gameObject;
            }

            texteTemps = TrouverTexte("TexteTemps");
            texteEtapes = TrouverTexte("TexteEtapes");
            texteCompressions = TrouverTexte("TexteCompressions");
            texteDemonstration = TrouverTexte("TexteDemonstration");
            Relier("BoutonRecommencer", Rejouer);
            Relier("BoutonAccueil", RetourAccueil);
            compteur = FindAnyObjectByType<CompteurCompressions>();

            if (panneau != gameObject)
                panneau.SetActive(false); // Caché jusqu'à la fin du scénario
        }

        private void OnEnable()
        {
            if (ScenarioManager.Instance != null)
                ScenarioManager.Instance.StepChanged += OnStepChanged;
        }

        private void OnDisable()
        {
            if (ScenarioManager.Instance != null)
                ScenarioManager.Instance.StepChanged -= OnStepChanged;
        }

        private void OnStepChanged(ScenarioStepId step)
        {
            // Temps passé dans l'étape qu'on quitte (ou qu'on recommence)
            if (derniereEtape.HasValue && NomsEtapes.EstEtapeDeSecours(derniereEtape.Value))
            {
                durees.TryGetValue(derniereEtape.Value, out float dejaPasse);
                durees[derniereEtape.Value] = dejaPasse + (Time.time - debutEtape);
            }
            debutEtape = Time.time;

            // Nouvelle partie : retour à l'accueil, ou on rejoue après le bilan
            if (step == ScenarioStepId.Welcome || derniereEtape == ScenarioStepId.End)
            {
                debut = -1f;
                recommencements = 0;
                durees.Clear();
            }

            bool pendantLeScenario = NomsEtapes.EstEtapeDeSecours(step);
            if (pendantLeScenario && derniereEtape == step) recommencements++; // « Recommencer l'étape »
            if (pendantLeScenario && debut < 0f) debut = Time.time;            // Le chronomètre démarre

            derniereEtape = step;

            if (step == ScenarioStepId.End)
            {
                fin = Time.time;
                // La nouvelle fin : le bilan attend que le joueur soit monté dans l'ambulance (Evacuation l'affiche)
                if (!PremiersGestes.Characters.Evacuation.AttendLaFin) Afficher();
                else if (panneau != gameObject) panneau.SetActive(false);
            }
            else if (panneau != gameObject)
                panneau.SetActive(false);
        }

        private void Afficher()
        {
            float total = debut < 0f ? 0f : (fin > debut ? fin : Time.time) - debut;
            string ligneTemps = $"Temps total : {Duree(total)}";
            if (compteur != null && compteur.PremiereCompression > 0f && debut > 0f)
                ligneTemps += $"\n1re compression après {Duree(compteur.PremiereCompression - debut)}";
            Ecrire(texteTemps, ligneTemps);

            GifleVisage gifles = FindAnyObjectByType<GifleVisage>();
            Ecrire(texteEtapes,
                $"Sécuriser {Etoiles(NoteTemps(ScenarioStepId.SecureArea, 15f, 30f))}   " +
                $"Vérifier {Etoiles(NoteTemps(ScenarioStepId.CheckVictim, 15f, 30f))}   " +
                $"Alerter {Etoiles(NoteTemps(ScenarioStepId.CallForHelp, 40f, 70f))}\n" +
                $"RCR {Etoiles(NoteRCR())}   " +
                $"DEA {Etoiles(NoteTemps(ScenarioStepId.Aed, 30f, 60f))}   " +
                $"Recommencements : {recommencements}" +
                (gifles != null && gifles.Nombre > 0 ? $"   Gifles : {gifles.Nombre}" : "")); // L'option pour s'amuser

            string ligneCompressions = compteur != null && compteur.Total > 0
                ? $"Compressions : {compteur.Bonnes} / {compteur.Total} bonnes, rythme moyen {compteur.RythmeMoyen:0} /min"
                : "Compressions : aucune mesure";
            if (ChanceSurvie.Instance != null)
                ligneCompressions += $"\nChance de survie de la victime : {ChanceSurvie.Instance.Texte}";
            Ecrire(texteCompressions, ligneCompressions);

            if (texteDemonstration != null)
            {
                texteDemonstration.gameObject.SetActive(true);
                string mode = ModeJeu.EstExamen ? "Mode Examen" : "Mode Guidé";
                texteDemonstration.text = $"{mode}\n{Faits[Random.Range(0, Faits.Length)]}";
            }

            foreach (TMP_Text texte in new[] { texteTemps, texteEtapes, texteCompressions, texteDemonstration })
            {
                if (texte == null) continue;
                texte.enableAutoSizing = true; // Les textes plus longs restent dans le panneau
                texte.fontSizeMin = 8f;
            }

            PlacerDevantLeJoueur();
            panneau.SetActive(true);
        }

        // 3 étoiles si l'étape est faite vite, 2 si c'est correct, 1 sinon
        private int NoteTemps(ScenarioStepId etape, float troisEtoiles, float deuxEtoiles)
        {
            if (!durees.TryGetValue(etape, out float duree)) return 1;
            return duree <= troisEtoiles ? 3 : duree <= deuxEtoiles ? 2 : 1;
        }

        // RCR : selon la part de bonnes compressions (profondeur et rythme)
        private int NoteRCR()
        {
            if (compteur == null || compteur.Total == 0) return 1;
            float part = compteur.Bonnes / (float)compteur.Total;
            return part >= 0.8f ? 3 : part >= 0.5f ? 2 : 1;
        }

        private static string Etoiles(int note)
        {
            note = Mathf.Clamp(note, 1, 3);
            return $"<color=#FFD54A>{new string('*', note)}</color><color=#666666>{new string('*', 3 - note)}</color>";
        }

        private static string Duree(float secondes)
        {
            secondes = Mathf.Max(0f, secondes);
            int minutes = Mathf.FloorToInt(secondes / 60f);
            int reste = Mathf.FloorToInt(secondes % 60f);
            return minutes > 0 ? $"{minutes} min {reste:00} s" : $"{reste} s";
        }

        /// <summary>Montre le bilan devant le joueur (à la toute fin : dans l'ambulance, après l'évacuation).</summary>
        public void Montrer()
        {
            if (ScenarioManager.Instance != null && ScenarioManager.Instance.CurrentStep == ScenarioStepId.End) Afficher();
        }

        /// <summary>Appelé par le compteur de RCR à la fin des compressions.</summary>
        public void AfficherCompressions(string resultat)
        {
            Ecrire(texteCompressions, $"Qualité des compressions : {resultat}");
        }

        public void Rejouer()
        {
            if (ScenarioManager.Instance != null)
                ScenarioManager.Instance.GoToStep(ScenarioStepId.SecureArea);
        }

        public void RetourAccueil()
        {
            if (ScenarioManager.Instance != null)
                ScenarioManager.Instance.BackToHome();
        }

        // Le bilan apparaît presque droit devant (10° sur le côté), un peu plus bas que le regard.
        // Vidéo du 7 décembre : à 35° et 1,5 m, il apparaissait coupé, en haut à gauche de la vue.
        private void PlacerDevantLeJoueur()
        {
            Transform cam = cameraJoueur;
            if (cam == null && Camera.main != null) cam = Camera.main.transform;
            if (cam == null) return;

            Vector3 devant = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
            if (devant.sqrMagnitude < 0.001f)
                devant = Vector3.ProjectOnPlane(cam.up, Vector3.up); // Le joueur regarde droit vers le bas
            devant = Quaternion.AngleAxis(-decalageCote, Vector3.up) * devant.normalized;

            Vector3 position = cam.position + devant * distance + Vector3.down * 0.2f;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(devant));
        }

        private static void Ecrire(TMP_Text texte, string contenu)
        {
            if (texte != null) texte.text = contenu;
        }

        private TMP_Text TrouverTexte(string nom)
        {
            foreach (TMP_Text texte in GetComponentsInChildren<TMP_Text>(true))
            {
                if (texte.name == nom) return texte;
            }
            Debug.LogWarning($"[Bilan] Texte « {nom} » introuvable.", this);
            return null;
        }

        private void Relier(string nom, UnityAction action)
        {
            foreach (Button bouton in GetComponentsInChildren<Button>(true))
            {
                if (bouton.name != nom) continue;
                bouton.onClick = new Button.ButtonClickedEvent();
                bouton.onClick.AddListener(action);
                return;
            }
            Debug.LogWarning($"[Bilan] Bouton « {nom} » introuvable.", this);
        }
    }
}
