using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace PremiersGestes.Interface
{
    /// <summary>
    /// Choix du joueur, dans le menu de la montre : déplacements et rotation de la vue « fluides » ou « saccadés ».
    /// - Fluide (par défaut, à chaque lancement) : joystick gauche = marcher, joystick droit = tourner en continu
    ///   (et se téléporter en le poussant vers l'avant).
    /// - Saccadé : téléportation sur les deux joysticks (vers l'avant) et rotation par crans de 45° (gauche/droite),
    ///   plus confortable pour les personnes sensibles au mal des transports.
    /// </summary>
    public static class ConfortDeplacement
    {
        private static bool fluide = true;

        // Fluide à chaque lancement (même quand Unity ne recharge pas les scripts en entrant en mode Play)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reinitialiser() => fluide = true;

        /// <summary>Vrai = marche et rotation fluides ; faux = téléportation et rotation par crans.</summary>
        public static bool Fluide
        {
            get => fluide;
            set
            {
                fluide = value;
                Appliquer();
            }
        }

        /// <summary>Applique le choix aux deux manettes (au lancement, puis à chaque changement).</summary>
        public static void Appliquer()
        {
            foreach (var manette in Object.FindObjectsByType<ControllerInputActionManager>(FindObjectsInactive.Include))
            {
                bool gauche = manette.gameObject.name.Contains("Left");
                manette.smoothMotionEnabled = gauche && fluide; // La manette droite garde toujours la téléportation
                manette.smoothTurnEnabled = fluide;
            }
        }
    }
}
