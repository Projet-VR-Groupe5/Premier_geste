using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace PremiersGestes.Scenario
{
    /// <summary>
    /// Quand le joueur marche au joystick gauche, ses pieds restent au niveau du sol : il ne peut plus « s'envoler ».
    /// Pourquoi : la gravité est coupée (le parc n'a pas de sol solide partout). En marchant contre un obstacle bas
    /// (la victime, le DEA, un trottoir…), le CharacterController montait dessus et ne redescendait jamais :
    /// quelques pas, et le joueur se retrouvait plusieurs mètres en l'air.
    /// Seule la marche est retenue : la téléportation et les changements de place du scénario gardent leur hauteur.
    /// </summary>
    [DefaultExecutionOrder(1000)] // Après les déplacements de l'image
    public class GarderAuSol : MonoBehaviour
    {
        [Tooltip("Le joueur. Vide = celui de la scène.")]
        public XROrigin origine;

        [Tooltip("Les déplacements « marche » (Dynamic / Continuous Move Provider). Vide = ceux de la scène.")]
        public LocomotionProvider[] marche;

        [Tooltip("Pour le test automatique : faire comme si le joueur marchait.")]
        public bool forcerMarche;

        /// <summary>La hauteur du sol sous le joueur (Y de l'XR Origin) quand il a commencé à marcher.</summary>
        public float Sol { get; private set; }

        /// <summary>Nombre de fois où le joueur a été ramené au sol (il montait sur un obstacle).</summary>
        public int Corrections { get; private set; }

        private void Awake()
        {
            if (origine == null) origine = GetComponent<XROrigin>();
            if (origine == null) origine = FindAnyObjectByType<XROrigin>();
            if (marche == null || marche.Length == 0)
            {
                var liste = new System.Collections.Generic.List<LocomotionProvider>();
                foreach (LocomotionProvider p in FindObjectsByType<LocomotionProvider>(FindObjectsInactive.Include))
                {
                    string nom = p.GetType().Name;
                    if (nom == "DynamicMoveProvider" || nom == "ContinuousMoveProvider") liste.Add(p);
                }
                marche = liste.ToArray();
            }
            if (origine != null) Sol = origine.transform.position.y;
        }

        private void LateUpdate()
        {
            if (origine == null) return;
            Transform t = origine.transform;
            if (!EnTrainDeMarcher())
            {
                Sol = t.position.y; // Téléportation, changement de place : la nouvelle hauteur est la bonne
                return;
            }
            if (Mathf.Abs(t.position.y - Sol) < 0.001f) return;
            t.position = new Vector3(t.position.x, Sol, t.position.z);
            Physics.SyncTransforms(); // Le CharacterController prend sa place tout de suite
            Corrections++;
        }

        private bool EnTrainDeMarcher()
        {
            if (forcerMarche) return true;
            if (marche == null) return false;
            foreach (LocomotionProvider p in marche)
                if (p != null && p.isActiveAndEnabled && p.isLocomotionActive) return true;
            return false;
        }
    }
}
