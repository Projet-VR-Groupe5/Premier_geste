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

    private bool estAGenoux;
    private float hauteurAvantGenoux;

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
