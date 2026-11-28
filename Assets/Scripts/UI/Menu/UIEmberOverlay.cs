using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lightweight zero-allocation 2D UI ember spark field rendered cleanly over Key Art
/// with soft radial glow sprites and organic diagonal drift.
/// </summary>
public class UIEmberOverlay : MonoBehaviour
{
    public Sprite emberSprite;
    public int emberCount = 38;

    private struct Ember
    {
        public RectTransform rect;
        public Image image;
        public Vector2 pos;
        public Vector2 velocity;
        public float phase;
        public float wobbleAmp;
        public float wobbleFreq;
        public float life;
        public float maxLife;
        public float baseSize;
        public Color baseColor;
    }

    private static readonly Color[] Palette =
    {
        new Color(1.00f, 0.62f, 0.22f, 1f), // Hot ember amber
        new Color(0.95f, 0.34f, 0.14f, 1f), // Vermilion spark
        new Color(1.00f, 0.84f, 0.44f, 1f), // Forged gold glint
    };

    private Ember[] embers;
    private RectTransform container;

    private void Awake()
    {
        container = (RectTransform)transform;
        if (!emberSprite || emberCount <= 0) return;

        embers = new Ember[emberCount];
        for (int i = 0; i < emberCount; i++)
        {
            GameObject go = new GameObject($"Ember_{i}", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(container, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);

            Image img = go.GetComponent<Image>();
            img.sprite = emberSprite;
            img.raycastTarget = false;

            embers[i] = new Ember { rect = rt, image = img };
            Respawn(ref embers[i], prewarm: true);
        }
    }

    private void Update()
    {
        if (embers == null) return;
        float dt = Time.unscaledDeltaTime;
        Vector2 size = container.rect.size;
        if (size.x < 10f || size.y < 10f) size = new Vector2(1920f, 1080f);

        for (int i = 0; i < embers.Length; i++)
        {
            ref Ember e = ref embers[i];
            e.life += dt;
            if (e.life >= e.maxLife)
            {
                Respawn(ref e, prewarm: false);
            }

            float n = Mathf.Clamp01(e.life / e.maxLife);
            e.pos += e.velocity * dt;
            float sway = Mathf.Sin(e.phase + e.life * e.wobbleFreq) * e.wobbleAmp;

            e.rect.anchoredPosition = new Vector2(e.pos.x + sway, e.pos.y);

            float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(n / 0.18f));
            float fadeOut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - n) / 0.35f));
            float flicker = 0.78f + 0.22f * Mathf.Sin(e.phase * 2.3f + e.life * 7.5f);

            Color c = e.baseColor;
            c.a = fadeIn * fadeOut * flicker * 0.85f;
            e.image.color = c;

            float scale = e.baseSize * Mathf.Lerp(1.15f, 0.55f, n);
            e.rect.sizeDelta = new Vector2(scale, scale);
        }
    }

    private void Respawn(ref Ember e, bool prewarm)
    {
        // Bias spawn around the right-side hero, ignited fist & crimson sun while letting a few drift left
        bool fistOrigin = Random.value < 0.42f;
        float x = fistOrigin
            ? Random.Range(420f, 760f)
            : Random.Range(-180f, 920f);
        float y = fistOrigin
            ? Random.Range(-180f, 80f)
            : Random.Range(-560f, -120f);

        e.pos = new Vector2(x, y);
        e.velocity = new Vector2(Random.Range(-16f, 44f), Random.Range(32f, 88f));
        e.maxLife = Random.Range(3.2f, 6.8f);
        e.life = prewarm ? Random.Range(0f, e.maxLife) : 0f;
        if (prewarm)
        {
            e.pos += e.velocity * e.life;
        }
        e.phase = Random.Range(0f, Mathf.PI * 2f);
        e.wobbleAmp = Random.Range(6f, 22f);
        e.wobbleFreq = Random.Range(1.2f, 2.8f);
        e.baseSize = Random.Range(6f, 18f);
        e.baseColor = Palette[Random.Range(0, Palette.Length)];
    }
}
