using PremiersGestes.Interactions;
using PremiersGestes.Interface;
using PremiersGestes.Scenario;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

/// <summary>
/// Menu au poignet gauche.
/// - Il s'affiche seulement quand le poignet est tourné vers le visage ET que le joueur le regarde.
/// - Ses boutons changent selon l'étape du scénario (« Commencer » seulement à l'accueil).
/// - « Accueil » demande une confirmation (Oui / Non) avant de tout recommencer.
/// - Les boutons sont reliés par ce script, grâce à leur nom : inutile de remplir « On Click () » dans l'Inspector.
/// </summary>
public class WristMenuController : MonoBehaviour
{
    [Header("Références")]
    public GameObject wristMenu;
    public InputActionReference toggleAction;
    public Transform mainCamera;

    [Header("Affichage automatique")]
    public bool automaticVisibility = true;
    public bool invertFacing = false;
    [Range(0f, 1f)]
    public float facingThreshold = 0.5f;

    [Tooltip("Le joueur doit regarder le menu : angle maximum entre la direction du regard et le menu (en degrés).")]
    [Range(5f, 90f)]
    public float angleRegardMax = 30f;

    [Tooltip("Durée (en secondes) pendant laquelle la condition doit rester vraie, ou fausse, avant d'afficher ou de cacher le menu. Évite qu'il clignote.")]
    [Range(0f, 1f)]
    public float delaiAffichage = 0.25f;

    [Header("Vibration quand le menu apparaît")]
    [Range(0f, 1f)]
    public float forceVibration = 0.3f;
    public float dureeVibration = 0.08f;

    // Éléments du menu, trouvés par leur nom (voir Awake)
    private Button boutonCommencer;
    private Button boutonRecommencer;
    private Button boutonAccueil;
    private Button boutonRepeter;
    private Button boutonExamen;
    private Button boutonGifles;
    private TMP_Text texteGifles;
    private TMP_Text texteConsigne;
    private TMP_Text ecranMontre;
    private PanneauConsignesController panneauConsignes;
    private float prochaineMiseAJourTexte;
    private GameObject fenetreConfirmation;
    private Transform cibleRegard;
    private HapticImpulsePlayer vibreur;
    private float tempsCondition;
    private bool montreRemplacee;

    /// <summary>
    /// La montre connectée (MontreConnectee) remplace ce menu : il reste caché, ainsi que son petit écran.
    /// Ses actions (Commencer, Mode Examen, Gifles…) servent toujours : la montre les appelle.
    /// </summary>
    public void RemplacerParLaMontre()
    {
        montreRemplacee = true;
        automaticVisibility = false;
        FermerConfirmation();
        if (wristMenu != null) wristMenu.SetActive(false);
        if (ecranMontre != null) ecranMontre.gameObject.SetActive(false);
    }

    /// <summary>Vrai quand la montre connectée remplace ce menu.</summary>
    public bool RemplaceParLaMontre => montreRemplacee;

    private void Awake()
    {
        if (wristMenu == null)
        {
            Debug.LogWarning("[Menu poignet] Le champ « Wrist Menu » est vide.", this);
            return;
        }

        boutonCommencer = Relier("BoutonCommencer", Commencer);
        boutonRecommencer = Relier("BoutonRecommencer", RestartStep);
        boutonAccueil = Relier("BoutonAccueil", DemanderRetourAccueil);
        boutonRepeter = Relier("BoutonRepeter", RepeterConsigne);
        boutonExamen = Relier("BoutonExamen", CommencerExamen, false); // Ajouté par l'outil d'installation
        boutonGifles = Relier("BoutonGifles", BasculerGifles, false);  // Option pour s'amuser, ajoutée par l'outil d'installation
        texteGifles = boutonGifles != null ? boutonGifles.GetComponentInChildren<TMP_Text>(true) : null;
        Relier("BoutonOui", ConfirmerRetourAccueil);
        Relier("BoutonNon", FermerConfirmation);
        fenetreConfirmation = TrouverObjet("FenetreConfirmation");

        // Le texte du menu affiche la consigne de l'étape en cours (au lieu d'une liste fixe)
        GameObject zoneTexte = TrouverObjet("ConsignesMenu");
        texteConsigne = zoneTexte != null ? zoneTexte.GetComponent<TMP_Text>() : null;
        if (texteConsigne != null)
        {
            texteConsigne.enableAutoSizing = true;
            texteConsigne.fontSizeMax = texteConsigne.fontSize;
            texteConsigne.fontSizeMin = texteConsigne.fontSize * 0.4f;
        }
        panneauConsignes = FindAnyObjectByType<PanneauConsignesController>();

        // Petit écran de montre, toujours visible quand le menu est fermé (ajouté par l'outil d'installation)
        Transform montre = wristMenu.transform.parent != null ? wristMenu.transform.parent.Find("EcranMontre") : null;
        ecranMontre = montre != null ? montre.GetComponent<TMP_Text>() : null;

        // Le joueur regarde le panneau (Canvas), pas le point d'attache sur la manette
        Canvas canvas = wristMenu.GetComponentInChildren<Canvas>(true);
        cibleRegard = canvas != null ? canvas.transform : wristMenu.transform;

        // La vibration se trouve sur la manette qui porte le menu (Left Controller)
        vibreur = wristMenu.GetComponentInParent<HapticImpulsePlayer>(true);
    }

    private void OnEnable()
    {
        if (toggleAction != null && toggleAction.action != null)
            toggleAction.action.performed += OnTogglePressed;
        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.StepChanged += OnStepChanged;
    }

    private void OnDisable()
    {
        if (toggleAction != null && toggleAction.action != null)
            toggleAction.action.performed -= OnTogglePressed;
        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.StepChanged -= OnStepChanged;
    }

    private void Start()
    {
        FermerConfirmation();
        MettreAJourBoutons();
        if (automaticVisibility && wristMenu != null)
            wristMenu.SetActive(false); // Caché au départ : il apparaît quand on regarde son poignet
    }

    private void Update()
    {
        // Touche de test : F7 (M est déjà le bouton « menu » du simulateur XR)
        if (Keyboard.current != null && Keyboard.current.f7Key.wasPressedThisFrame)
            ToggleMenu();

        // La chance de survie change avec le temps : on rafraîchit les textes deux fois par seconde
        if (wristMenu != null && Time.time >= prochaineMiseAJourTexte)
        {
            prochaineMiseAJourTexte = Time.time + 0.5f;
            if (wristMenu.activeSelf) MettreAJourTexte();
            MettreAJourMontre();
        }

        if (!automaticVisibility || wristMenu == null || mainCamera == null)
            return;

        bool doitEtreVisible = PoignetTourneVersLeVisage() && JoueurRegardeLeMenu();
        if (doitEtreVisible == wristMenu.activeSelf)
        {
            tempsCondition = 0f;
            return;
        }

        // On attend un peu avant de changer, pour éviter le clignotement
        tempsCondition += Time.deltaTime;
        if (tempsCondition >= delaiAffichage)
        {
            tempsCondition = 0f;
            Afficher(doitEtreVisible);
        }
    }

    // --- Conditions d'affichage ---

    private bool PoignetTourneVersLeVisage()
    {
        Vector3 direction = (mainCamera.position - wristMenu.transform.position).normalized;
        float facing = Vector3.Dot(wristMenu.transform.forward, direction);
        if (invertFacing)
            facing = -facing;
        return facing > facingThreshold;
    }

    private bool JoueurRegardeLeMenu()
    {
        Vector3 versMenu = cibleRegard.position - mainCamera.position;
        return Vector3.Angle(mainCamera.forward, versMenu) <= angleRegardMax;
    }

    private void Afficher(bool visible)
    {
        wristMenu.SetActive(visible);
        if (visible)
        {
            MettreAJourBoutons();
            if (vibreur != null && forceVibration > 0f)
                vibreur.SendHapticImpulse(forceVibration, dureeVibration);
        }
        else
        {
            FermerConfirmation(); // On ne laisse pas la question ouverte quand le menu se cache
        }
    }

    // --- Boutons selon l'étape ---

    private void OnStepChanged(ScenarioStepId step)
    {
        FermerConfirmation();
        MettreAJourBoutons();
    }

    private void MettreAJourBoutons()
    {
        if (ScenarioManager.Instance == null) return;

        ScenarioStepId etape = ScenarioManager.Instance.CurrentStep;
        bool accueil = etape == ScenarioStepId.Welcome;
        bool fin = etape == ScenarioStepId.End;

        Montrer(boutonCommencer, accueil);              // Seulement avant de commencer (mode Guidé)
        Montrer(boutonExamen, accueil);                 // Seulement avant de commencer (mode Examen)
        Montrer(boutonRecommencer, !accueil && !fin);   // Pendant le scénario
        Montrer(boutonAccueil, !accueil);               // Une fois le scénario commencé
        Montrer(boutonRepeter, accueil || !ModeJeu.EstExamen); // Pas d'aide en mode Examen
        Montrer(boutonGifles, accueil || !ModeJeu.EstExamen);  // Pas de gifles en mode Examen
        MettreAJourGifles();
        MettreAJourTexte();
    }

    // « GIFLES : OUI » (orange) ou « GIFLES : NON » (gris)
    private void MettreAJourGifles()
    {
        if (boutonGifles == null) return;
        bool oui = GifleVisage.Activee;
        if (texteGifles != null) texteGifles.text = oui ? "GIFLES : OUI" : "GIFLES : NON";
        Image fond = boutonGifles.GetComponent<Image>();
        if (fond != null) fond.color = oui ? new Color(0.9f, 0.45f, 0.15f) : new Color(0.38f, 0.4f, 0.45f);
    }

    /// <summary>Bouton « GIFLES » : active ou désactive l'option pour s'amuser (gifler la victime).</summary>
    public void BasculerGifles()
    {
        GifleVisage.Activee = !GifleVisage.Activee;
        Debug.Log($"Option gifles : {(GifleVisage.Activee ? "activée" : "désactivée")}");
        MettreAJourGifles();
    }

    // Écran de montre : l'essentiel d'un coup d'œil, sans tourner le poignet
    private void MettreAJourMontre()
    {
        if (ecranMontre == null || ScenarioManager.Instance == null) return;

        bool visible = !wristMenu.activeSelf && !montreRemplacee; // Le grand menu remplace la montre quand on la regarde
        if (ecranMontre.gameObject.activeSelf != visible) ecranMontre.gameObject.SetActive(visible);
        if (!visible) return;

        ScenarioStepId etape = ScenarioManager.Instance.CurrentStep;
        string survie = ChanceSurvie.Instance != null ? $"Survie {ChanceSurvie.Instance.Texte}" : "";
        ecranMontre.text = etape == ScenarioStepId.Welcome ? "Regarde ta montre\npour commencer"
                         : etape == ScenarioStepId.End ? $"Terminé !\n{survie}"
                         : $"Étape {NomsEtapes.Numero(etape)}/{NomsEtapes.NombreEtapes}\n{survie}";
    }

    // Exemple : « Étape 4 / 5 : Massage cardiaque (RCR) », la consigne, puis « Chance de survie : 74 % »
    private void MettreAJourTexte()
    {
        if (texteConsigne == null || ScenarioManager.Instance == null) return;

        ScenarioStepId etape = ScenarioManager.Instance.CurrentStep;
        if (etape == ScenarioStepId.Welcome)
        {
            texteConsigne.text = "Choisis ton mode :\nCOMMENCER = guidé, avec des aides\nMODE EXAMEN = sans aide";
            return;
        }

        string survie = ChanceSurvie.Instance != null ? $"\nChance de survie : {ChanceSurvie.Instance.Texte}" : "";
        if (etape == ScenarioStepId.End)
        {
            texteConsigne.text = "Bravo, c'est terminé !\nRegarde ton bilan." + survie;
            return;
        }

        string titre = $"Étape {NomsEtapes.Numero(etape)} / {NomsEtapes.NombreEtapes} : {NomsEtapes.Nom(etape)}";
        string consigne = !ModeJeu.EstExamen && panneauConsignes != null ? "\n" + panneauConsignes.Consigne(etape) : "";
        texteConsigne.text = titre + consigne + survie;
    }

    private static void Montrer(Button bouton, bool visible)
    {
        if (bouton != null)
            bouton.gameObject.SetActive(visible);
    }

    // --- Actions des boutons ---

    private void OnTogglePressed(InputAction.CallbackContext context)
    {
        ToggleMenu();
    }

    /// <summary>Affiche ou cache le menu à la main (seulement si l'affichage automatique est désactivé).</summary>
    public void ToggleMenu()
    {
        if (wristMenu != null && !automaticVisibility && !montreRemplacee)
            Afficher(!wristMenu.activeSelf);
    }

    /// <summary>Bouton « Commencer » : scénario en mode Guidé (repères, aides, voix).</summary>
    public void Commencer()
    {
        ModeJeu.Choisir(Mode.Guide);
        if (ScenarioManager.Instance != null) ScenarioManager.Instance.StartScenario();
    }

    /// <summary>Bouton « Mode Examen » : scénario sans aucune aide.</summary>
    public void CommencerExamen()
    {
        ModeJeu.Choisir(Mode.Examen);
        if (ScenarioManager.Instance != null) ScenarioManager.Instance.StartScenario();
    }

    public void RestartStep()
    {
        Debug.Log("Demande : recommencer l'étape");
        if (ScenarioManager.Instance != null) ScenarioManager.Instance.RestartStep();
    }

    public void RepeterConsigne()
    {
        Debug.Log("Demande : répéter la consigne");
        if (GuideVocal.Instance != null) GuideVocal.Instance.Repeter();
    }

    /// <summary>Bouton « Accueil » : demande d'abord une confirmation.</summary>
    public void DemanderRetourAccueil()
    {
        if (fenetreConfirmation != null)
            fenetreConfirmation.SetActive(true);
        else
            BackToHome(); // Pas de fenêtre de confirmation dans ce menu : on y va directement
    }

    public void ConfirmerRetourAccueil()
    {
        FermerConfirmation();
        BackToHome();
    }

    public void FermerConfirmation()
    {
        if (fenetreConfirmation != null)
            fenetreConfirmation.SetActive(false);
    }

    public void BackToHome()
    {
        Debug.Log("Demande : retour à l'accueil");
        if (ScenarioManager.Instance != null) ScenarioManager.Instance.BackToHome();
    }

    // --- Recherche des éléments par leur nom ---

    private Button Relier(string nom, UnityAction action, bool obligatoire = true)
    {
        foreach (Button bouton in wristMenu.GetComponentsInChildren<Button>(true))
        {
            if (bouton.name != nom) continue;
            bouton.onClick = new Button.ButtonClickedEvent(); // Remplace les liens faits dans l'Inspector
            bouton.onClick.AddListener(action);
            return bouton;
        }
        if (obligatoire)
            Debug.LogWarning($"[Menu poignet] Bouton « {nom} » introuvable dans {wristMenu.name}.", this);
        return null;
    }

    private GameObject TrouverObjet(string nom)
    {
        foreach (Transform enfant in wristMenu.GetComponentsInChildren<Transform>(true))
        {
            if (enfant.name == nom) return enfant.gameObject;
        }
        return null;
    }
}
