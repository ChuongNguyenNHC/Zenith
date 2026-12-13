using UnityEngine;

/// <summary>
/// Attached to natural Stage 1 rivers, brooks, creeks, and ponds (using Stage1_StreamWater.mat).
/// When the player wades into real water, cools Sunburn rapidly and keeps the Cooled state active.
/// </summary>
public sealed class NaturalWaterCoolingZone : MonoBehaviour
{
    [SerializeField] private float surfaceGraceAbove = 0.65f;
    [SerializeField] private float depthGraceBelow = 2.60f;
    [SerializeField] private float coolRatePerSecond = 45.0f;
    [SerializeField] private float lingerCooledDuration = 3.5f;

    private Renderer waterRenderer;
    private PlayerSunburnController cachedSunburn;
    private CharacterController cachedCc;
    private bool playerInsideThisWater;

    private void Awake()
    {
        waterRenderer = GetComponent<Renderer>();
    }

    private void OnDisable()
    {
        if (playerInsideThisWater && cachedSunburn != null)
        {
            cachedSunburn.UnregisterWaterZone(this);
            playerInsideThisWater = false;
        }
    }

    private void Update()
    {
        if (waterRenderer == null)
        {
            waterRenderer = GetComponent<Renderer>();
            if (waterRenderer == null) return;
        }

        if (cachedSunburn == null)
        {
            cachedSunburn = FindAnyObjectByType<PlayerSunburnController>();
            if (cachedSunburn != null) cachedCc = cachedSunburn.GetComponent<CharacterController>();
        }
        if (cachedSunburn == null || !cachedSunburn.IsActive) return;

        Bounds b = waterRenderer.bounds;
        Vector3 pPos = cachedSunburn.transform.position;
        float feetY = cachedCc != null ? cachedCc.bounds.min.y : (pPos.y - 0.9f);
        float surfaceY = b.max.y;

        bool insideXZ = pPos.x >= b.min.x - 0.35f && pPos.x <= b.max.x + 0.35f &&
                        pPos.z >= b.min.z - 0.35f && pPos.z <= b.max.z + 0.35f;
        bool insideY = feetY <= surfaceY + surfaceGraceAbove && feetY >= surfaceY - depthGraceBelow;
        bool nowInside = insideXZ && insideY;

        if (nowInside)
        {
            if (!playerInsideThisWater)
            {
                playerInsideThisWater = true;
                cachedSunburn.RegisterWaterZone(this);
            }

            // Continuously cool heat and refresh lingering Cooled buff while wading in natural water
            cachedSunburn.ApplyWaterWadingCooling(coolRatePerSecond * Time.deltaTime, lingerCooledDuration);
        }
        else if (playerInsideThisWater)
        {
            playerInsideThisWater = false;
            cachedSunburn.UnregisterWaterZone(this);
        }
    }
}
