using UnityEngine;

[RequireComponent(typeof(Light))]
public sealed class BossArenaTorch : MonoBehaviour
{
    Light flame;
    float seed;
    void Awake()
    {
        flame = GetComponent<Light>();
        seed = transform.position.x * 1.73f + transform.position.z * 2.31f;
    }
    void Update()
    {
        flame.intensity = 4.2f * Mathf.Lerp(.82f, 1.12f, Mathf.PerlinNoise(seed, Time.time * 3.2f));
    }
}
