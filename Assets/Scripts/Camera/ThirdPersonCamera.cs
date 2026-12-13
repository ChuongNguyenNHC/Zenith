using UnityEngine;
using UnityEngine.InputSystem;

public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Target To Follow")]
    [Tooltip("Đối tượng nhân vật mà Camera cần bám theo")]
    [SerializeField] private Transform target;

    [Header("Camera Boom Settings")]
    [Tooltip("Điểm neo tính từ chân/tâm nhân vật (X: lệch vai, Y: chiều cao vai/ngực tính từ pivot Player, Z: tiến/lùi)")]
    [SerializeField] private Vector3 pivotOffset = new Vector3(0.24f, 0.52f, 0.0f);

    [Tooltip("Khoảng cách chuẩn từ pivot tới camera")]
    [SerializeField] private float cameraDistance = 5.0f;

    [SerializeField] private float minZoomDistance = 3.2f;
    [SerializeField] private float maxZoomDistance = 7.5f;
    [SerializeField] private float zoomScrollStep = 0.35f;

    [Tooltip("Độ bám mượt vị trí pivot (cao = bám sát tức thì, không rung lắc khi xoay chuột)")]
    [SerializeField] private float followDamping = 22f;

    [Header("Mouse Orbit / Rotation")]
    [SerializeField] private float mouseSensitivityX = 1.2f;
    [SerializeField] private float mouseSensitivityY = 1.0f;
    [SerializeField] private float maxPitch = 65.0f;
    [SerializeField] private float minPitch = -22.0f;

    [Header("Dynamic FOV")]
    [SerializeField] private float baseFov = 62f;
    [SerializeField] private float sprintFovBoost = 4.0f;
    [SerializeField] private float fovDamping = 8f;

    [Header("Target Lock-On Framing")]
    [SerializeField] private float lockOnYawDamping = 12f;
    [SerializeField] private float lockOnPitchTarget = 14f;
    [SerializeField] private float lockOnPitchDamping = 5f;
    [SerializeField] private float lockOnMinHorizontalDistance = 1.0f;
    [SerializeField] private Vector3 lockOnPivotOffset = new Vector3(0.32f, 0.58f, 0.0f);
    [SerializeField] private float lockOnDistanceOffset = 0.65f;

    [Header("Sifu-Style Adaptive Framing")]
    [Tooltip("Bật camera kiểu Sifu: sát lưng khi đi khám phá, lùi ra vừa đủ thấy toàn thân khi có địch, tự đổi vai trái/phải")]
    [SerializeField] private bool sifuFraming = true;
    [Tooltip("Khoảng cách sát lưng khi không có địch (cận vai kiểu Sifu)")]
    [SerializeField] private float exploreDistance = 1.82f;
    [Tooltip("Khoảng cách lùi thêm nhẹ khi chạy nhanh lúc không có địch")]
    [SerializeField] private float exploreSprintDistanceBoost = 0.58f;
    [Tooltip("Khoảng cách khi có địch gần (vừa đủ thấy toàn thân từ đầu tới chân)")]
    [SerializeField] private float combatDistance = 3.60f;
    [Tooltip("Khoảng cách mở thêm nhẹ khi đánh đông (2+ địch) hoặc gặp Boss")]
    [SerializeField] private float crowdExtraDistance = 0.55f;
    [Tooltip("Bán kính phát hiện địch để chuyển sang khung hình chiến đấu")]
    [SerializeField] private float combatDetectRadius = 10.5f;
    [Tooltip("Thời gian giữ khung hình chiến đấu sau khi hết địch để tránh giật ra/vào")]
    [SerializeField] private float combatExitHoldTime = 1.15f;
    [Tooltip("Độ lệch vai phải mặc định (mét — nhân vật đứng bên TRÁI màn hình kiểu Sifu)")]
    [SerializeField] private float exploreShoulderOffset = 0.46f;
    [SerializeField] private float combatShoulderOffset = 0.38f;
    [Tooltip("Tỉ lệ lệch khi cam chuyển sang bên trái (nhỏ = giữ cam gần giữa hơn, không dạt quá sang trái)")]
    [SerializeField, Range(0f, 1f)] private float leftShoulderScale = 0.36f;
    [Tooltip("Thời gian (giây) sau khi hết vật cản / địch bên trái để cam tự trượt êm về lại vai phải (nhân vật bên trái màn hình)")]
    [SerializeField] private float shoulderReturnDelay = 1.25f;
    [Tooltip("Chiều cao pivot khi khám phá / chiến đấu (tính từ tâm Player ~1m trên mặt đất)")]
    [SerializeField] private float explorePivotHeight = 0.58f;
    [SerializeField] private float combatPivotHeight = 0.28f;
    [Tooltip("Tốc độ chuyển mượt khung hình khám phá <-> chiến đấu")]
    [SerializeField] private float framingDamping = 3.6f;
    [Tooltip("Thời gian trượt mượt khi đổi vai trái <-> phải (giây)")]
    [SerializeField] private float shoulderSwapSmoothTime = 0.26f;
    [Tooltip("Khoảng dò vật cản / tường hai bên vai để tự né và đổi vai")]
    [SerializeField] private float shoulderWallProbe = 1.30f;

    [Header("Wall Collision")]
    [SerializeField] private bool enableCollision = true;
    [SerializeField] private LayerMask collisionLayers = ~0;
    [SerializeField] private float collisionRadius = 0.22f;
    [SerializeField] private float minDistance = 0.90f;

    public bool CinematicOverrideActive { get; private set; }
    private Vector3 cinematicPosition, returnPosition;
    private Quaternion cinematicRotation, returnRotation;
    private float cinematicFov, returnFov, returnRemaining, punchRemaining, punchDuration, punchDelta;

    public void SetCinematicOverride(bool active, Vector3 worldPos, Quaternion worldRot, float fov, float dutchRollDeg = 0f)
    {
        if (active)
        {
            cinematicPosition = worldPos;
            cinematicRotation = worldRot * Quaternion.Euler(0, 0, dutchRollDeg);
            cinematicFov = fov;
            transform.SetPositionAndRotation(cinematicPosition, cinematicRotation);
            if (cam) cam.fieldOfView = fov;
            returnRemaining = 0;
        }
        else if (CinematicOverrideActive)
        {
            returnPosition = transform.position;
            returnRotation = transform.rotation;
            returnFov = CurrentFov;
            returnRemaining = .35f;
        }
        CinematicOverrideActive = active;
    }

    public void AddFovPunch(float deltaFov, float duration)
    {
        punchDelta = deltaFov;
        punchDuration = punchRemaining = Mathf.Max(.01f, duration);
    }

    private Camera cam;
    private float currentYaw;
    private float currentPitch = 13.0f;
    private float currentDistance;
    private Vector3 smoothedTargetPos;

    private Transform lockOnTarget;
    private float lockOnBlend;

    private bool isSprinting;
    private float combatBlend;
    private float crowdBlend;
    private float sprintDistBlend;
    private float combatHoldTimer;
    private float shoulderSide = 1f;
    private float shoulderSideVel;
    private float desiredShoulderSide = 1f;
    private float shoulderDecisionTimer;
    private float shoulderReturnTimer;
    private float zoomOffset;
    private float enemyScanTimer;
    private int nearbyEnemyCount;
    private bool nearbyBossPresent;
    private Vector3 nearbyEnemyCentroid;

    public float CombatFramingBlend => combatBlend;
    public float ShoulderSide => shoulderSide;
    private float shakeTimer;
    private float shakeDuration;
    private float shakeIntensity;

    public float CurrentDistance => currentDistance;
    public float CurrentFov => cam != null ? cam.fieldOfView : baseFov;
    public float CurrentYaw => currentYaw;
    public float CurrentPitch => currentPitch;
    public Vector3 PivotOffset => pivotOffset;
    public Transform LockedTarget => lockOnTarget;
    public bool IsLockedOn => lockOnTarget != null && lockOnTarget.gameObject.activeInHierarchy;

    private void Awake()
    {
        cam = GetComponent<Camera>();
    }

    private void Start()
    {
        ReadSettings();
        if (!PauseMenuController.Instance)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (target != null)
        {
            currentYaw = target.eulerAngles.y;
            smoothedTargetPos = target.position;
            if (sifuFraming)
            {
                ScanNearbyEnemies();
                bool startInCombat = nearbyEnemyCount > 0 || IsLockedOn;
                combatBlend = startInCombat ? 1f : 0f;
                crowdBlend = (nearbyEnemyCount >= 2 || nearbyBossPresent) ? 1f : 0f;
                combatHoldTimer = startInCombat ? combatExitHoldTime : 0f;
                currentDistance = Mathf.Lerp(exploreDistance, combatDistance + crowdExtraDistance * crowdBlend, combatBlend);
            }
            else
            {
                currentDistance = cameraDistance;
            }
            ApplyCameraPose(Time.deltaTime);
        }
        else
        {
            currentDistance = sifuFraming ? exploreDistance : cameraDistance;
        }
    }

    private bool invertY, shakeEnabled = true;
    private void OnEnable() => GameSettingsService.OnSettingsChanged += ReadSettings;
    private void OnDisable() => GameSettingsService.OnSettingsChanged -= ReadSettings;
    private void ReadSettings()
    {
        var data = GameSettingsService.Data;
        if (data == null) return;
        ApplySettings(data.mouseSensitivityX, data.mouseSensitivityY, data.invertY, data.cameraShakeEnabled);
    }
    public void ApplySettings(float sensX, float sensY, bool inverted, bool shake)
    {
        mouseSensitivityX = sensX;
        mouseSensitivityY = sensY;
        invertY = inverted;
        shakeEnabled = shake;
        if (!shake) shakeTimer = 0;
    }

    private void Update()
    {
        if (PauseMenuController.Instance) return;
        if (PlayerController.IsInventoryOpenAny) return;
        if (Application.isMobilePlatform) return;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void LateUpdate()
    {
        if (CinematicOverrideActive)
        {
            transform.SetPositionAndRotation(cinematicPosition, cinematicRotation);
            if (cam) cam.fieldOfView = cinematicFov;
            return;
        }
        if (target == null || PauseMenuController.IsPaused || MasterNpcDialogueUI.IsOpen || PlayerController.IsInventoryOpenAny) return;

        if (lockOnTarget != null && !lockOnTarget.gameObject.activeInHierarchy)
        {
            lockOnTarget = null;
        }

        HandleInput();
        UpdateLockOnFraming(Time.deltaTime);
        ApplyCameraPose(Time.deltaTime);
        UpdateDynamicFov(Time.deltaTime);
        if (returnRemaining > 0)
        {
            returnRemaining = Mathf.Max(0, returnRemaining - Time.unscaledDeltaTime);
            float blend = Mathf.SmoothStep(0, 1, 1 - returnRemaining / .35f);
            transform.position = Vector3.Lerp(returnPosition, transform.position, blend);
            transform.rotation = Quaternion.Slerp(returnRotation, transform.rotation, blend);
            cam.fieldOfView = Mathf.Lerp(returnFov, cam.fieldOfView, blend);
        }

    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        if (target != null)
        {
            smoothedTargetPos = target.position;
            currentYaw = target.eulerAngles.y;
        }
    }

    public void SetLockOnTarget(Transform newLockTarget)
    {
        lockOnTarget = newLockTarget;
    }

    public void SetSprinting(bool sprinting)
    {
        isSprinting = sprinting;
    }

    public void AddExternalLookDelta(Vector2 delta)
    {
        if (!IsLockedOn)
        {
            currentYaw += delta.x * mouseSensitivityX * 0.14f;
        }
        currentPitch -= delta.y * mouseSensitivityY * (invertY ? -0.12f : 0.12f);
        currentPitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);
    }

    public void AddImpactShake(float intensity, float duration)
    {
        if (!shakeEnabled) return;
        shakeIntensity = Mathf.Max(shakeIntensity, intensity);
        shakeDuration = Mathf.Max(duration, 0.01f);
        shakeTimer = shakeDuration;
    }

    private void HandleInput()
    {
        if (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 mouseDelta = Mouse.current.delta.ReadValue();
            if (!IsLockedOn)
            {
                currentYaw += mouseDelta.x * mouseSensitivityX * 0.1f;

                float scrollY = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) >= 1f)
                {
                    if (sifuFraming)
                    {
                        zoomOffset = Mathf.Clamp(zoomOffset - Mathf.Sign(scrollY) * zoomScrollStep, -0.6f, 1.8f);
                    }
                    else
                    {
                        cameraDistance = Mathf.Clamp(
                            cameraDistance - Mathf.Sign(scrollY) * zoomScrollStep,
                            minZoomDistance,
                            maxZoomDistance);
                    }
                }
            }
            currentPitch -= mouseDelta.y * mouseSensitivityY * (invertY ? -0.1f : 0.1f);
            currentPitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);
        }
    }

    private void UpdateLockOnFraming(float dt)
    {
        bool locked = IsLockedOn;
        lockOnBlend = Mathf.Lerp(lockOnBlend, locked ? 1f : 0f, 1f - Mathf.Exp(-10f * dt));
        if (!locked) return;

        Vector3 toEnemy = lockOnTarget.position - target.position;
        Vector3 toEnemyFlat = new Vector3(toEnemy.x, 0f, toEnemy.z);
        if (toEnemyFlat.sqrMagnitude >= lockOnMinHorizontalDistance * lockOnMinHorizontalDistance)
        {
            float targetYaw = Quaternion.LookRotation(toEnemyFlat).eulerAngles.y;
            currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, 1f - Mathf.Exp(-lockOnYawDamping * dt));
        }

        currentPitch = Mathf.Lerp(currentPitch, lockOnPitchTarget, 1f - Mathf.Exp(-lockOnPitchDamping * dt));
    }

    private void ApplyCameraPose(float dt)
    {
        // Smooth ONLY the target pivot position so orbiting the mouse never causes chord lag/wobble.
        float pivotAlpha = 1f - Mathf.Exp(-followDamping * dt);
        smoothedTargetPos = Vector3.Lerp(smoothedTargetPos, target.position, pivotAlpha);

        Quaternion targetRotation = Quaternion.Euler(currentPitch, currentYaw, 0.0f);
        Vector3 effectivePivot;
        float baseDistance;
        if (sifuFraming)
        {
            UpdateSifuFraming(dt, targetRotation);
            float c = Mathf.Max(combatBlend, lockOnBlend);
            float baseShoulder = Mathf.Lerp(exploreShoulderOffset, combatShoulderOffset, c);
            // Right shoulder (+1) uses full Sifu offset (player on left); left side (-1) stays closer to center
            float signedShoulder = shoulderSide >= 0f ? shoulderSide : shoulderSide * leftShoulderScale;
            float shoulder = baseShoulder * signedShoulder;
            float exploreH = Mathf.Lerp(explorePivotHeight, combatPivotHeight + 0.14f, sprintDistBlend);
            float height = Mathf.Lerp(exploreH, combatPivotHeight, c);
            effectivePivot = new Vector3(shoulder, height, 0f);

            float exploreTargetDist = exploreDistance + exploreSprintDistanceBoost * sprintDistBlend;
            float combatTargetDist = combatDistance + crowdExtraDistance * crowdBlend;
            baseDistance = Mathf.Max(minDistance, Mathf.Lerp(exploreTargetDist, combatTargetDist, c) + zoomOffset);
        }
        else
        {
            effectivePivot = Vector3.Lerp(pivotOffset, lockOnPivotOffset, lockOnBlend);
            baseDistance = cameraDistance + lockOnDistanceOffset * lockOnBlend;
        }
        // Keep pivot height world-up so pitching up/down never dips the shoulder anchor into the ground
        Quaternion yawOnly = Quaternion.Euler(0f, currentYaw, 0f);
        Vector3 centerAnchor = smoothedTargetPos + Vector3.up * effectivePivot.y;
        Vector3 lateralOffset = yawOnly * new Vector3(effectivePivot.x, 0f, effectivePivot.z);
        if (enableCollision && lateralOffset.sqrMagnitude > 0.0001f)
        {
            float latMag = lateralOffset.magnitude;
            float safeMag = MeasureUnobstructedDistance(centerAnchor, lateralOffset / latMag, latMag, collisionRadius);
            lateralOffset = (lateralOffset / latMag) * Mathf.Max(0f, safeMag - 0.04f);
        }
        Vector3 pivotPoint = centerAnchor + lateralOffset;

        float desiredDistance = enableCollision
            ? ComputeCollisionDistance(pivotPoint, targetRotation * Vector3.back, baseDistance)
            : baseDistance;

        // Pull in fast on wall contact, recover smoothly when clearing walls.
        float distRate = desiredDistance < currentDistance ? 35f : 12f;
        currentDistance = Mathf.Lerp(currentDistance, desiredDistance, 1f - Mathf.Exp(-distRate * dt));

        Vector3 shakeOffset = Vector3.zero;
        if (shakeTimer > 0f)
        {
            shakeTimer -= dt;
            float falloff = Mathf.Clamp01(shakeTimer / shakeDuration);
            shakeOffset = Random.insideUnitSphere * (shakeIntensity * falloff);
            if (shakeTimer <= 0f) shakeIntensity = 0f;
        }

        transform.position = pivotPoint - (targetRotation * Vector3.forward * currentDistance) + shakeOffset;
        transform.rotation = targetRotation;
    }

    private void ScanNearbyEnemies()
    {
        nearbyEnemyCount = 0;
        nearbyBossPresent = false;
        Vector3 weightedSum = Vector3.zero;
        float totalWeight = 0f;

        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        float r2 = combatDetectRadius * combatDetectRadius;
        for (int i = 0; i < enemies.Length; i++)
        {
            GameObject e = enemies[i];
            if (!IsLivingEnemy(e)) continue;

            Vector3 d = e.transform.position - target.position;
            d.y = 0f;
            float sqrDist = d.sqrMagnitude;
            if (sqrDist > r2) continue;

            // Closer enemies have stronger framing weight than distant ones
            float weight = 1f / (1f + Mathf.Sqrt(sqrDist) * 0.35f);
            weightedSum += e.transform.position * weight;
            totalWeight += weight;
            nearbyEnemyCount++;

            if (e.GetComponent<LavaBossController>() != null)
            {
                nearbyBossPresent = true;
            }
        }

        if (totalWeight > 0.0001f)
        {
            nearbyEnemyCentroid = weightedSum / totalWeight;
        }
    }

    private static bool IsLivingEnemy(GameObject e)
    {
        if (e == null || !e.activeInHierarchy) return false;
        if (e.TryGetComponent<DesertEnemyController>(out var desert) && desert.IsDead) return false;
        if (e.TryGetComponent<LavaBossController>(out var boss) && boss.State == LavaBossController.Mode.Dead) return false;
        return true;
    }

    private void UpdateSifuFraming(float dt, Quaternion viewRot)
    {
        // 1. Scan nearby living enemies (throttled for zero GC/CPU spikes)
        enemyScanTimer -= dt;
        if (enemyScanTimer <= 0f)
        {
            enemyScanTimer = 0.14f;
            ScanNearbyEnemies();
        }

        bool enemyDetected = nearbyEnemyCount > 0 || IsLockedOn;
        if (enemyDetected)
        {
            combatHoldTimer = combatExitHoldTime;
        }
        else if (combatHoldTimer > 0f)
        {
            combatHoldTimer -= dt;
        }

        bool inCombat = enemyDetected || combatHoldTimer > 0f;
        float frameAlpha = 1f - Mathf.Exp(-framingDamping * dt);
        combatBlend = Mathf.Lerp(combatBlend, inCombat ? 1f : 0f, frameAlpha);

        bool hasCrowd = nearbyEnemyCount >= 2 || nearbyBossPresent;
        crowdBlend = Mathf.Lerp(crowdBlend, (inCombat && hasCrowd) ? 1f : 0f, frameAlpha);
        sprintDistBlend = Mathf.Lerp(sprintDistBlend, (!inCombat && isSprinting) ? 1f : 0f, 1f - Mathf.Exp(-4.5f * dt));

        // 2. Decide shoulder side (+1 = Right shoulder / player on LEFT [default home]; -1 = Near-center left)
        Quaternion yawOnly = Quaternion.Euler(0f, currentYaw, 0f);
        Vector3 camRight = yawOnly * Vector3.right;
        Vector3 camBack = viewRot * Vector3.back;
        // Player root is at waist (~1m above ground); +0.48m puts probe at chest/shoulder height (~1.48m)
        Vector3 probeOrigin = smoothedTargetPos + Vector3.up * 0.48f;

        float activeShoulderMag = Mathf.Lerp(exploreShoulderOffset, combatShoulderOffset, Mathf.Max(combatBlend, lockOnBlend));
        float boomProbeDist = Mathf.Min(Mathf.Lerp(exploreDistance, combatDistance, combatBlend), 2.1f);

        float rightClearance = MeasureShoulderClearance(probeOrigin, camRight, camBack, activeShoulderMag, boomProbeDist);
        float leftClearance = MeasureShoulderClearance(probeOrigin, -camRight, camBack, activeShoulderMag * leftShoulderScale, boomProbeDist);

        bool rightTight = rightClearance < 0.72f;
        bool leftTight = leftClearance < 0.72f;
        bool rightOpenForReturn = !rightTight && rightClearance >= 0.82f;
        bool urgentWallSwap = false;
        float wantSide = desiredShoulderSide;

        float enemyLateral = 0f;
        bool enemyPullingLeft = false;
        if (enemyDetected)
        {
            Vector3 focus = IsLockedOn ? lockOnTarget.position : nearbyEnemyCentroid;
            enemyLateral = Vector3.Dot(focus - target.position, camRight);
            enemyPullingLeft = enemyLateral < -0.75f;
        }

        // Priority 1: Obstacle / wall / doorway avoidance
        if (desiredShoulderSide > 0f && rightClearance + 0.28f < leftClearance && rightTight)
        {
            wantSide = -1f;
            urgentWallSwap = true;
            shoulderReturnTimer = shoulderReturnDelay;
        }
        else if (desiredShoulderSide < 0f && leftClearance + 0.28f < rightClearance && leftTight)
        {
            wantSide = 1f;
            urgentWallSwap = true;
            shoulderReturnTimer = 0f;
        }
        else if (enemyDetected)
        {
            // Priority 2: Frame enemies cleanly while biasing back to preferred right shoulder
            if (enemyLateral > 0.45f && !rightTight)
            {
                wantSide = 1f;
                shoulderReturnTimer = 0f;
            }
            else if (enemyPullingLeft && !leftTight)
            {
                wantSide = -1f;
                shoulderReturnTimer = shoulderReturnDelay;
            }
            else if (desiredShoulderSide < 0f && rightOpenForReturn)
            {
                // Enemy centered / cleared from left — smoothly auto-return to preferred right shoulder
                shoulderReturnTimer -= dt;
                if (shoulderReturnTimer <= 0f)
                {
                    wantSide = 1f;
                }
            }
        }
        else if (desiredShoulderSide < 0f)
        {
            // Priority 3: Automatically return to right shoulder (player on left of screen) once clear
            if (rightOpenForReturn)
            {
                shoulderReturnTimer -= dt;
                if (shoulderReturnTimer <= 0f)
                {
                    wantSide = 1f;
                }
            }
            else
            {
                shoulderReturnTimer = shoulderReturnDelay * 0.65f;
            }
        }

        // Hysteresis prevents rapid left-right flickering; wall-avoidance bypasses cooldown
        shoulderDecisionTimer -= dt;
        if (!Mathf.Approximately(wantSide, desiredShoulderSide) && (urgentWallSwap || shoulderDecisionTimer <= 0f))
        {
            desiredShoulderSide = wantSide;
            if (desiredShoulderSide < 0f)
            {
                shoulderReturnTimer = shoulderReturnDelay;
            }
            shoulderDecisionTimer = urgentWallSwap ? 0.35f : 0.55f;
        }

        shoulderSide = Mathf.SmoothDamp(shoulderSide, desiredShoulderSide, ref shoulderSideVel, Mathf.Max(0.08f, shoulderSwapSmoothTime));
    }

    private float MeasureShoulderClearance(Vector3 origin, Vector3 sideDir, Vector3 backDir, float shoulderOffset, float boomProbeDist)
    {
        float sideClear = MeasureUnobstructedDistance(origin, sideDir, shoulderWallProbe, 0.20f) / Mathf.Max(0.1f, shoulderWallProbe);
        Vector3 shoulderAnchor = origin + sideDir * (shoulderOffset * Mathf.Clamp01(sideClear));
        float backClear = MeasureUnobstructedDistance(shoulderAnchor, backDir, boomProbeDist, collisionRadius) / Mathf.Max(0.1f, boomProbeDist);
        return Mathf.Min(sideClear, backClear * 0.95f + 0.05f);
    }

    private float MeasureUnobstructedDistance(Vector3 origin, Vector3 direction, float maxDist, float radius)
    {
        RaycastHit[] hits = Physics.SphereCastAll(
            origin,
            radius,
            direction,
            maxDist,
            collisionLayers,
            QueryTriggerInteraction.Ignore);

        float closest = maxDist;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;
            if (col.gameObject.layer == SunShadeMeshCaster.ShadeLayer) continue;
            if (IsInvisibleBoundary(col)) continue;
            if (col.transform == target || col.transform.IsChildOf(target)) continue;
            if (col.CompareTag("Enemy") || col.CompareTag("Player")) continue;
            if (hits[i].distance < closest) closest = hits[i].distance;
        }
        return closest;
    }

    private float ComputeCollisionDistance(Vector3 pivotPoint, Vector3 backDirection, float maxTargetDistance)
    {
        RaycastHit[] hits = Physics.SphereCastAll(
            pivotPoint,
            collisionRadius,
            backDirection,
            maxTargetDistance,
            collisionLayers,
            QueryTriggerInteraction.Ignore);

        float closest = maxTargetDistance;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;
            if (col.gameObject.layer == SunShadeMeshCaster.ShadeLayer) continue;
            if (IsInvisibleBoundary(col)) continue;
            if (col.transform == target || col.transform.IsChildOf(target)) continue;
            if (col.CompareTag("Enemy") || col.CompareTag("Player")) continue;

            if (hits[i].distance < closest)
            {
                closest = hits[i].distance;
            }
        }

        return Mathf.Clamp(closest, minDistance, maxTargetDistance);
    }

    private static bool IsInvisibleBoundary(Collider col)
    {
        string n = col.gameObject.name;
        return n.IndexOf("BoundaryBarrier", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("BoundaryWall", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("InvisibleCeiling", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void UpdateDynamicFov(float dt)
    {
        if (cam == null) return;
        float targetFov = isSprinting ? baseFov + sprintFovBoost : baseFov;
        if (punchRemaining > 0)
        {
            punchRemaining = Mathf.Max(0, punchRemaining - Time.unscaledDeltaTime);
            float offset = punchDelta * Mathf.Sin(Mathf.PI * punchRemaining / punchDuration);
            cam.fieldOfView = targetFov + offset;
            return;
        }
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, 1f - Mathf.Exp(-fovDamping * dt));
    }
}
