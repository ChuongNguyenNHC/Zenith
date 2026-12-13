using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Developer Free-Fly mode for fast map traversal & testing (Editor / Development Builds only).
/// Toggle with [F2]:
/// - WASD: fly relative to camera forward/right
/// - Space: ascend | LeftCtrl / C: descend
/// - LeftShift: boost speed (65 m/s vs 24 m/s normal)
/// </summary>
public sealed class DevFlyModeController : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private const float BaseFlySpeed = 24f;
    private const float BoostFlySpeed = 65f;

    private static DevFlyModeController instance;

    private bool isFlying;
    private PlayerController player;
    private CharacterController charController;
    private GUIStyle badgeStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("DevFlyModeController");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<DevFlyModeController>();
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene _, LoadSceneMode __)
    {
        if (instance != null)
        {
            instance.isFlying = false;
            instance.player = null;
            instance.charController = null;
        }
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.f2Key.wasPressedThisFrame)
        {
            ToggleFlyMode();
        }
    }

    private void LateUpdate()
    {
        if (!isFlying) return;
        if (player == null)
        {
            ResolvePlayer();
            if (player == null) { isFlying = false; return; }
        }
        if (PauseMenuController.IsPaused || PlayerController.IsInventoryOpenAny) return;

        var kb = Keyboard.current;
        if (kb == null) return;

        Camera cam = Camera.main;
        Vector3 fwd = cam != null ? cam.transform.forward : player.transform.forward;
        Vector3 right = cam != null ? cam.transform.right : player.transform.right;

        Vector3 move = Vector3.zero;
        if (kb.wKey.isPressed) move += fwd;
        if (kb.sKey.isPressed) move -= fwd;
        if (kb.dKey.isPressed) move += right;
        if (kb.aKey.isPressed) move -= right;
        if (kb.spaceKey.isPressed) move += Vector3.up;
        if (kb.leftCtrlKey.isPressed || kb.cKey.isPressed) move += Vector3.down;

        if (move.sqrMagnitude > 0.001f)
        {
            move.Normalize();
            float speed = kb.leftShiftKey.isPressed ? BoostFlySpeed : BaseFlySpeed;
            player.transform.position += move * (speed * Time.unscaledDeltaTime);

            Vector3 flat = new Vector3(fwd.x, 0f, fwd.z);
            if (flat.sqrMagnitude > 0.001f)
            {
                player.transform.rotation = Quaternion.Slerp(
                    player.transform.rotation,
                    Quaternion.LookRotation(flat.normalized, Vector3.up),
                    Time.unscaledDeltaTime * 12f);
            }
        }
    }

    private void ToggleFlyMode()
    {
        ResolvePlayer();
        if (player == null) return;

        isFlying = !isFlying;
        if (isFlying)
        {
            if (charController != null) charController.enabled = false;
            player.enabled = false;
        }
        else
        {
            // Keep player safely above ground when exiting fly mode
            Vector3 pos = player.transform.position;
            if (Physics.Raycast(pos + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 5f, ~(1 << 30), QueryTriggerInteraction.Ignore))
            {
                if (pos.y < hit.point.y + 0.05f) pos.y = hit.point.y + 0.1f;
            }
            player.transform.position = pos;
            if (charController != null) charController.enabled = true;
            player.enabled = true;
            Physics.SyncTransforms();
        }
    }

    private void ResolvePlayer()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (player != null && charController == null) charController = player.GetComponent<CharacterController>();
    }

    private void OnGUI()
    {
        if (!isFlying) return;
        if (badgeStyle == null)
        {
            badgeStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            badgeStyle.normal.textColor = new Color(1f, 0.92f, 0.55f, 1f);
        }
        GUI.Box(new Rect(Screen.width * 0.5f - 230f, 12f, 460f, 28f),
            "FLY MODE [F2 tắt]  •  WASD bay  •  Space/Ctrl lên/xuống  •  Shift tăng tốc",
            badgeStyle);
    }
#endif
}
