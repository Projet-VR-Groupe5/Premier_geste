using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PremiersGestes.EditorTools
{
    /// <summary>
    /// Préparation du projet et build de l'APK pour le Meta Quest 3 (reproductible, voir docs/build.md).
    ///
    ///   Menu : Premiers Gestes > Build > Préparer le projet pour le Quest
    ///          Premiers Gestes > Build > Construire l'APK Quest
    ///   Ligne de commande (Unity fermé) :
    ///     Unity.exe -batchmode -quit -projectPath . -buildTarget Android
    ///       -executeMethod PremiersGestes.EditorTools.QuestBuild.BuildFromCommandLine [-development]
    ///
    /// Repris de la copie du projet (23 novembre).
    /// </summary>
    public static class QuestBuild
    {
        public const string ProductName = "Premiers Gestes";
        public const string CompanyName = "INFO4900 Groupe 5";
        public const string Version = "1.0.0";
        public const int VersionCode = 10;
        const string OutputDir = "Builds";
        const string MainScene = "Assets/_Project/Scenes/Main.unity";

        // Les textures des personnages Mixamo sont en 4096 : 1024 suffit sur le casque (vus à plus d'un mètre).
        const string CharacterTextures = "Assets/ThirdParty/Materials";
        const int CharacterTextureSize = 1024;

        [MenuItem("Premiers Gestes/Build/Préparer le projet pour le Quest", priority = 20)]
        public static void PrepareProject()
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.Android.bundleVersionCode = VersionCode;

            // La scène Main est la seule scène du build.
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScene, true) };

            int changed = 0;
            if (AssetDatabase.IsValidFolder(CharacterTextures))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { CharacterTextures }))
                {
                    var importer = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
                    if (importer == null) continue;
                    var android = importer.GetPlatformTextureSettings("Android");
                    if (android.overridden && android.maxTextureSize == CharacterTextureSize) continue;
                    android.overridden = true;
                    android.maxTextureSize = CharacterTextureSize;
                    if (android.format == TextureImporterFormat.Automatic) android.format = TextureImporterFormat.ASTC_6x6;
                    importer.SetPlatformTextureSettings(android);
                    importer.SaveAndReimport();
                    changed++;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Build] Projet préparé : « {ProductName} » v{Version} ({VersionCode}), {changed} texture(s) de personnage limitée(s) à {CharacterTextureSize}.");
        }

        [MenuItem("Premiers Gestes/Build/Construire l'APK Quest", priority = 21)]
        static void BuildFromMenu()
        {
            if (Build(false, out string path)) EditorUtility.RevealInFinder(path);
        }

        // Build « Development » pour mesurer la performance sur le casque : panneau de debug (clic joystick gauche),
        // fichiers CSV des mesures et temps CPU/GPU (Frame Timing Stats, activé le temps du build seulement)
        [MenuItem("Premiers Gestes/Build/Construire l'APK Quest (mesures de performance)", priority = 22)]
        static void BuildDevelopmentFromMenu()
        {
            bool avant = PlayerSettings.enableFrameTimingStats;
            PlayerSettings.enableFrameTimingStats = true;
            try
            {
                if (Build(true, out string path)) EditorUtility.RevealInFinder(path);
            }
            finally
            {
                PlayerSettings.enableFrameTimingStats = avant;
            }
        }

        public static void BuildFromCommandLine()
        {
            bool development = Environment.GetCommandLineArgs().Contains("-development");
            bool ok = Build(development, out _);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool Build(bool development, out string path)
        {
            PrepareProject();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

            Directory.CreateDirectory(OutputDir);
            path = Path.Combine(OutputDir, $"PremiersGestes_v{Version}{(development ? "_dev" : "")}.apk");
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = development ? BuildOptions.Development : BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            float sizeMb = File.Exists(path) ? new FileInfo(path).Length / (1024f * 1024f) : 0f;
            Debug.Log($"[Build] Résultat : {s.result} — {path} — {sizeMb:F1} Mo — " +
                      $"{s.totalTime.TotalMinutes:F1} min — {s.totalErrors} erreur(s), {s.totalWarnings} avertissement(s)");
            return s.result == BuildResult.Succeeded;
        }
    }
}
