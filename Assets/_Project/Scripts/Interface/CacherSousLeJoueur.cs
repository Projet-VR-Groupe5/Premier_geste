using UnityEngine;

namespace PremiersGestes.Interface
{
    /// <summary>
    /// Pour un disque de téléportation : il disparaît quand le joueur est dessus (sinon on a une grosse tache de couleur
    /// sous les yeux quand on se penche vers la victime), et réapparaît quand il s'en éloigne.
    /// On peut toujours viser le disque pour s'y téléporter : seul l'affichage est caché.
    /// </summary>
    public class CacherSousLeJoueur : MonoBehaviour
    {
        [Tooltip("La caméra du joueur. Vide = la caméra principale.")]
        public Transform tete;

        [Tooltip("Distance au centre du disque (à plat, en mètres) en dessous de laquelle il est caché.")]
        public float rayon = 0.6f;

        private Renderer[] rendus;

        private void Awake()
        {
            rendus = GetComponentsInChildren<Renderer>(true);
        }

        private void LateUpdate()
        {
            if (tete == null && Camera.main != null) tete = Camera.main.transform;
            if (tete == null) return;
            Vector3 ecart = tete.position - transform.position;
            ecart.y = 0f;
            bool visible = ecart.sqrMagnitude > rayon * rayon;
            foreach (Renderer rendu in rendus)
                if (rendu != null && rendu.transform == transform && rendu.enabled != visible) rendu.enabled = visible;
        }

        /// <summary>Le disque est-il affiché ?</summary>
        public bool Visible
        {
            get
            {
                Renderer rendu = GetComponent<Renderer>();
                return rendu == null || rendu.enabled;
            }
        }
    }
}
