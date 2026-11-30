using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using TMPro;
using UnityEngine;

/// <summary>
/// Affiche sur le panneau la consigne de l'étape en cours.
/// Écoute le ScenarioManager : le texte change tout seul à chaque étape.
/// </summary>
public class PanneauConsignesController : MonoBehaviour
{
    public TMP_Text texteConsigne;

    [Tooltip("Une consigne par étape, dans l'ordre : Accueil, Sécuriser, Vérifier, Alerter, RCR, DEA, Fin.")]
    [TextArea(2, 4)]
    public string[] consignesParEtape =
    {
        "Bienvenue ! Entraîne-toi : téléporte-toi, saisis un objet et appuie sur un bouton.",
        "Un piéton vient d'être renversé devant le parc. Avant d'approcher, vérifie que la zone est sûre : regarde la voiture et la circulation des deux côtés.",
        "Approche-toi sans déplacer la victime. Tape sur ses épaules et parle-lui fort : réagit-elle ? Respire-t-elle normalement ?",
        "Sors ton téléphone de ta poche de poitrine et appelle le 911. Envoie aussi un passant chercher le DEA.",
        "Commence les compressions : appuie fort et vite au centre de la poitrine.",
        "Pose les électrodes du DEA et suis ses instructions.",
        "Les ambulanciers arrivent. Bravo ! Regarde ton bilan."
    };

    private void OnEnable()
    {
        if (ScenarioManager.Instance == null) return; // Pas de scénario (ex. scène Sandbox) : texte fixe
        ScenarioManager.Instance.StepChanged += OnStepChanged;
        OnStepChanged(ScenarioManager.Instance.CurrentStep); // Affiche tout de suite l'étape en cours
    }

    private void OnDisable()
    {
        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.StepChanged -= OnStepChanged;
    }

    private void OnStepChanged(ScenarioStepId step)
    {
        // Mode Examen : seulement le nom de l'étape, sans dire quoi faire
        if (ModeJeu.EstExamen && NomsEtapes.EstEtapeDeSecours(step))
        {
            AfficherConsigne($"Étape {NomsEtapes.Numero(step)} / {NomsEtapes.NombreEtapes} : {NomsEtapes.Nom(step)}");
            return;
        }

        AfficherConsigne(Consigne(step));
    }

    /// <summary>La consigne écrite d'une étape (utilisée aussi par le menu au poignet).</summary>
    public string Consigne(ScenarioStepId step)
    {
        int index = (int)step;
        return index >= 0 && index < consignesParEtape.Length ? consignesParEtape[index] : "";
    }

    public void AfficherConsigne(string consigne)
    {
        if (texteConsigne != null)
            texteConsigne.text = consigne;
    }
}
