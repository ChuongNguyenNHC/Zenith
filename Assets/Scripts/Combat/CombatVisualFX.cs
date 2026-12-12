using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Drives URP-compatible emissive pulsing red / status flashes across a character's materials.
/// </summary>
public sealed class CombatFlashController
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private struct MaterialSlot
    {
        public Material material;
        public int colorPropId;
        public Color originalColor;
        public bool supportsEmission;
        public bool hadEmissionKeyword;
        public Color originalEmissionColor;
    }

    private MaterialSlot[] slots;
    private Color activeColor;
    private float activeDuration;
    private float remainingTimer;
    private float elapsed;
    private float activePulseHz;
    private float activeBaseBlend;
    private float activeEmissionIntensity;

    public bool IsFlashing => remainingTimer > 0f;
    public float NormalizedRemaining => activeDuration > 0.0001f ? Mathf.Clamp01(remainingTimer / activeDuration) : 0f;

    public void Initialize(Renderer[] renderers)
    {
        if (renderers == null || renderers.Length == 0)
        {
            slots = null;
            return;
        }

        List<MaterialSlot> collected = new List<MaterialSlot>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            Material[] mats = r.materials;
            for (int j = 0; j < mats.Length; j++)
            {
                Material mat = mats[j];
                if (mat == null) continue;

                int propId = mat.HasProperty(BaseColorId) ? BaseColorId
                    : (mat.HasProperty(ColorId) ? ColorId : 0);
                if (propId == 0) continue;

                bool hasEmission = mat.HasProperty(EmissionColorId);
                collected.Add(new MaterialSlot
                {
                    material = mat,
                    colorPropId = propId,
                    originalColor = mat.GetColor(propId),
                    supportsEmission = hasEmission,
                    hadEmissionKeyword = hasEmission && mat.IsKeywordEnabled("_EMISSION"),
                    originalEmissionColor = hasEmission ? mat.GetColor(EmissionColorId) : Color.black
                });
            }
        }

        slots = collected.ToArray();
    }

    public void TriggerFlash(
        Color color,
        float duration,
        float pulseHz = 0f,
        float baseBlend = 0.62f,
        float emissionIntensity = 2.4f)
    {
        if (slots == null || slots.Length == 0 || duration <= 0f) return;

        activeColor = color;
        activeDuration = duration;
        remainingTimer = duration;
        elapsed = 0f;
        activePulseHz = pulseHz;
        activeBaseBlend = baseBlend;
        activeEmissionIntensity = emissionIntensity;

        ApplyCurrentStrength();
    }

    public void Update(float deltaTime)
    {
        if (remainingTimer <= 0f || slots == null) return;

        elapsed += deltaTime;
        remainingTimer -= deltaTime;
        if (remainingTimer <= 0f)
        {
            Clear();
            return;
        }

        ApplyCurrentStrength();
    }

    public void Clear()
    {
        remainingTimer = 0f;
        if (slots == null) return;

        for (int i = 0; i < slots.Length; i++)
        {
            MaterialSlot s = slots[i];
            if (s.material == null) continue;

            s.material.SetColor(s.colorPropId, s.originalColor);
            if (s.supportsEmission)
            {
                s.material.SetColor(EmissionColorId, s.originalEmissionColor);
                if (!s.hadEmissionKeyword)
                {
                    s.material.DisableKeyword("_EMISSION");
                }
            }
        }
    }

    private void ApplyCurrentStrength()
    {
        // Cosine starts at 1.0 on frame 0 so the very first hit/windup frame flashes vividly.
        float wave = activePulseHz > 0.01f
            ? 0.18f + 0.82f * (0.5f + 0.5f * Mathf.Cos(elapsed * activePulseHz * Mathf.PI * 2f))
            : 1.0f;

        float fadeDuration = Mathf.Min(0.10f, activeDuration * 0.30f);
        float tailFade = fadeDuration > 0.001f ? Mathf.Clamp01(remainingTimer / fadeDuration) : 1f;
        float strength = wave * tailFade;

        for (int i = 0; i < slots.Length; i++)
        {
            MaterialSlot s = slots[i];
            if (s.material == null) continue;

            Color blendedBase = Color.Lerp(s.originalColor, activeColor, activeBaseBlend * strength);
            s.material.SetColor(s.colorPropId, blendedBase);

            if (s.supportsEmission)
            {
                s.material.EnableKeyword("_EMISSION");
                Color targetEmission = Color.Lerp(s.originalEmissionColor, activeColor * activeEmissionIntensity, strength);
                s.material.SetColor(EmissionColorId, targetEmission);
            }
        }
    }
}

/// <summary>
/// Routes enemy windup attack telegraphs into the Spider-Man style radial
/// <see cref="DirectionalAttackIndicatorHUD"/> instead of drawing world-space
/// overhead icons or glowing rings on the enemy.
/// </summary>
public sealed class AttackWarningSignal
{
    private readonly Transform owner;

    public AttackWarningSignal(Transform owner, bool compact = false)
    {
        this.owner = owner;
    }

    public void UpdateVisual(bool active, float normalizedProgress, bool isLowSweep, Camera cam, bool unblockable = false)
    {
        DirectionalAttackIndicatorHUD.ReportIncomingAttack(owner, active, normalizedProgress, isLowSweep, unblockable);
    }

    public void Dispose()
    {
        DirectionalAttackIndicatorHUD.UnregisterAttacker(owner);
    }
}
