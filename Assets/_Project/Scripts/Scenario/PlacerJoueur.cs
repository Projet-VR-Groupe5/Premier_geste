using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.UI;

namespace PremiersGestes.Scenario
{
    /// <summary>
    /// Amène le joueur au bon endroit au bon moment :
    /// - « Commencer » (ou « Recommencer » après le bilan) : dans le parc, près du portail, tourné vers la rue,
    ///   à une dizaine de mètres du passage piéton. Il voit l'accident se produire devant lui.
    /// - Retour à l'accueil : à son point de départ, devant la zone d'entraînement.
    /// Un court fondu au noir évite le « saut » d'image (plus confortable dans le casque).
    /// </summary>
    public class PlacerJoueur : MonoBehaviour
    {
        [Tooltip("Le joueur (XR Origin). Vide = celui de la scène.")]
        public XROrigin origine;

        [Tooltip("Où il se trouve quand le scénario commence (près de l'accident, tourné vers la rue).")]
        public Transform pointScenario;

        [Tooltip("Le point « près de la victime » (à genoux à côté de sa poitrine), pour le bouton de la montre.")]
        public Transform pointVictime;

        [Tooltip("Le centre de la poitrine de la victime : le joueur s'y retrouve tourné.")]
        public Transform poitrine;

        [Tooltip("Durée du fondu au noir, dans chaque sens (en secondes).")]
        [Range(0f, 1f)]
        public float dureeFondu = 0.25f;

        private Pose accueil;
        private bool accueilConnu;
        private ScenarioStepId? precedente;
        private CanvasGroup voile;
        private Coroutine deplacement;

        /// <summary>Un fondu au noir est en cours (le joueur change de place).</summary>
        public bool EnDeplacement => deplacement != null;

        private void Awake()
        {
            if (origine == null) origine = FindAnyObjectByType<XROrigin>();
            if (origine != null)
            {
                accueil = new Pose(origine.transform.position, origine.transform.rotation);
                accueilConnu = true;
            }
        }

        private void OnEnable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged += OnStepChanged;
        }

        private void OnDisable()
        {
            if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
            if (voile != null) voile.alpha = 0f; // Jamais d'écran noir qui reste
            deplacement = null;
        }

        private void OnStepChanged(ScenarioStepId step)
        {
            bool nouvellePartie = step == ScenarioStepId.SecureArea
                                  && (!precedente.HasValue || precedente == ScenarioStepId.Welcome || precedente == ScenarioStepId.End);
            bool retourAccueil = step == ScenarioStepId.Welcome && precedente.HasValue && precedente != ScenarioStepId.Welcome;
            precedente = step;

            if (nouvellePartie && pointScenario != null)
                Aller(pointScenario.position, pointScenario.forward);
            else if (retourAccueil && accueilConnu)
                Aller(accueil.position, accueil.rotation * Vector3.forward);
        }

        /// <summary>
        /// Bouton « Près de la victime » de la montre : le joueur se retrouve à genoux à côté d'elle, tourné vers sa poitrine
        /// (utile avec les vraies mains : sans manette, on ne peut pas se téléporter).
        /// </summary>
        public void AllerPresDeLaVictime()
        {
            if (pointVictime == null) return;
            Vector3 regard = poitrine != null ? poitrine.position - pointVictime.position : pointVictime.forward;
            Aller(pointVictime.position, regard);
        }

        /// <summary>
        /// Fondu au noir, le joueur est placé (pieds au point « sol », regard vers « regard »), puis l'image revient.
        /// <paramref name="dansLeNoir"/> (facultatif) : ce qu'on change pendant que l'écran est noir ;
        /// <paramref name="pause"/> : combien de temps l'écran reste noir (en secondes).
        /// </summary>
        public void Aller(Vector3 sol, Vector3 regard, System.Action dansLeNoir = null, float pause = 0f)
        {
            if (origine == null) return;
            if (deplacement != null) StopCoroutine(deplacement);
            deplacement = isActiveAndEnabled && dureeFondu > 0f ? StartCoroutine(AvecFondu(sol, regard, dansLeNoir, pause)) : null;
            if (deplacement != null) return;
            dansLeNoir?.Invoke();
            Placer(sol, regard);
        }

        private IEnumerator AvecFondu(Vector3 sol, Vector3 regard, System.Action dansLeNoir, float pause)
        {
            yield return Fondu(1f);
            dansLeNoir?.Invoke();
            Placer(sol, regard);
            if (pause > 0f) yield return new WaitForSecondsRealtime(pause);
            yield return null; // Une image dans le noir à la nouvelle place
            yield return Fondu(0f);
            deplacement = null;
        }

        /// <summary>
        /// Place le joueur : sa tête au-dessus du point « sol », son regard dans la direction « regard ».
        /// Ses pieds restent au niveau du sol du point (la hauteur de sa tête ne change pas).
        /// </summary>
        public void Placer(Vector3 sol, Vector3 regard)
        {
            if (origine == null || origine.Camera == null) return;
            regard = Vector3.ProjectOnPlane(regard, Vector3.up);
            if (regard.sqrMagnitude > 0.001f) origine.MatchOriginUpCameraForward(Vector3.up, regard.normalized);

            Vector3 tete = origine.Camera.transform.position;
            float hauteurTete = tete.y - origine.transform.position.y;
            origine.MoveCameraToWorldLocation(new Vector3(sol.x, sol.y + hauteurTete, sol.z));
            Physics.SyncTransforms(); // Le CharacterController du joueur prend sa nouvelle place tout de suite
        }

        // --- Fondu au noir : un écran noir collé devant les yeux (canvas enfant de la caméra) ---

        private IEnumerator Fondu(float cible)
        {
            CanvasGroup groupe = Voile();
            if (groupe == null) yield break;
            float depart = groupe.alpha;
            for (float t = 0f; t < dureeFondu; t += Time.unscaledDeltaTime)
            {
                groupe.alpha = Mathf.Lerp(depart, cible, t / dureeFondu);
                yield return null;
            }
            groupe.alpha = cible;
        }

        private CanvasGroup Voile()
        {
            if (voile != null) return voile;
            if (origine == null || origine.Camera == null) return null;

            var objet = new GameObject("FonduNoir", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            objet.transform.SetParent(origine.Camera.transform, false);
            objet.transform.localPosition = new Vector3(0f, 0f, 0.12f); // Plus loin que le plan de coupe proche (1 cm)
            objet.transform.localRotation = Quaternion.identity;
            objet.transform.localScale = Vector3.one * 0.001f;
            var rect = (RectTransform)objet.transform;
            rect.sizeDelta = new Vector2(2000f, 2000f); // 2 m × 2 m à 12 cm des yeux : tout le champ de vision
            var canvas = objet.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 32000; // Par-dessus les autres panneaux

            var noir = new GameObject("Noir", typeof(RectTransform), typeof(Image));
            noir.transform.SetParent(objet.transform, false);
            var rectNoir = (RectTransform)noir.transform;
            rectNoir.anchorMin = Vector2.zero;
            rectNoir.anchorMax = Vector2.one;
            rectNoir.offsetMin = rectNoir.offsetMax = Vector2.zero;
            var image = noir.GetComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;

            voile = objet.GetComponent<CanvasGroup>();
            voile.alpha = 0f;
            voile.interactable = false;
            voile.blocksRaycasts = false;
            return voile;
        }
    }
}
