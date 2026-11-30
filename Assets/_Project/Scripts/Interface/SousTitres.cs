using System.Collections;
using TMPro;
using UnityEngine;

namespace PremiersGestes.Interface
{
    /// <summary>
    /// Affiche les répliques d'un personnage ou d'un appareil (répartiteur du 911, passant, ambulancier)
    /// dans une bulle au-dessus de lui. Les répliques remplacent ou accompagnent la voix :
    /// un petit bip signale chaque nouvelle réplique.
    /// Adapté de la version de la copie du projet (23 novembre).
    /// </summary>
    public class SousTitres : MonoBehaviour
    {
        [Tooltip("Le texte de la bulle. Vide = le premier texte enfant.")]
        public TMP_Text texte;

        [Tooltip("Nom affiché devant la réplique (ex. « 911 »). Vide = aucun.")]
        public string personnage;

        public bool sonNouvelleReplique = true;

        private Coroutine masquage;

        private void Awake()
        {
            if (texte == null) texte = GetComponentInChildren<TMP_Text>(true);
            Masquer();
        }

        /// <summary>Affiche une réplique ; elle disparaît après <paramref name="secondes"/> s (0 = reste affichée).</summary>
        public void Dire(string replique, float secondes = 0f)
        {
            if (texte == null) return;
            texte.gameObject.SetActive(true);
            texte.text = string.IsNullOrEmpty(personnage) ? replique : $"<b>{personnage} :</b> {replique}";
            if (sonNouvelleReplique) AudioSource.PlayClipAtPoint(SonsSynthetiques.Bip, transform.position, 0.4f);

            if (masquage != null) StopCoroutine(masquage);
            masquage = secondes > 0f && isActiveAndEnabled ? StartCoroutine(MasquerApres(secondes)) : null;
        }

        public void Masquer()
        {
            if (masquage != null) StopCoroutine(masquage);
            masquage = null;
            if (texte != null)
            {
                texte.text = "";
                texte.gameObject.SetActive(false);
            }
        }

        private IEnumerator MasquerApres(float secondes)
        {
            yield return new WaitForSeconds(secondes);
            masquage = null;
            Masquer();
        }
    }
}
