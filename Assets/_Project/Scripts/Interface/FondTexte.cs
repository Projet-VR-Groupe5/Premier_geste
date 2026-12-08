using TMPro;
using UnityEngine;

namespace PremiersGestes.Interface
{
    /// <summary>
    /// Fond sombre et semi-transparent derrière un texte (sous-titres du 911).
    /// Il prend la taille du texte affiché, plus une petite marge, et disparaît avec lui.
    /// Vidéo du 7 décembre : les sous-titres jaunes, sans fond, se lisaient mal sur la route.
    /// </summary>
    [DefaultExecutionOrder(300)] // Après le placement des sous-titres et FaceAuJoueur
    public class FondTexte : MonoBehaviour
    {
        [Tooltip("Le texte à souligner. Vide = le premier texte enfant.")]
        public TMP_Text texte;

        [Tooltip("Matériau du fond (PremiersGestes/FondSurTout : dessiné par-dessus le décor).")]
        public Material materiau;

        [Tooltip("Marge autour du texte, en mètres (largeur, hauteur).")]
        public Vector2 marge = new Vector2(0.03f, 0.02f);

        private Transform fond;
        private string dernierTexte;

        /// <summary>Vrai quand le fond est affiché derrière le texte.</summary>
        public bool Visible => fond != null && fond.gameObject.activeInHierarchy;

        /// <summary>Le fond (un quad enfant du texte), pour les vérifications.</summary>
        public Transform Fond => fond;

        private void Awake()
        {
            if (texte == null) texte = GetComponentInChildren<TMP_Text>(true);
            Creer();
        }

        private void Creer()
        {
            if (fond != null || texte == null || materiau == null) return;
            Transform existant = texte.transform.Find("Fond");
            if (existant != null) { fond = existant; return; }

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Fond";
            Collider collision = quad.GetComponent<Collider>();
            if (collision != null) Destroy(collision);
            quad.layer = texte.gameObject.layer;
            quad.transform.SetParent(texte.transform, false);
            MeshRenderer rendu = quad.GetComponent<MeshRenderer>();
            rendu.sharedMaterial = materiau;
            rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rendu.receiveShadows = false;
            fond = quad.transform;
            fond.localScale = Vector3.zero;
        }

        private void LateUpdate()
        {
            if (fond == null) { Creer(); if (fond == null) return; }
            // Le fond est un enfant du texte : il se cache avec lui. Texte vide = pas de fond.
            bool montrer = texte.gameObject.activeInHierarchy && !string.IsNullOrEmpty(texte.text);
            if (fond.gameObject.activeSelf != montrer) fond.gameObject.SetActive(montrer);
            if (!montrer) { dernierTexte = null; return; }

            if (texte.text != dernierTexte)
            {
                texte.ForceMeshUpdate();
                dernierTexte = texte.text;
            }
            Bounds limites = texte.textBounds;
            if (limites.size.x <= 0f || limites.size.y <= 0f) { fond.localScale = Vector3.zero; return; }
            fond.localPosition = new Vector3(limites.center.x, limites.center.y, 0.003f);
            fond.localRotation = Quaternion.identity;
            fond.localScale = new Vector3(limites.size.x + 2f * marge.x, limites.size.y + 2f * marge.y, 1f);
        }
    }
}
