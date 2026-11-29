using UnityEngine;

public sealed class BossAoERingVFX : MonoBehaviour
{
    public Renderer ring, wave;
    public ParticleSystem burstEmbers;

    private MaterialPropertyBlock ringBlock;
    private MaterialPropertyBlock waveBlock;
    private float elapsed, radius;

    private void Awake()
    {
        ringBlock = new MaterialPropertyBlock();
        waveBlock = new MaterialPropertyBlock();
        Clear();
    }

    public void Telegraph(float r, float progress)
    {
        if (!ring) return;
        ring.enabled = true;
        ring.transform.localScale = Vector3.one * (2f * r);
        ringBlock.SetFloat("_Progress", progress);
        ring.SetPropertyBlock(ringBlock);
    }

    public void Clear()
    {
        if (ring) ring.enabled = false;
        if (wave) wave.enabled = false;
    }

    public void Burst(float r, int emberCount = 48)
    {
        if (ring) ring.enabled = false;
        if (wave)
        {
            wave.enabled = true;
            radius = r;
            elapsed = 0f;
            UpdateWave(0f);
        }

        EmitBurst(emberCount, r * 0.35f);
    }

    public void EmitBurst(int count, float spawnRadius = 0.8f)
    {
        if (!burstEmbers || count <= 0) return;
        var shape = burstEmbers.shape;
        shape.radius = Mathf.Clamp(spawnRadius, 0.35f, 2.2f);
        burstEmbers.Emit(count);
    }

    private void Update()
    {
        if (!wave || !wave.enabled) return;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / 0.48f);
        UpdateWave(t);
        if (t >= 1f) wave.enabled = false;
    }

    private void UpdateWave(float t)
    {
        float eased = 1f - Mathf.Pow(1f - t, 2.4f);
        wave.transform.localScale = Vector3.one * Mathf.Lerp(0.4f, 2.15f * radius, eased);
        waveBlock.SetFloat("_Alpha", Mathf.Pow(1f - t, 1.3f));
        wave.SetPropertyBlock(waveBlock);
    }
}
