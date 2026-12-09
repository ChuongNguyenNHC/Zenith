using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor-only Scene View overlay displaying Stage 1's 6 isolated mountain basins ("Zones"),
/// 7 connecting curved passes, and 16 enemy camp clearings for fast navigation and discussion.
/// Automatically hidden in Play Mode and outside Stage1_MountainForest.
/// Toggle via Zenith/Toggle Stage 1 Zone Labels.
/// </summary>
[InitializeOnLoad]
public static class Stage1ZoneOverlayGizmo
{
    private const string PrefKey = "Zenith_ShowStage1ZoneLabels";
    private const string MenuPath = "Zenith/Toggle Stage 1 Zone Labels";
    private const float CampDetailMaxDistance = 140f;

    private readonly struct ZoneInfo
    {
        public readonly string Label;
        public readonly Vector3 Center;
        public readonly Color Accent;
        public readonly Vector4[] Lobes; // x, y(height), z, radius

        public ZoneInfo(string label, Vector3 center, Color accent, params Vector4[] lobes)
        {
            Label = label;
            Center = center;
            Accent = accent;
            Lobes = lobes;
        }
    }

    private readonly struct PassInfo
    {
        public readonly string Label;
        public readonly Vector3[] Points;
        public readonly Vector3 BadgePos;

        public PassInfo(string label, Vector3 badgePos, params Vector3[] points)
        {
            Label = label;
            BadgePos = badgePos;
            Points = points;
        }
    }

    private static readonly ZoneInfo[] Zones =
    {
        new ZoneInfo(
            "ZONE 1\nNhà Sư Phụ (Spawn)",
            new Vector3(18f, 3.0f, -112f),
            new Color(0.28f, 0.90f, 0.42f, 1f),
            new Vector4(0f, 3.0f, -152f, 22f),
            new Vector4(-30f, 3.0f, -172f, 12f),
            new Vector4(18f, 2.5f, -112f, 35f),
            new Vector4(64f, 3.0f, -102f, 28f)),

        new ZoneInfo(
            "ZONE 2\nTrà Quán Hoang",
            new Vector3(-116f, 2.5f, -102f),
            new Color(0.98f, 0.76f, 0.24f, 1f),
            new Vector4(-116f, 2.5f, -102f, 34f),
            new Vector4(-142f, 2.0f, -68f, 26f),
            new Vector4(-92f, 2.0f, -66f, 24f)),

        new ZoneInfo(
            "ZONE 3\nKhách Điếm 2 Tầng",
            new Vector3(-120f, 8.5f, 36f),
            new Color(0.98f, 0.50f, 0.28f, 1f),
            new Vector4(-120f, 8.0f, 36f, 36f),
            new Vector4(-152f, 8.5f, 66f, 25f),
            new Vector4(-94f, 8.5f, 58f, 20f)),

        new ZoneInfo(
            "ZONE 4\nCổ Tự Nguyệt Môn",
            new Vector3(0f, 11.5f, 48f),
            new Color(0.24f, 0.90f, 0.86f, 1f),
            new Vector4(0f, 11.0f, 48f, 36f),
            new Vector4(-20f, 11.5f, 78f, 24f),
            new Vector4(20f, 11.5f, 74f, 25f)),

        new ZoneInfo(
            "ZONE 5\nLầu Canh Đỉnh Thông",
            new Vector3(126f, 11.5f, 26f),
            new Color(0.38f, 0.72f, 1.0f, 1f),
            new Vector4(126f, 11.0f, 26f, 35f),
            new Vector4(154f, 12.5f, 54f, 26f),
            new Vector4(104f, 11.5f, 56f, 21f)),

        new ZoneInfo(
            "ZONE 6\nĐỉnh Boss",
            new Vector3(0f, 22.0f, 168f),
            new Color(0.96f, 0.28f, 0.30f, 1f),
            new Vector4(0f, 22.0f, 168f, 30f)),
    };

    private static readonly PassInfo[] Passes =
    {
        new PassInfo("Pass 1→2", new Vector3(-48f, 4.0f, -138f),
            new Vector3(-12f, 3.5f, -112f), new Vector3(-48f, 3.5f, -138f), new Vector3(-86f, 3.5f, -104f)),
        new PassInfo("Pass 1→5\n(Cầu Đông)", new Vector3(112f, 7.5f, -62f),
            new Vector3(74f, 4.0f, -92f), new Vector3(112f, 7.0f, -62f), new Vector3(134f, 10.0f, -26f), new Vector3(126f, 12.0f, 2f)),
        new PassInfo("Pass 2→3\n(Cầu Tây)", new Vector3(-146f, 6.0f, -34f),
            new Vector3(-118f, 3.0f, -64f), new Vector3(-146f, 5.2f, -44f), new Vector3(-146f, 5.2f, -22f), new Vector3(-122f, 9.0f, 8f)),
        new PassInfo("Pass 3→4", new Vector3(-58f, 11.2f, 12f),
            new Vector3(-86f, 9.5f, 52f), new Vector3(-58f, 10.8f, 12f), new Vector3(-28f, 12.0f, 44f)),
        new PassInfo("Pass 5→4", new Vector3(64f, 12.6f, 78f),
            new Vector3(94f, 12.5f, 58f), new Vector3(64f, 12.2f, 78f), new Vector3(32f, 12.0f, 54f)),
        new PassInfo("Pass 4→6\n(Bậc Thang)", new Vector3(-28f, 18.0f, 118f),
            new Vector3(0f, 12.5f, 82f), new Vector3(-28f, 17.5f, 118f), new Vector3(0f, 23.0f, 144f)),
        new PassInfo("Pass 5→6\n(Đường Tắt)", new Vector3(112f, 18.0f, 126f),
            new Vector3(112f, 12.5f, 74f), new Vector3(112f, 17.5f, 126f), new Vector3(66f, 20.8f, 158f), new Vector3(24f, 23.0f, 168f)),
    };

    private static Texture2D _bgTex;
    private static GUIStyle _zoneLabelStyle;
    private static GUIStyle _passLabelStyle;
    private static GUIStyle _campLabelStyle;

    public static bool IsEnabled
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        private set => EditorPrefs.SetBool(PrefKey, value);
    }

    static Stage1ZoneOverlayGizmo()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
        SceneView.duringSceneGui += OnSceneGUI;
        EditorApplication.delayCall += () => Menu.SetChecked(MenuPath, IsEnabled);
    }

    [MenuItem(MenuPath, priority = 200)]
    public static void Toggle()
    {
        IsEnabled = !IsEnabled;
        Menu.SetChecked(MenuPath, IsEnabled);
        SceneView.RepaintAll();
    }

    [MenuItem(MenuPath, validate = true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, IsEnabled);
        return true;
    }

    private static void EnsureStyles()
    {
        if (_bgTex == null)
        {
            _bgTex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            _bgTex.SetPixel(0, 0, new Color(0.07f, 0.09f, 0.12f, 0.82f));
            _bgTex.Apply();
        }

        if (_zoneLabelStyle == null)
        {
            _zoneLabelStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                padding = new RectOffset(8, 8, 4, 4),
                normal = { textColor = Color.white, background = _bgTex }
            };
        }

        if (_passLabelStyle == null)
        {
            _passLabelStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 10,
                padding = new RectOffset(6, 6, 3, 3),
                normal = { textColor = new Color(1.0f, 0.90f, 0.45f, 1f), background = _bgTex }
            };
        }

        if (_campLabelStyle == null)
        {
            _campLabelStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 10,
                padding = new RectOffset(5, 5, 2, 2),
                normal = { textColor = new Color(1.0f, 0.65f, 0.65f, 1f), background = _bgTex }
            };
        }
    }

    private static void OnSceneGUI(SceneView sceneView)
    {
        if (!IsEnabled || EditorApplication.isPlaying) return;
        if (SceneManager.GetActiveScene().name != "Stage1_MountainForest") return;
        if (Event.current.type != EventType.Repaint) return;

        EnsureStyles();
        Vector3 camPos = sceneView.camera != null ? sceneView.camera.transform.position : Vector3.zero;

        // 1. Draw Zone boundary rings in 3D space
        foreach (var zone in Zones)
        {
            Handles.color = new Color(zone.Accent.r, zone.Accent.g, zone.Accent.b, 0.85f);
            foreach (var lobe in zone.Lobes)
            {
                Handles.DrawWireDisc(new Vector3(lobe.x, lobe.y + 0.35f, lobe.z), Vector3.up, lobe.w);
            }
        }

        // 2. Draw Pass polylines
        Handles.color = new Color(1.0f, 0.84f, 0.25f, 0.92f);
        foreach (var pass in Passes)
        {
            Handles.DrawAAPolyLine(4.0f, pass.Points);
        }

        // 3. Draw nearby Enemy Camp discs when zoomed closer than 140m
        var campEntries = new System.Collections.Generic.List<(string name, Vector3 pos)>();
        GameObject enemyZonesRoot = GameObject.Find("06_EnemyZones");
        if (enemyZonesRoot != null)
        {
            Transform ez = enemyZonesRoot.transform;
            for (int zi = 0; zi < ez.childCount; zi++)
            {
                Transform zoneFolder = ez.GetChild(zi);
                for (int ci = 0; ci < zoneFolder.childCount; ci++)
                {
                    Transform camp = zoneFolder.GetChild(ci);
                    if (Vector3.Distance(camPos, camp.position) <= CampDetailMaxDistance)
                    {
                        Handles.color = new Color(1.0f, 0.36f, 0.36f, 0.88f);
                        Handles.DrawWireDisc(camp.position + Vector3.up * 0.25f, Vector3.up, 6.0f);
                        campEntries.Add((camp.name, camp.position + Vector3.up * 2.2f));
                    }
                }
            }
        }

        // 4. Draw crisp screen-space text badges
        Handles.BeginGUI();
        foreach (var zone in Zones)
        {
            DrawBadge(zone.Center + Vector3.up * 12.0f, zone.Label, _zoneLabelStyle, zone.Accent);
        }
        foreach (var pass in Passes)
        {
            DrawBadge(pass.BadgePos + Vector3.up * 5.0f, pass.Label, _passLabelStyle, new Color(1.0f, 0.90f, 0.45f, 1f));
        }
        foreach (var camp in campEntries)
        {
            DrawBadge(camp.pos, camp.name, _campLabelStyle, new Color(1.0f, 0.65f, 0.65f, 1f));
        }
        Handles.EndGUI();
    }

    private static void DrawBadge(Vector3 worldPos, string text, GUIStyle style, Color tint)
    {
        Vector3 guiPt = HandleUtility.WorldToGUIPointWithDepth(worldPos);
        if (guiPt.z < 0f) return;

        GUIContent content = new GUIContent(text);
        Vector2 size = style.CalcSize(content);
        Rect rect = new Rect(guiPt.x - size.x * 0.5f, guiPt.y - size.y * 0.5f, size.x, size.y);

        Color prev = style.normal.textColor;
        style.normal.textColor = tint;
        GUI.Label(rect, content, style);
        style.normal.textColor = prev;
    }
}
