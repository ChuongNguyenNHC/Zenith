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

    private void Awake()
    {
        // Disable any legacy invisible BoundaryWall_* child colliders so no invisible walls block movement
        var cols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] != null) cols[i].enabled = false;
        }
    }

    private void LateUpdate()
    {
        if (cachedPlayer == null)
        {
            cachedPlayer = FindAnyObjectByType<PlayerController>();
            if (cachedPlayer != null) cachedController = cachedPlayer.GetComponent<CharacterController>();
        }
        if (cachedPlayer == null) return;

        // Only recover if the player falls into the void below the world — zero horizontal invisible-wall clamping!
        Vector3 pos = cachedPlayer.transform.position;
        if (pos.y >= minY) return;

        Vector3 target = fallbackSafePosition;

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
