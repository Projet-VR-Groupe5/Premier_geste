using System;
using UnityEngine;

namespace PremiersGestes.Interface
{
    public enum Mode
    {
        Guide,   // Repères, aides automatiques, voix et métronome
        Examen   // Aucune aide : le joueur se teste, seul le bilan compte
    }

    /// <summary>
    /// Mode de jeu choisi à l'accueil, dans le menu au poignet : « Commencer » (Guidé) ou « Mode Examen ».
    /// </summary>
    public static class ModeJeu
    {
        public static Mode Actuel { get; private set; } = Mode.Guide;

        public static bool EstExamen => Actuel == Mode.Examen;

        /// <summary>Prévient les scripts qui affichent ou cachent les aides.</summary>
        public static event Action<Mode> Change;

        public static void Choisir(Mode mode)
        {
            Actuel = mode;
            Debug.Log($"[Mode] {(mode == Mode.Examen ? "Examen (sans aide)" : "Guidé")}");
            Change?.Invoke(mode);
        }
    }
}
