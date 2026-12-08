using PremiersGestes.Scenario;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Pendant l'étape RCR, abaisse la vue pour que le joueur soit à hauteur de la victime couchée au sol.
/// La descente s'adapte à la posture réelle : un joueur debout descend beaucoup,
/// un joueur qui s'est déjà agenouillé (ou assis) ne descend presque pas.
/// </summary>
public class KneelHeightAdjuster : MonoBehaviour
{
    public Transform cameraOffset;

    [Tooltip("Descente maximale de la vue (en mètres, valeur négative).")]
    public float kneelingHeight = -0.6f;

    [Tooltip("Hauteur des yeux visée à genoux, au-dessus du sol (en mètres).")]
    public float hauteurYeuxAGenoux = 1.0f;

    [Tooltip("Dans Unity sans casque (simulateur XR) : hauteur des yeux du joueur debout (en mètres).")]
    public float hauteurYeuxEditeur = 1.6f;

    [Tooltip("Mode assis : hauteur des yeux d'un adulte debout, à laquelle la vue est remontée (en mètres).")]
    public float hauteurYeuxDebout = 1.6f;

    [Tooltip("Assis sur le banc, à l'arrière de l'ambulance : hauteur des yeux visée au-dessus du plancher (en mètres).")]
    public float hauteurYeuxAssis = 1.15f;

    /// <summary>Le joueur est assis dans l'ambulance (la vue a été baissée) ; il se relève au changement d'étape.</summary>
    public bool AssisDansLAmbulance { get; private set; }

    /// <summary>
    /// Mode assis (bouton de la montre) : le joueur joue assis sur une chaise, la vue est remontée à hauteur d'adulte debout.
    /// Le massage à genoux marche toujours (la vue redescend à hauteur de la victime).
    /// </summary>
    public static bool ModeAssis { get; private set; }

    private bool estAGenoux;
    private float hauteurAvantGenoux;
    private float rehausse; // Ce que le mode assis a ajouté à la hauteur de la vue

    private void Start()
    {
#if UNITY_EDITOR
        // Dans Unity sans casque, le simulateur XR met la tête au niveau du sol (vue au ras du sol) :
        // on remonte la vue à hauteur d'homme. Sur le Quest, c'est le casque qui donne la vraie hauteur.
        if (cameraOffset != null && !UnityEngine.XR.XRSettings.isDeviceActive && HauteurYeux() < 0.5f)
            SetHauteur(cameraOffset.localPosition.y + hauteurYeuxEditeur - HauteurYeux());
#endif
    }

    private void OnEnable()
    {
        if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged += OnStepChanged;
    }

    private void OnDisable()
    {
        if (ScenarioManager.Instance != null) ScenarioManager.Instance.StepChanged -= OnStepChanged;
    }

    // À genoux pendant la RCR, debout le reste du temps
    private void OnStepChanged(ScenarioStepId step)
    {
        if (step == ScenarioStepId.Cpr) KneelDown(); else StandUp();
    }

    void Update()
    {
        if (Keyboard.current == null) return;
        // Touches de test : F5 = s'agenouiller, F6 = se relever
        // (K et L sont le joystick du simulateur XR)
        if (Keyboard.current.f5Key.wasPressedThisFrame) KneelDown();
        if (Keyboard.current.f6Key.wasPressedThisFrame) StandUp();
    }

    public void KneelDown()
    {
        if (cameraOffset == null || estAGenoux) return;
        hauteurAvantGenoux = cameraOffset.localPosition.y;

        float descente = Mathf.Clamp(HauteurYeux() - hauteurYeuxAGenoux, 0f, Mathf.Abs(kneelingHeight));
        SetHauteur(hauteurAvantGenoux - descente);
        estAGenoux = true;
    }

    public void StandUp()
    {
        if (cameraOffset == null || !estAGenoux) return;
        SetHauteur(hauteurAvantGenoux);
        estAGenoux = false;
        AssisDansLAmbulance = false;
    }

    /// <summary>
    /// Assis sur le banc de l'ambulance (fin du scénario) : la vue descend à hauteur d'une personne assise,
    /// comme pour s'agenouiller (un joueur déjà assis dans la vraie vie ne descend presque pas). StandUp la remet.
    /// </summary>
    public void Asseoir()
    {
        if (cameraOffset == null) return;
        if (estAGenoux) StandUp();
        hauteurAvantGenoux = cameraOffset.localPosition.y;
        float descente = Mathf.Clamp(HauteurYeux() - hauteurYeuxAssis, 0f, 0.8f);
        SetHauteur(hauteurAvantGenoux - descente);
        estAGenoux = true;
        AssisDansLAmbulance = true;
    }

    /// <summary>Bouton « MODE ASSIS » de la montre.</summary>
    public void BasculerModeAssis() => ActiverModeAssis(!ModeAssis);

    public void ActiverModeAssis(bool actif)
    {
        if (cameraOffset == null || actif == ModeAssis) return;
        // Assis : la vue monte de ce qu'il manque pour être à hauteur d'adulte debout (rien si le joueur est déjà debout)
        float hauteurDebout = HauteurYeux() + (estAGenoux ? hauteurAvantGenoux - cameraOffset.localPosition.y : 0f);
        float ecart = actif ? Mathf.Clamp(hauteurYeuxDebout - hauteurDebout, 0f, 0.9f) : -rehausse;
        rehausse = actif ? ecart : 0f;
        SetHauteur(cameraOffset.localPosition.y + ecart);
        if (estAGenoux) hauteurAvantGenoux += ecart;
        ModeAssis = actif;
    }

    // Hauteur réelle des yeux au-dessus du sol du joueur
    private float HauteurYeux()
    {
        Transform origine = cameraOffset.parent != null ? cameraOffset.parent : cameraOffset;
        Camera cam = Camera.main;
        return cam != null ? cam.transform.position.y - origine.position.y : 1.6f;
    }

    private void SetHauteur(float y)
    {
        Vector3 position = cameraOffset.localPosition;
        position.y = y;
        cameraOffset.localPosition = position;
    }
}
