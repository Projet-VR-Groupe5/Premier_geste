namespace PremiersGestes.Scenario
{
    /// <summary>
    /// Noms courts des étapes, pour l'affichage (menu au poignet, panneau, bilan, mode Examen).
    /// </summary>
    public static class NomsEtapes
    {
        /// <summary>Nombre d'étapes « de secours » (Sécuriser, Vérifier, Alerter, RCR, DEA).</summary>
        public const int NombreEtapes = 5;

        private static readonly string[] Noms =
        {
            "Accueil",
            "Sécuriser la zone",
            "Vérifier la victime",
            "Alerter les secours",
            "Massage cardiaque (RCR)",
            "Défibrillateur (DEA)",
            "Fin"
        };

        public static string Nom(ScenarioStepId etape)
        {
            int i = (int)etape;
            return i >= 0 && i < Noms.Length ? Noms[i] : etape.ToString();
        }

        /// <summary>Numéro de l'étape de secours (1 à 5), 0 pour l'accueil et la fin.</summary>
        public static int Numero(ScenarioStepId etape)
        {
            return etape == ScenarioStepId.Welcome || etape == ScenarioStepId.End ? 0 : (int)etape;
        }

        /// <summary>Vrai pour les 5 étapes de secours (pas l'accueil ni la fin).</summary>
        public static bool EstEtapeDeSecours(ScenarioStepId etape)
        {
            return etape != ScenarioStepId.Welcome && etape != ScenarioStepId.End;
        }
    }
}
