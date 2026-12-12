using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Physical 3D enemy skill projectile supporting:
/// - ShadowFanKunai: fast darting kunai thrown in a 3-knife spread by Agile Scouts/Assassins.
/// - CrescentBladeWave: wide horizontal ivory-gold sword energy wave launched by Swordsmen/Duelists.
/// Fully counterable via PlayerController.ReceiveEnemyAttack (Timed Parry deflects cleanly & cools
/// Sunburn; Avoid & Step-Dodge slip cleanly past!).
/// </summary>
public sealed class EnemySkillProjectile : MonoBehaviour
{
    public EnemySkillKind SkillKind { get; private set; }
    public bool HasHitOrExpired { get; private set; }

    private Vector3 direction;
    private float speed;
    private float damage;
    private float knockback;
    private float hitRadius;
    private float maxDistance;
    private float traveled;
    private bool isGuardCrush;
    private IEnemyAttackSource sourceEnemy;
    private Transform ownerRoot;
    private PlayerController cachedPlayer;
    private Material ownedMat;
    private Material ownedTrailMat;

    public static EnemySkillProjectile Spawn(
        EnemySkillKind kind,
        Vector3 origin,
        Vector3 dir,
        float speed,
        float damage,
        float knockback,
        float maxRange,
        IEnemyAttackSource source,
        Transform owner,
        bool guardCrush = false)
    {
        var go = new GameObject($"EnemySkill_{kind}");
        Vector3 flatDir = new Vector3(dir.x, 0f, dir.z);
        if (flatDir.sqrMagnitude < 0.0001f) flatDir = Vector3.forward;
        flatDir.Normalize();

        go.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(flatDir, Vector3.up));
        var proj = go.AddComponent<EnemySkillProjectile>();
        proj.Initialize(kind, flatDir, speed, damage, knockback, maxRange, source, owner, guardCrush);
        return proj;
    }

    private void Initialize(
        EnemySkillKind kind,
        Vector3 dir,
        float spd,
        float dmg,
        float kb,
        float range,
        IEnemyAttackSource source,
        Transform owner,
        bool guardCrush)
    {
        SkillKind = kind;
        direction = dir;
        speed = Mathf.Max(4f, spd);
        damage = dmg;
        knockback = kb;
        maxDistance = Mathf.Max(3f, range);
        sourceEnemy = source;
        ownerRoot = owner;
        isGuardCrush = guardCrush;
        hitRadius = kind == EnemySkillKind.CrescentBladeWave ? 1.05f : 0.48f;
        cachedPlayer = FindAnyObjectByType<PlayerController>();

        BuildVisual(kind);
    }

    private void BuildVisual(EnemySkillKind kind)
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        Color primaryColor = kind == EnemySkillKind.CrescentBladeWave
            ? new Color(1.0f, 0.90f, 0.56f, 1f)
            : new Color(0.44f, 0.94f, 0.78f, 1f);
        ownedMat = new Material(unlit);
        if (ownedMat.HasProperty("_BaseColor")) ownedMat.SetColor("_BaseColor", primaryColor * 1.35f);
        if (ownedMat.HasProperty("_Color")) ownedMat.SetColor("_Color", primaryColor * 1.35f);

        if (kind == EnemySkillKind.CrescentBladeWave)
        {
            // Sleek 5-segment glowing crescent sword-energy arc gliding horizontally
            for (int i = -2; i <= 2; i++)
            {
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = $"ArcSeg_{i + 2}";
                seg.transform.SetParent(transform, false);
                EnemyWeaponRig.StripAllColliders(seg);
                float t = i / 2f;
                seg.transform.localPosition = new Vector3(i * 0.34f, 0f, -t * t * 0.36f);
                seg.transform.localRotation = Quaternion.Euler(0f, i * 22f, 0f);
                float edgeTaper = 1f - Mathf.Abs(t) * 0.45f;
                seg.transform.localScale = new Vector3(0.42f, 0.055f * edgeTaper, 0.14f * edgeTaper);
                var r = seg.GetComponent<Renderer>();
                r.sharedMaterial = ownedMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
        else
        {
            // Sleek elongated 3D kunai blade
            var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blade.name = "KunaiBlade";
            blade.transform.SetParent(transform, false);
            EnemyWeaponRig.StripAllColliders(blade);
            blade.transform.localScale = new Vector3(0.05f, 0.04f, 0.56f);
            var r = blade.GetComponent<Renderer>();
            r.sharedMaterial = ownedMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // Crisp alpha-fading glowing flight trail (Sprites/Default honors vertex alpha gradients cleanly in URP)
        var tr = gameObject.AddComponent<TrailRenderer>();
        tr.time = kind == EnemySkillKind.CrescentBladeWave ? 0.18f : 0.14f;
        tr.minVertexDistance = 0.06f;
        tr.startWidth = kind == EnemySkillKind.CrescentBladeWave ? 0.32f : 0.075f;
        tr.endWidth = 0.0f;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.receiveShadows = false;
        Shader trailShader = Shader.Find("Sprites/Default") ?? unlit;
        ownedTrailMat = new Material(trailShader);
        if (ownedTrailMat.HasProperty("_Color")) ownedTrailMat.SetColor("_Color", Color.white);
        tr.sharedMaterial = ownedTrailMat;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(primaryColor, 0f), new GradientColorKey(primaryColor * 0.55f, 1f) },
            new[] { new GradientAlphaKey(0.88f, 0f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = grad;
    }

    private void Update()
    {
        if (HasHitOrExpired) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float stepDist = speed * dt;
        Vector3 prevPos = transform.position;
        Vector3 nextPos = prevPos + direction * stepDist;

        // World obstacle check (ignore owner & trigger volumes)
        if (Physics.Raycast(prevPos, direction, out RaycastHit hit, stepDist + 0.15f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (ownerRoot == null || !hit.transform.IsChildOf(ownerRoot))
            {
                var hitPlayer = hit.transform.GetComponentInParent<PlayerController>();
                if (hitPlayer != null)
                {
                    DeliverToPlayer(hitPlayer);
                    return;
                }
                Expire();
                return;
            }
        }

        transform.position = nextPos;
        traveled += stepDist;

        // Direct planar proximity check against player (handles waist/chest height cleanly)
        if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<PlayerController>();
        if (cachedPlayer != null && (cachedPlayer.Health == null || !cachedPlayer.Health.IsDead))
        {
            Vector3 pPos = cachedPlayer.transform.position;
            float dx = pPos.x - nextPos.x;
            float dz = pPos.z - nextPos.z;
            float dy = Mathf.Abs((pPos.y + 0.9f) - nextPos.y);
            if ((dx * dx + dz * dz) <= (hitRadius * hitRadius) && dy <= 1.65f)
            {
                DeliverToPlayer(cachedPlayer);
                return;
            }
        }

        if (traveled >= maxDistance)
        {
            Expire();
        }
    }

    private void DeliverToPlayer(PlayerController player)
    {
        if (HasHitOrExpired) return;
        HasHitOrExpired = true;
        player.ReceiveEnemyAttack(transform, knockback, sourceEnemy, AttackHeight.HighMid, damage, isGuardCrush);
        Destroy(gameObject);
    }

    private void Expire()
    {
        HasHitOrExpired = true;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (ownedMat != null) Destroy(ownedMat);
        if (ownedTrailMat != null) Destroy(ownedTrailMat);
    }
}
