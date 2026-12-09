using System;
using UnityEngine;

namespace Zenith.Environment
{
    /// <summary>
    /// Animates Stage 1 drifting 3D clouds and circling valley birds with zero per-frame allocations.
    /// </summary>
    public sealed class Stage1AmbientLife : MonoBehaviour
    {
        [Serializable]
        public struct BirdFlock
        {
            public Transform root;
            public Vector3 center;
            public float radius;
            public float speedDeg;
            public float startAngleDeg;
            public float flapSpeed;
            public Transform[] leftWings;
            public Transform[] rightWings;
        }

        [Header("Drifting 3D Clouds")]
        [SerializeField] private Transform[] clouds = Array.Empty<Transform>();
        [SerializeField] private float[] cloudSpeeds = Array.Empty<float>();
        [SerializeField] private float wrapHalfX = 240f;

        [Header("Circling Valley Birds")]
        [SerializeField] private BirdFlock[] flocks = Array.Empty<BirdFlock>();

        public void Configure(Transform[] cloudTransforms, float[] speeds, float halfExtentX, BirdFlock[] birdFlocks)
        {
            clouds = cloudTransforms ?? Array.Empty<Transform>();
            cloudSpeeds = speeds ?? Array.Empty<float>();
            wrapHalfX = Mathf.Max(50f, halfExtentX);
            flocks = birdFlocks ?? Array.Empty<BirdFlock>();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;

            if (clouds != null && cloudSpeeds != null)
            {
                int count = Mathf.Min(clouds.Length, cloudSpeeds.Length);
                for (int i = 0; i < count; i++)
                {
                    Transform cloud = clouds[i];
                    if (cloud == null)
                    {
                        continue;
                    }

                    Vector3 pos = cloud.localPosition;
                    pos.x += cloudSpeeds[i] * dt;
                    if (pos.x > wrapHalfX)
                    {
                        pos.x = -wrapHalfX;
                    }
                    else if (pos.x < -wrapHalfX)
                    {
                        pos.x = wrapHalfX;
                    }

                    cloud.localPosition = pos;
                }
            }

            if (flocks != null)
            {
                for (int f = 0; f < flocks.Length; f++)
                {
                    BirdFlock flock = flocks[f];
                    if (flock.root == null)
                    {
                        continue;
                    }

                    float angleDeg = flock.startAngleDeg + flock.speedDeg * t;
                    float rad = angleDeg * Mathf.Deg2Rad;
                    float bob = Mathf.Sin(t * 0.9f + f * 1.7f) * 1.4f;

                    Vector3 nextPos = new Vector3(
                        flock.center.x + Mathf.Cos(rad) * flock.radius,
                        flock.center.y + bob,
                        flock.center.z + Mathf.Sin(rad) * flock.radius);

                    // Tangent direction along circle (d/d_theta of (cos, sin) = (-sin, cos), multiplied by sign of speed)
                    float dirSign = flock.speedDeg >= 0f ? 1f : -1f;
                    Vector3 tangent = new Vector3(-Mathf.Sin(rad) * dirSign, 0f, Mathf.Cos(rad) * dirSign);
                    flock.root.position = nextPos;
                    if (tangent.sqrMagnitude > 0.0001f)
                    {
                        flock.root.rotation = Quaternion.LookRotation(tangent, Vector3.up);
                    }

                    if (flock.leftWings != null && flock.rightWings != null)
                    {
                        int wingCount = Mathf.Min(flock.leftWings.Length, flock.rightWings.Length);
                        for (int w = 0; w < wingCount; w++)
                        {
                            float flap = Mathf.Sin(t * flock.flapSpeed + w * 1.25f + f) * 28f;
                            Transform lw = flock.leftWings[w];
                            Transform rw = flock.rightWings[w];
                            if (lw != null)
                            {
                                lw.localRotation = Quaternion.Euler(0f, 0f, flap);
                            }
                            if (rw != null)
                            {
                                rw.localRotation = Quaternion.Euler(0f, 0f, -flap);
                            }
                        }
                    }
                }
            }
        }
    }
}
