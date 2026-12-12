using UnityEngine;

/// <summary>
/// Lightweight runtime perimeter failsafe paired with solid physical boundary walls.
/// Ensures the player can never escape outside playable valley bounds or fall into the void,
/// even under extreme knockback, jump, or step-dodge velocities.
/// </summary>
public sealed class MapBoundaryClamp : MonoBehaviour
{
    [SerializeField] private float minX = -232f;
    [SerializeField] private float maxX = 232f;
    [SerializeField] private float minZ = -232f;
    [SerializeField] private float maxZ = 232f;
    [SerializeField] private float minY = -20f;
    [SerializeField] private Vector3 fallbackSafePosition = new Vector3(0f, 4.2f, -162f);

    public Bounds PlayableBounds => new Bounds(
        new Vector3((minX + maxX) * 0.5f, 40f, (minZ + maxZ) * 0.5f),
        new Vector3(maxX - minX, 140f, maxZ - minZ));

    private PlayerController cachedPlayer;
    private CharacterController cachedController;

    public void Configure(float xMin, float xMax, float zMin, float zMax, Vector3 safeFallback)
    {
        minX = xMin;
        maxX = xMax;
        minZ = zMin;
        maxZ = zMax;
        fallbackSafePosition = safeFallback;
    }

    private void LateUpdate()
    {
        if (cachedPlayer == null)
        {
            cachedPlayer = FindAnyObjectByType<PlayerController>();
            if (cachedPlayer != null) cachedController = cachedPlayer.GetComponent<CharacterController>();
        }
        if (cachedPlayer == null) return;

        Vector3 pos = cachedPlayer.transform.position;
        bool outXZ = pos.x < minX || pos.x > maxX || pos.z < minZ || pos.z > maxZ;
        bool fellBelow = pos.y < minY;
        if (!outXZ && !fellBelow) return;

        Vector3 target = fellBelow
            ? fallbackSafePosition
            : new Vector3(Mathf.Clamp(pos.x, minX, maxX), pos.y, Mathf.Clamp(pos.z, minZ, maxZ));

        if (cachedController != null && cachedController.enabled)
        {
            cachedController.enabled = false;
            cachedPlayer.transform.position = target;
            cachedController.enabled = true;
        }
        else
        {
            cachedPlayer.transform.position = target;
        }
        Physics.SyncTransforms();
    }
}
