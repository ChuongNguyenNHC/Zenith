using UnityEngine;

/// <summary>
/// Drives live dynamic directional sun movement across Stage 1 so every tree, building roof,
/// rock overhang, and shade canopy casts real-time sweeping URP shadows synced 1:1 with
/// SunExposureSensor. Stays strictly within bright sunlit mountain angles (never dips into night).
/// </summary>
public sealed class DynamicSunCycleController : MonoBehaviour
{
    [Header("Sun Light Reference")]
    [SerializeField] private Light directionalSun;

    [Header("Dynamic Solar Arc (Degrees)")]
    [SerializeField] private float cycleDurationSeconds = 160f;
    [SerializeField] private float startAzimuthDeg = -46f;
    [SerializeField] private float endAzimuthDeg = 46f;
    [SerializeField] private float minElevationDeg = 38f;
    [SerializeField] private float maxElevationDeg = 58f;
    [SerializeField] private float initialPhase01 = 0.22f;
    [SerializeField] private bool autoAdvance = true;

    public float CurrentPhase01 => currentPhase;
    public Vector3 CurrentSunForward => directionalSun != null ? directionalSun.transform.forward : Vector3.down;
    public Light DirectionalSun => directionalSun;

    private float currentPhase;

    public void Configure(Light sun, float cycleSec = 160f, float phase01 = 0.22f)
    {
        directionalSun = sun;
        cycleDurationSeconds = Mathf.Max(15f, cycleSec);
        initialPhase01 = Mathf.Repeat(phase01, 1f);
        currentPhase = initialPhase01;
        ApplySunRotation();
    }

    public void SetPhaseForTests(float phase01)
    {
        currentPhase = Mathf.Repeat(phase01, 1f);
        ApplySunRotation();
    }

    public void Step(float dt)
    {
        if (dt <= 0f || cycleDurationSeconds <= 0.1f) return;
        currentPhase = Mathf.Repeat(currentPhase + dt / cycleDurationSeconds, 1f);
        ApplySunRotation();
    }

    private void Awake()
    {
        currentPhase = Mathf.Repeat(initialPhase01, 1f);
        if (directionalSun == null) directionalSun = RenderSettings.sun;
        ApplySunRotation();
    }

    private void Update()
    {
        if (!autoAdvance) return;
        if (Time.timeScale <= 0.001f) return;
        Step(Time.deltaTime);
    }

    private void ApplySunRotation()
    {
        if (directionalSun == null)
        {
            directionalSun = RenderSettings.sun;
            if (directionalSun == null) return;
        }

        // Smooth ping-pong arc across the sunlit mountain sky (0 -> 0.5 -> 1.0)
        float arcT = 0.5f - 0.5f * Mathf.Cos(currentPhase * Mathf.PI * 2f); // smooth 0 -> 1 -> 0
        float azimuth = Mathf.Lerp(startAzimuthDeg, endAzimuthDeg, arcT);
        // Highest elevation near midday (arcT = 0.5), longer dramatic shadows near morning/afternoon edges
        float elevation = Mathf.Lerp(minElevationDeg, maxElevationDeg, Mathf.Sin(arcT * Mathf.PI));

        directionalSun.transform.rotation = Quaternion.Euler(elevation, azimuth, 0f);
        if (RenderSettings.sun != directionalSun)
        {
            RenderSettings.sun = directionalSun;
        }
    }
}
