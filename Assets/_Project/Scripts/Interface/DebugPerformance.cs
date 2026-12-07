using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PremiersGestes.Interactions;
using PremiersGestes.Scenario;
using TMPro;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using UnityEngine.XR;

namespace PremiersGestes.Interface
{
    /// <summary>
    /// Panneau de debug flottant pour mesurer la performance (dans Unity et dans les builds « Development » seulement) :
    /// images par seconde, temps d'image, CPU/GPU, appels de dessin, triangles, mémoire, étape du scénario
    /// et analyse des compressions de la RCR.
    ///
    /// Afficher / cacher : bouton DEBUG du menu de la montre, F3 au clavier, ou clic sur le joystick gauche (l'enfoncer).
    /// Il flotte en bas à gauche du regard et suit la tête en douceur.
    ///
    /// Les mesures sont aussi enregistrées, une ligne par seconde, dans des fichiers CSV (à ouvrir dans Excel) :
    /// - dans Unity : dossier Logs/Perf du projet (ignoré par Git) ;
    /// - sur le Quest : /sdcard/Android/data/&lt;package&gt;/files/Perf (à récupérer avec adb pull ou Meta Quest Developer Hub).
    /// perf_*.csv = une ligne par seconde ; compressions_*.csv = une ligne par compression.
    ///
    /// Rien à placer dans la scène : il se crée tout seul au lancement. Absent des builds de production.
    /// </summary>
    public class DebugPerformance : MonoBehaviour
    {
        private const int Historique = 300;          // Images gardées pour les statistiques (~4 s à 72 Hz)
        private const float RafraichissementTexte = 0.25f;

        private readonly float[] temps = new float[Historique];
        private readonly float[] tri = new float[Historique];
        private int index, remplis;

        private Canvas toile;
        private TextMeshProUGUI texte;
        private Transform tete;
        private bool visible;

        /// <summary>Le panneau, s'il existe (dans Unity et les builds « Development » seulement).</summary>
        public static DebugPerformance Instance { get; private set; }

        /// <summary>Vrai quand le panneau est affiché.</summary>
        public bool Visible => visible;

        /// <summary>Affiche ou cache le panneau (bouton DEBUG de la montre).</summary>
        public void Basculer() => Afficher(!visible);
        private float prochainTexte, prochaineLigne;
        private readonly StringBuilder sb = new StringBuilder(1024);
        private readonly FrameTiming[] timings = new FrameTiming[1];

        private ProfilerRecorder batches, setPass, drawCalls, triangles, sommets, memoireTotale, memoireGC, allocationsImage;

        private CompteurCompressions compteur;
        private float derniereProfondeur, dernierRythme;
        private bool derniereBonne;
        private StreamWriter csv, csvCompressions;
        private string dossier;

        // Valeurs de la dernière seconde (pour le CSV)
        private int imagesSeconde;
        private float sommeSeconde, maxSeconde;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Creer()
        {
            if (!Debug.isDebugBuild) return; // Unity et builds « Development » seulement
            if (FindAnyObjectByType<DebugPerformance>() != null) return;
            var objet = new GameObject("DebugPerformance");
            DontDestroyOnLoad(objet);
            objet.AddComponent<DebugPerformance>();
        }

        private void Awake()
        {
            Instance = this;
            Construire();
            Afficher(false);
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            sommets = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
            memoireTotale = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            memoireGC = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Reserved Memory");
            allocationsImage = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            OuvrirCsv();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            batches.Dispose(); setPass.Dispose(); drawCalls.Dispose(); triangles.Dispose(); sommets.Dispose();
            memoireTotale.Dispose(); memoireGC.Dispose(); allocationsImage.Dispose();
            if (compteur != null) compteur.CompressionComptee -= OnCompression;
            csv?.Dispose();
            csvCompressions?.Dispose();
        }

        private void Update()
        {
            float ms = Time.unscaledDeltaTime * 1000f;
            temps[index] = ms;
            index = (index + 1) % Historique;
            remplis = Mathf.Min(remplis + 1, Historique);
            imagesSeconde++;
            sommeSeconde += ms;
            maxSeconde = Mathf.Max(maxSeconde, ms);
            FrameTimingManager.CaptureFrameTimings();

            if (BasculeDemandee()) Afficher(!visible);

            if (Time.unscaledTime >= prochaineLigne)
            {
                prochaineLigne = Time.unscaledTime + 1f;
                ChercherCompteur(); // Une fois par seconde : chercher dans la scène coûte cher
                EcrireLigne();
            }
            if (visible && Time.unscaledTime >= prochainTexte)
            {
                prochainTexte = Time.unscaledTime + RafraichissementTexte;
                texte.text = Rapport();
            }
        }

        private void LateUpdate()
        {
            if (!visible) return;
            if (tete == null && Camera.main != null) tete = Camera.main.transform;
            if (tete == null) return;
            // En bas à gauche du regard, à 80 cm : lisible d'un coup d'œil sans gêner la vue
            Vector3 cible = tete.position + tete.rotation * new Vector3(-0.28f, -0.2f, 0.8f);
            Quaternion rotation = Quaternion.LookRotation(cible - tete.position, tete.up);
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 6f);
            toile.transform.SetPositionAndRotation(Vector3.Lerp(toile.transform.position, cible, k), Quaternion.Slerp(toile.transform.rotation, rotation, k));
        }

        // --- Affichage ---

        private bool BasculeDemandee()
        {
            if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame) return true;
            var manette = UnityEngine.InputSystem.XR.XRController.leftHand;
            if (manette == null) return false;
            var clic = manette.TryGetChildControl<ButtonControl>("thumbstickClicked") ?? manette.TryGetChildControl<ButtonControl>("primary2DAxisClick");
            return clic != null && clic.wasPressedThisFrame;
        }

        private void Afficher(bool oui)
        {
            visible = oui;
            toile.gameObject.SetActive(oui);
            if (oui && Camera.main != null)
            {
                tete = Camera.main.transform;
                toile.transform.SetPositionAndRotation(tete.position + tete.rotation * new Vector3(-0.28f, -0.2f, 0.8f), tete.rotation);
                texte.text = Rapport();
            }
        }

        private string Rapport()
        {
            float cible = FrequenceCible();
            float budget = 1000f / cible;
            Stats(out float moyenne, out float max, out float bas1, out float horsBudget, budget);
            float fps = moyenne > 0f ? 1000f / moyenne : 0f;
            string couleur = fps >= cible * 0.97f ? "#5BE07A" : fps >= cible * 0.85f ? "#FFD54A" : "#FF6B6B";

            sb.Clear();
            sb.Append("<b>PERFORMANCE</b>  <size=80%>(F3 / clic joystick gauche)</size>\n");
            sb.Append($"<color={couleur}><b>{fps:0} FPS</b></color> / {cible:0} Hz   1% bas : {(bas1 > 0f ? 1000f / bas1 : 0f):0} FPS\n");
            sb.Append($"Image : {moyenne:0.0} ms (max {max:0.0}) / budget {budget:0.0} ms\n");
            sb.Append($"Images hors budget : {horsBudget:0.0} %\n");

            if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].cpuFrameTime > 0)
            {
                sb.Append($"CPU : {timings[0].cpuFrameTime:0.0} ms (principal {timings[0].cpuMainThreadFrameTime:0.0}, rendu {timings[0].cpuRenderThreadFrameTime:0.0})\n");
                sb.Append(timings[0].gpuFrameTime > 0 ? $"GPU : {timings[0].gpuFrameTime:0.0} ms\n" : "GPU : n/d\n");
            }
            else sb.Append("CPU / GPU : n/d (Player Settings > Frame Timing Stats)\n");

            sb.Append($"\nBatches : {Valeur(batches)}   SetPass : {Valeur(setPass)}   Draw calls : {Valeur(drawCalls)}\n");
            sb.Append($"Triangles : {Milliers(triangles)}   Sommets : {Milliers(sommets)}\n");
            sb.Append($"Mémoire : {Mo(memoireTotale)} Mo   GC : {Mo(memoireGC)} Mo   alloc/image : {Ko(allocationsImage)} Ko\n");

            ScenarioManager scenario = ScenarioManager.Instance;
            sb.Append($"\nÉtape : {(scenario != null ? NomsEtapes.Nom(scenario.CurrentStep) : "—")}   Temps : {Time.timeSinceLevelLoad:0} s\n");

            if (compteur != null && (compteur.Total > 0 || compteur.MainsPosees))
            {
                int pct = compteur.Total > 0 ? Mathf.RoundToInt(100f * compteur.Bonnes / compteur.Total) : 0;
                sb.Append($"<b>RCR</b> : {compteur.Total} compressions, {compteur.Bonnes} bonnes ({pct} %)\n");
                sb.Append($"Rythme moyen : {compteur.RythmeMoyen:0}/min (cible {compteur.rythmeMin:0}–{compteur.rythmeMax:0})\n");
                sb.Append($"Dernière : {derniereProfondeur * 100f:0.0} cm, {dernierRythme:0}/min {(derniereBonne ? "<color=#5BE07A>OK</color>" : "<color=#FF6B6B>à corriger</color>")}" +
                          $"   Enfoncement : {compteur.Enfoncement * 100f:0.0} cm\n");
                sb.Append($"Mains : {(compteur.AvecManettes ? "manettes" : "vraies mains")}{(compteur.MainsPosees ? ", posées" : "")}\n");
            }

            if (dossier != null) sb.Append($"\n<size=75%>CSV : {dossier}</size>");
            return sb.ToString();
        }

        private void Stats(out float moyenne, out float max, out float bas1, out float horsBudget, float budget)
        {
            moyenne = max = bas1 = horsBudget = 0f;
            if (remplis == 0) return;
            float somme = 0f;
            int hors = 0;
            for (int i = 0; i < remplis; i++)
            {
                float t = temps[i];
                somme += t;
                if (t > max) max = t;
                if (t > budget * 1.05f) hors++;
                tri[i] = t;
            }
            moyenne = somme / remplis;
            horsBudget = 100f * hors / remplis;
            // « 1 % bas » : la moyenne des 1 % d'images les plus lentes
            Array.Sort(tri, 0, remplis);
            int n = Mathf.Max(1, remplis / 100);
            float lentes = 0f;
            for (int i = remplis - n; i < remplis; i++) lentes += tri[i];
            bas1 = lentes / n;
        }

        private static readonly List<XRDisplaySubsystem> ecrans = new List<XRDisplaySubsystem>();

        // La fréquence du casque (72, 90 ou 120 Hz sur le Quest 3), sinon celle de l'écran
        private static float FrequenceCible()
        {
            SubsystemManager.GetSubsystems(ecrans);
            foreach (XRDisplaySubsystem ecran in ecrans)
                if (ecran.running && ecran.TryGetDisplayRefreshRate(out float hz) && hz > 1f) return hz;
            double ecranPc = Screen.currentResolution.refreshRateRatio.value;
            return ecranPc > 1.0 ? (float)ecranPc : 72f;
        }

        private static string Valeur(ProfilerRecorder r) => r.Valid ? r.LastValue.ToString() : "n/d";
        private static string Milliers(ProfilerRecorder r) => r.Valid ? $"{r.LastValue / 1000f:0.0}k" : "n/d";
        private static string Mo(ProfilerRecorder r) => r.Valid ? (r.LastValue / (1024f * 1024f)).ToString("0") : "n/d";
        private static string Ko(ProfilerRecorder r) => r.Valid ? (r.LastValue / 1024f).ToString("0.0") : "n/d";

        // --- Compressions ---

        private void ChercherCompteur()
        {
            if (compteur != null) return;
            compteur = FindAnyObjectByType<CompteurCompressions>();
            if (compteur != null) compteur.CompressionComptee += OnCompression;
        }

        private void OnCompression(bool bonne, float profondeur, float rythme)
        {
            derniereBonne = bonne;
            derniereProfondeur = profondeur;
            dernierRythme = rythme;
            csvCompressions?.WriteLine(string.Join(";", Nombre(Time.timeSinceLevelLoad, "0.00"), compteur.Total.ToString(), bonne ? "1" : "0",
                Nombre(profondeur * 100f, "0.0"), Nombre(rythme, "0"), compteur.AvecManettes ? "manettes" : "mains"));
            csvCompressions?.Flush();
        }

        // --- Fichiers CSV ---

        private void SansPlanter(Action action)
        {
            try { action(); }
            catch (Exception e) { Debug.LogWarning("[DebugPerformance] CSV désactivé : " + e.Message); csv = null; csvCompressions = null; dossier = null; }
        }

        private void OuvrirCsv()
        {
            SansPlanter(() =>
            {
                dossier = Application.isEditor
                    ? Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Logs", "Perf")
                    : Path.Combine(Application.persistentDataPath, "Perf");
                Directory.CreateDirectory(dossier);
                string date = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                csv = new StreamWriter(Path.Combine(dossier, $"perf_{date}.csv"), false, new UTF8Encoding(true));
                csv.WriteLine("temps_s;etape;fps;temps_image_moyen_ms;temps_image_max_ms;cpu_ms;gpu_ms;batches;setpass;triangles;memoire_mo;gc_mo;hz_cible");
                csvCompressions = new StreamWriter(Path.Combine(dossier, $"compressions_{date}.csv"), false, new UTF8Encoding(true));
                csvCompressions.WriteLine("temps_s;numero;bonne;profondeur_cm;rythme_par_min;avec");
            });
        }

        private void EcrireLigne()
        {
            if (csv == null || imagesSeconde == 0) return;
            float moyenne = sommeSeconde / imagesSeconde;
            bool mesures = FrameTimingManager.GetLatestTimings(1, timings) > 0;
            ScenarioManager scenario = ScenarioManager.Instance;
            SansPlanter(() =>
            {
                csv.WriteLine(string.Join(";",
                    Nombre(Time.timeSinceLevelLoad, "0.0"),
                    scenario != null ? scenario.CurrentStep.ToString() : "",
                    imagesSeconde.ToString(),
                    Nombre(moyenne, "0.00"),
                    Nombre(maxSeconde, "0.00"),
                    mesures ? Nombre((float)timings[0].cpuFrameTime, "0.00") : "",
                    mesures ? Nombre((float)timings[0].gpuFrameTime, "0.00") : "",
                    batches.Valid ? batches.LastValue.ToString() : "",
                    setPass.Valid ? setPass.LastValue.ToString() : "",
                    triangles.Valid ? triangles.LastValue.ToString() : "",
                    memoireTotale.Valid ? (memoireTotale.LastValue / (1024 * 1024)).ToString() : "",
                    memoireGC.Valid ? (memoireGC.LastValue / (1024 * 1024)).ToString() : "",
                    Nombre(FrequenceCible(), "0")));
                csv.Flush();
            });
            imagesSeconde = 0;
            sommeSeconde = maxSeconde = 0f;
        }

        // Virgule décimale : le CSV s'ouvre directement dans un Excel en français
        private static string Nombre(float v, string format) => v.ToString(format, CultureInfo.GetCultureInfo("fr-CA"));

        // --- Construction (Canvas en 3D : le shader de l'interface est toujours inclus dans le build) ---

        private void Construire()
        {
            var objet = new GameObject("PanneauPerformance", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            objet.transform.SetParent(transform, false);
            toile = objet.GetComponent<Canvas>();
            toile.renderMode = RenderMode.WorldSpace;
            toile.sortingOrder = 30;
            var rect = (RectTransform)objet.transform;
            rect.sizeDelta = new Vector2(420f, 330f);
            rect.localScale = Vector3.one * 0.001f; // 1 pixel = 1 mm : 42 × 33 cm

            var fond = new GameObject("Fond", typeof(RectTransform), typeof(Image));
            fond.transform.SetParent(objet.transform, false);
            var rectFond = (RectTransform)fond.transform;
            rectFond.anchorMin = Vector2.zero;
            rectFond.anchorMax = Vector2.one;
            rectFond.offsetMin = rectFond.offsetMax = Vector2.zero;
            Image image = fond.GetComponent<Image>();
            image.color = new Color(0.03f, 0.04f, 0.07f, 0.82f);
            image.raycastTarget = false;

            var zoneTexte = new GameObject("Texte", typeof(RectTransform));
            zoneTexte.transform.SetParent(objet.transform, false);
            var rectTexte = (RectTransform)zoneTexte.transform;
            rectTexte.anchorMin = Vector2.zero;
            rectTexte.anchorMax = Vector2.one;
            rectTexte.offsetMin = new Vector2(12f, 10f);
            rectTexte.offsetMax = new Vector2(-12f, -10f);
            texte = zoneTexte.AddComponent<TextMeshProUGUI>();
            texte.fontSize = 15f;
            texte.enableAutoSizing = true;
            texte.fontSizeMin = 8f;
            texte.fontSizeMax = 15f;
            texte.alignment = TextAlignmentOptions.TopLeft;
            texte.color = new Color(0.9f, 0.95f, 1f);
            texte.raycastTarget = false;
            texte.richText = true;
        }
    }
}
