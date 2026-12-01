using UnityEngine;

namespace PremiersGestes.Interface
{
    /// <summary>
    /// Tourne l'objet (un texte, un petit écran) vers le joueur, seulement à l'horizontale :
    /// il reste toujours lisible, où que le joueur se place.
    /// </summary>
    public class FaceAuJoueur : MonoBehaviour
    {
        [Tooltip("La caméra du joueur. Vide = la caméra principale (Main Camera).")]
        public Transform cameraJoueur;

        [Tooltip("Tourner seulement à l'horizontale (panneaux). Décoché : face au joueur dans toutes les directions (écran de montre).")]
        public bool horizontalSeulement = true;

        private void LateUpdate()
        {
            Transform cam = cameraJoueur;
            if (cam == null && Camera.main != null) cam = Camera.main.transform;
            if (cam == null) return;

            Vector3 direction = transform.position - cam.position;
            if (horizontalSeulement) direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(direction); // Le texte se lit depuis la caméra
        }
    }
}
