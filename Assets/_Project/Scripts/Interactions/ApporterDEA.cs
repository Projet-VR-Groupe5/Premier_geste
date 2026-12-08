using PremiersGestes.Scenario;
using UnityEngine;

namespace PremiersGestes.Interactions
{
    /// <summary>
    /// Déplace le défibrillateur (modèle + électrodes, bouton Choc et écran) :
    /// - le poser à côté de la victime (Apporter) ;
    /// - le faire suivre un point, quand un passant ou le joueur le porte (Porter) ;
    /// - le poser par terre là où le joueur le lâche (PoserIci).
    /// Sans passant dans la scène, le DEA est apporté tout seul au début de l'étape DEA.
    /// Au retour à l'accueil, il retourne à sa place (script ObjetReinitialisable).
    /// </summary>
    public class ApporterDEA : MonoBehaviour
    {
        [Tooltip("Le modèle 3D du DEA.")]
        public Transform modeleDEA;

        [Tooltip("Les électrodes, le bouton Choc et l'écran (objet DEAInteractif).")]
        public Transform piecesDEA;

        [Tooltip("Où poser le DEA, à côté de la victime.")]
        public Transform positionCible;

        [Tooltip("Vrai : le DEA arrive tout seul au début de l'étape DEA. Faux : c'est le passant qui l'apporte.")]
        public bool apporterAutomatiquement = true;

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
            if (step == ScenarioStepId.Aed && apporterAutomatiquement) Apporter();
        }

        /// <summary>Pose le DEA, au sol, à côté de la victime.</summary>
        public void Apporter()
        {
            if (modeleDEA == null || positionCible == null) return;
            Deplacer(positionCible.position);
            PoserAuSol();
            Debug.Log("[DEA] Le défibrillateur est posé à côté de la victime.");
        }

        /// <summary>Le DEA suit ce point (le passant le porte devant lui, ou le joueur à la main).</summary>
        public void Porter(Vector3 point)
        {
            if (modeleDEA == null) return;
            Vector3 deplacement = point - Centre(modeleDEA);
            modeleDEA.position += deplacement;
            if (piecesDEA != null) piecesDEA.position += deplacement;
        }

        /// <summary>
        /// Le DEA est posé à côté de la victime (à moins d'un mètre de sa place, au sol) :
        /// on peut prendre les électrodes.
        /// </summary>
        public bool ACoteDeLaVictime
        {
            get
            {
                if (modeleDEA == null || positionCible == null) return true;
                Bounds forme = Limites(modeleDEA);
                Vector3 ecart = forme.center - positionCible.position;
                ecart.y = 0f;
                return ecart.magnitude < 1f && forme.min.y < positionCible.position.y + 0.3f;
            }
        }

        /// <summary>La boîte qui englobe le DEA (pour savoir où est son dessus, sa poignée).</summary>
        public Bounds Forme => modeleDEA != null ? Limites(modeleDEA) : new Bounds(transform.position, Vector3.zero);

        /// <summary>Le joueur lâche le DEA loin de la victime : il tombe au sol, sous le point où il était.</summary>
        public void PoserIci(Vector3 point)
        {
            if (modeleDEA == null) return;
            Porter(point);
            Bounds forme = Limites(modeleDEA);
            float sol = positionCible != null ? positionCible.position.y : forme.min.y;
            // Le sol sous le DEA (on ne compte pas le DEA lui-même, ni les poignées et zones à attraper)
            RaycastHit[] touches = Physics.RaycastAll(forme.center + Vector3.up * 0.5f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore);
            float plusPres = float.MaxValue;
            foreach (RaycastHit touche in touches)
            {
                Transform t = touche.collider.transform;
                if (t.IsChildOf(modeleDEA) || (piecesDEA != null && t.IsChildOf(piecesDEA)) || touche.collider.GetComponentInParent<Poignee>() != null) continue;
                if (touche.point.y > forme.min.y + 0.05f) continue; // Au-dessus du dessous du DEA : c'est la main, la borne… pas le sol
                if (touche.distance >= plusPres) continue;
                plusPres = touche.distance;
                sol = touche.point.y;
            }
            float ecart = sol + 0.005f - forme.min.y;
            modeleDEA.position += Vector3.up * ecart;
            if (piecesDEA != null) piecesDEA.position += Vector3.up * ecart;
            Debug.Log("[DEA] Posé au sol, loin de la victime.");
        }

        private void Deplacer(Vector3 cible)
        {
            Vector3 deplacement = cible - Centre(modeleDEA);
            deplacement.y = 0f;
            modeleDEA.position += deplacement;
            if (piecesDEA != null) piecesDEA.position += deplacement;
        }

        // Le dessous du DEA sur le sol, à la hauteur du point de dépôt (au départ, il est sur l'étagère de sa borne)
        private void PoserAuSol()
        {
            float ecart = positionCible.position.y + 0.005f - Limites(modeleDEA).min.y;
            modeleDEA.position += Vector3.up * ecart;
            if (piecesDEA != null) piecesDEA.position += Vector3.up * ecart; // Électrodes et bouton restent dessus
        }

        private static Vector3 Centre(Transform objet) => Limites(objet).center;

        private static Bounds Limites(Transform objet)
        {
            Renderer[] rendus = objet.GetComponentsInChildren<Renderer>();
            if (rendus.Length == 0) return new Bounds(objet.position, Vector3.zero);
            Bounds limites = rendus[0].bounds;
            foreach (Renderer rendu in rendus) limites.Encapsulate(rendu.bounds);
            return limites;
        }

        [ContextMenu("Test : apporter le DEA")]
        private void TestApporter() => Apporter();
    }
}
