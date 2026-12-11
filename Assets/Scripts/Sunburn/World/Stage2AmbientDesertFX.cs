using UnityEngine;

/// <summary>
/// Lightweight ambient desert life for Stage 2: Xich Nhat Coc — drifts warm sand-gold dust motes
/// around the active camera and keeps distant heat shimmer lightweight (60 FPS PC budget).
/// </summary>
public sealed class Stage2AmbientDesertFX : MonoBehaviour
{
    private ParticleSystem dustMotes;
    private Material dustMat;
    private Transform followCamera;

    private void Awake()
    {
        var go = new GameObject("DesertDustMotes");
        go.transform.SetParent(transform, false);
        dustMotes = go.AddComponent<ParticleSystem>();
        dustMotes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = dustMotes.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.0f, 5.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.startColor = new Color(0.96f, 0.80f, 0.54f, 0.36f);
        main.maxParticles = 90;

        var em = dustMotes.emission;
        em.rateOverTime = 16f;

        var shape = dustMotes.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(26f, 9f, 26f);

        var vel = dustMotes.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.15f, 0.25f);
        vel.z = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);

        Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        if (s != null)
        {
            dustMat = new Material(s) { color = new Color(0.98f, 0.82f, 0.56f, 0.40f) };
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = dustMat;
        }

        dustMotes.Play();
    }

    private void LateUpdate()
    {
        if (followCamera == null && Camera.main != null) followCamera = Camera.main.transform;
        if (followCamera != null && dustMotes != null)
        {
            dustMotes.transform.position = followCamera.position + Vector3.up * 2.0f;
        }
    }

    private void OnDestroy()
    {
        if (dustMat != null) Destroy(dustMat);
    }
}
