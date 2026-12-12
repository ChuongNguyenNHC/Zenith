using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class MainMenuSceneSetup
{
    const string UI = "Assets/UI/", Prefabs = UI + "Prefabs/";
    const string Main = "Assets/Scenes/MainMenu.unity", Game = "Assets/ZenithUnity.unity";
    static readonly Color Ivory = new Color32(234,228,215,255), Vermilion = new Color32(214,56,36,255);
    static TMP_FontAsset body, title;
    static Material ink;
    static readonly Dictionary<string,Vector4> borders = new()
    {
        ["UI_Panel_BevelFrame"] = new(64,64,64,64), ["UI_Button_SkewFrame"] = new(48,20,48,20),
        ["UI_Button_SkewMask"] = new(48,20,48,20), ["UI_Slider_Track"] = new(20,8,20,8),
        ["UI_Slider_Fill"] = new(20,8,20,8), ["UI_Keycap_Frame"] = new(28,28,28,28),
        ["UI_Tab_ActiveUnderline"] = new(24,4,24,4)
    };
    [MenuItem("Zenith/Setup Main Menu & UI Kit")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!AssetDatabase.IsValidFolder(Prefabs.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/UI","Prefabs");
        foreach (var path in Directory.GetFiles(UI+"Art","*.png"))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path.Replace('\\','/'));
            var ts = new TextureImporterSettings();
            importer.ReadTextureSettings(ts);
            ts.textureType = TextureImporterType.Sprite;
            ts.spriteMode = (int)SpriteImportMode.Single;
            ts.spriteMeshType = SpriteMeshType.FullRect;
            ts.spriteBorder = borders.GetValueOrDefault(Path.GetFileNameWithoutExtension(path));
            ts.mipmapEnabled = false;
            ts.alphaIsTransparency = true;
            importer.SetTextureSettings(ts);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        if (!File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset"))
        {
            TMP_PackageResourceImporter.ImportResources(true,false,false);
            AssetDatabase.Refresh();
        }
        ZenithAudioSetup.EnsureBanks();
        body = FontAsset("BeVietnamPro-SemiBold");
        title = FontAsset("BarlowCondensed-ExtraBold");
        ink = MaterialAsset("InkWipe","Zenith/UI/InkWipe",Color.white);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SavePrefab(MenuButton());
        SavePrefab(SliderRow()); SavePrefab(ToggleRow()); SavePrefab(SelectorRow()); SavePrefab(KeyRow());
        SavePrefab(Settings()); SavePrefab(Pause());
        BuildMenu();
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(),Main);
        var scene = EditorSceneManager.OpenScene(Game);
        var existing = Object.FindAnyObjectByType<PauseMenuController>(FindObjectsInactive.Include);
        if (!existing) Instance("PauseMenu",null);
        Events();
        foreach (var player in Object.FindObjectsByType<PlayerController>()) ZenithAudioSetup.WirePlayer(player);
        foreach (var enemy in Object.FindObjectsByType<SparringEnemy>()) ZenithAudioSetup.WireSparring(enemy);
        EditorSceneManager.SaveScene(scene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Main,true),new EditorBuildSettingsScene(Game,true) }
            .Concat(EditorBuildSettings.scenes.Where(s=>s.path!=Main && s.path!=Game)).ToArray();
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(Main);
        Debug.Log("Zenith UI setup complete");
    }
    static TMP_FontAsset FontAsset(string name)
    {
        string path = UI+"Fonts/"+name+" SDF.asset";
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (!font)
        {
            font = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(UI+"Fonts/"+name+".ttf"),
                64,7,GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic,true);
            font.name = name+" SDF";
            AssetDatabase.CreateAsset(font,path);
            AssetDatabase.AddObjectToAsset(font.material,font);
            AssetDatabase.AddObjectToAsset(font.atlasTexture,font);
        }
        var so = new SerializedObject(font);
        var getFeatures = so.FindProperty("m_GetFontFeatures");
        if (getFeatures != null) getFeatures.boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
        font.ClearFontAssetData(true);
        EditorUtility.SetDirty(font);
        return font;
    }
    static Material MaterialAsset(string name,string shader,Color color)
    {
        string path = UI+"Materials/"+name+".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find(shader)) {name = name};
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor",color);
            else if (material.HasProperty("_Color")) material.color = color;
            AssetDatabase.CreateAsset(material,path);
        }
        return material;
    }
    static RectTransform Rect(string name,Transform parent=null)
    {
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        r.SetParent(parent,false); return r;
    }
    static void Place(RectTransform r,float x,float y,float w,float h,float ax=.5f,float ay=.5f)
    {
        r.anchorMin=r.anchorMax=new Vector2(ax,ay);
        r.anchoredPosition=new Vector2(x,y); r.sizeDelta=new Vector2(w,h);
    }
    static void Fill(RectTransform r)
    {
        r.anchorMin=Vector2.zero; r.anchorMax=Vector2.one; r.offsetMin=r.offsetMax=Vector2.zero;
    }
    static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(UI+"Art/"+name+".png");
    static Image Image(RectTransform r,string sprite=null,bool interactive=false)
    {
        var img=r.gameObject.AddComponent<Image>();
        if (sprite!=null) { img.sprite=Sprite(sprite); if (borders.ContainsKey(sprite)) img.type=UnityEngine.UI.Image.Type.Sliced; }
        img.raycastTarget=interactive; return img;
    }
    static Image Art(string name, Transform parent,string sprite,float x,float y,float w,float h)
    {
        var r=Rect(name,parent); Place(r,x,y,w,h); return Image(r,sprite);
    }
    static TextMeshProUGUI Text(string key,Transform parent,float size,bool heading=false,bool localized=true)
    {
        var r=Rect("Label",parent); Fill(r);
        var tmp=r.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.font=heading?title:body; tmp.fontSize=size; tmp.color=Ivory; tmp.raycastTarget=false;
        tmp.alignment=TextAlignmentOptions.Center; tmp.text=localized?LocalizationService.Get(key):key;
        if (localized) r.gameObject.AddComponent<LocalizedTMPText>().key=key;
        return tmp;
    }
    static Button ButtonAt(string key,Transform parent,float x,float y,float w,float h,string sprite="UI_Button_SkewFrame")
    {
        var r=Rect(key,parent); Place(r,x,y,w,h);
        var img=Image(r,sprite,true);
        var button=r.gameObject.AddComponent<Button>(); button.targetGraphic=img;
        var colors=button.colors;
        colors.normalColor=Color.white;
        colors.highlightedColor=new Color(1.12f,1.12f,1.12f,1f);
        colors.pressedColor=new Color(0.85f,0.82f,0.80f,1f);
        colors.selectedColor=new Color(1.08f,1.08f,1.08f,1f);
        colors.fadeDuration=0.08f;
        button.colors=colors;
        Text(key,r,20); return button;
    }
    static void SavePrefab(Component component)
    {
        var go=component.gameObject;
        PrefabUtility.SaveAsPrefabAsset(go,Prefabs+go.name+".prefab");
        Object.DestroyImmediate(go);
    }
    static GameObject Instance(string name,Transform parent)
        => (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+name+".prefab"),parent);
    static T Template<T>(string name) where T : Component => AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+name+".prefab").GetComponent<T>();
    static ZenithMenuButton MenuButton()
    {
        var r=Rect("ZenithButton"); Place(r,0,0,460,78);
        var baseImage=Image(r,null,true); baseImage.color=Color.clear;
        var b=r.gameObject.AddComponent<ZenithMenuButton>();
        b.button=r.gameObject.AddComponent<Button>(); b.button.targetGraphic=baseImage;
        // Bone-ivory Hỏa Ấn seal sits cleanly to the LEFT of the vermilion brush stroke (zero red-on-red overlap)
        b.seal=Art("Seal",r,"UI_Seal_Mask",-198,0,42,42); b.seal.color=Ivory; b.seal.preserveAspect=true;
        b.brush=Art("Ink",r,"UI_Brush_Hover",34,0,396,74); b.brush.material=ink;
        b.brush.color=new Color32(224,58,36,232);
        b.label=Text("play",r,34); Place(b.label.rectTransform,36,0,340,74);
        b.label.characterSpacing=4; b.label.alignment=TextAlignmentOptions.MidlineLeft;
        return b;
    }
    static RectTransform Row(string name)
    {
        var r=Rect(name); Place(r,0,0,850,64);
        Image(r,"UI_Button_SkewMask").color=new Color32(8,8,10,209);
        r.gameObject.AddComponent<LayoutElement>().preferredHeight=64;
        var label=Text("language",r,20); Place(label.rectTransform,180,0,310,64,0,.5f);
        label.alignment=TextAlignmentOptions.MidlineLeft;
        return r;
    }
    static ZenithSliderControl SliderRow()
    {
        var r=Row("ZenithSlider");
        var c=r.gameObject.AddComponent<ZenithSliderControl>();
        var track=Rect("Slider",r); Place(track,135,0,248,40);
        var hit=Image(track,null,true); hit.color=Color.clear;
        Art("Track",track,"UI_Slider_Track",0,0,248,26);
        var fillArea=Rect("FillArea",track); Place(fillArea,0,0,248,26);
        var fill=Rect("Fill",fillArea); Fill(fill);
        var fillImg=Image(fill,"UI_Slider_Fill");
        // Simple stretch preserves the crisp white slider fill cleanly without 9-slice vertical collapse
        fillImg.type=UnityEngine.UI.Image.Type.Simple;
        var area=Rect("HandleArea",track); Fill(area);
        var handle=Rect("Handle",area); Place(handle,0,0,22,0); handle.anchorMin=Vector2.zero; handle.anchorMax=Vector2.up;
        handle.localEulerAngles=new Vector3(0f,0f,-12f);
        var grip=Image(handle,"UI_Slider_Handle"); grip.preserveAspect=false;
        c.slider=track.gameObject.AddComponent<Slider>(); c.slider.fillRect=fill; c.slider.handleRect=handle; c.slider.targetGraphic=grip;
        c.value=Text("",r,18,false,false); Place(c.value.rectTransform,-72,0,110,50,1,.5f); c.value.color=Ivory;
        return c;
    }
    static ZenithToggleControl ToggleRow()
    {
        var r=Row("ZenithToggle"); var c=r.gameObject.AddComponent<ZenithToggleControl>();
        c.icon=Art("Toggle",r,"UI_Toggle_On",270,0,42,42); c.icon.raycastTarget=true;
        c.button=c.icon.gameObject.AddComponent<Button>(); c.button.targetGraphic=c.icon;
        c.on=Sprite("UI_Toggle_On"); c.off=Sprite("UI_Toggle_Off"); return c;
    }
    static ZenithCycleSelector SelectorRow()
    {
        var r=Row("ZenithSelector"); var c=r.gameObject.AddComponent<ZenithCycleSelector>();
        Button Arrow(string icon,float x)
        {
            var img=Art(icon,r,icon,x,0,40,40); img.raycastTarget=true;
            var b=img.gameObject.AddComponent<Button>(); b.targetGraphic=img; return b;
        }
        c.previous=Arrow("Icon_Arrow_Left",55); c.next=Arrow("Icon_Arrow_Right",330);
        c.value=Text("",r,18,false,false); Place(c.value.rectTransform,190,0,230,60); c.value.color=Ivory; return c;
    }
    static ZenithKeybindRow KeyRow()
    {
        var r=Row("ZenithKeybindRow"); var c=r.gameObject.AddComponent<ZenithKeybindRow>();
        c.label=r.GetComponentInChildren<TextMeshProUGUI>();
        Object.DestroyImmediate(c.label.GetComponent<LocalizedTMPText>());
        c.button=ButtonAt("listen",r,215,0,250,52,"UI_Keycap_Frame"); c.value=c.button.GetComponentInChildren<TextMeshProUGUI>();
        Object.DestroyImmediate(c.value.GetComponent<LocalizedTMPText>()); return c;
    }
    static SettingsPanelController Settings()
    {
        var root=Rect("SettingsPanel"); Fill(root);
        root.gameObject.AddComponent<CanvasGroup>();
        Image(root,null,true).color=new Color32(11,11,14,205);
        var c=root.gameObject.AddComponent<SettingsPanelController>();
        var sheet=Rect("Sheet",root); Place(sheet,0,0,1000,790); c.sheet=sheet;
        Image(sheet,"UI_Panel_BevelFrame");
        var heading=Text("settings",sheet,42,true); Place(heading.rectTransform,0,326,900,66); heading.characterSpacing=6;
        var divColor = new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.82f);
        Art("HeaderDivider",sheet,"UI_Brush_Divider",0,282,420,12).color=divColor;
        string[] keys={"gameplay","controls","audio","video"};
        c.tabs=new Button[4]; c.underlines=new Image[4];
        for (int i=0;i<4;i++)
        {
            c.tabs[i]=ButtonAt(keys[i],sheet,-325+i*217,223,212,60);
            var tabRect=(RectTransform)c.tabs[i].transform;
            var tabLabel=c.tabs[i].GetComponentInChildren<TextMeshProUGUI>();
            var contentRow=Rect("ContentRow",tabRect);
            contentRow.anchorMin=Vector2.zero; contentRow.anchorMax=Vector2.one;
            contentRow.offsetMin=new Vector2(28,4); contentRow.offsetMax=new Vector2(-16,-4);
            var hlg=contentRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment=TextAnchor.MiddleCenter; hlg.spacing=8;
            hlg.childControlWidth=true; hlg.childForceExpandWidth=false;
            hlg.childControlHeight=true; hlg.childForceExpandHeight=false;
            var ic=Art("Icon",contentRow,"Icon_"+new[]{"Gameplay","Controls","Audio","Video"}[i],0,0,20,20);
            ic.preserveAspect=true;
            var icLe=ic.gameObject.AddComponent<LayoutElement>();
            icLe.preferredWidth=20; icLe.preferredHeight=20; icLe.minWidth=20; icLe.minHeight=20; icLe.flexibleWidth=0;
            tabLabel.transform.SetParent(contentRow,false);
            tabLabel.alignment=TextAlignmentOptions.MidlineLeft;
            tabLabel.textWrappingMode=TextWrappingModes.NoWrap;
            tabLabel.enableAutoSizing=true; tabLabel.fontSizeMin=13; tabLabel.fontSizeMax=17.5f;
            var lblLe=tabLabel.gameObject.AddComponent<LayoutElement>();
            lblLe.flexibleWidth=0; lblLe.preferredHeight=36;
            c.underlines[i]=Art("Selected",c.tabs[i].transform,"UI_Tab_ActiveUnderline",5,-27,168,11);
        }
        var view=Rect("Viewport",sheet); Place(view,0,-24,864,406); view.gameObject.AddComponent<RectMask2D>();
        Image(view,null,true).color=Color.clear;
        var content=Rect("Rows",view);
        content.anchorMin=new Vector2(0,1); content.anchorMax=Vector2.one; content.pivot=new Vector2(.5f,1); content.sizeDelta=Vector2.zero;
        var layout=content.gameObject.AddComponent<VerticalLayoutGroup>(); layout.spacing=8;
        layout.childControlHeight=true; layout.childForceExpandHeight=false; layout.childControlWidth=true;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        c.content=content; c.scroll=view.gameObject.AddComponent<ScrollRect>();
        c.scroll.viewport=view; c.scroll.content=content; c.scroll.horizontal=false; c.scroll.scrollSensitivity=45;
        c.scroll.movementType=ScrollRect.MovementType.Clamped;
        c.back=ButtonAt("back",sheet,-315,-306,215,60);
        c.reset=ButtonAt("reset",sheet,0,-306,335,60);
        c.confirm=ButtonAt("confirm",sheet,315,-306,215,60);
        c.sliderPrefab=Template<ZenithSliderControl>("ZenithSlider");
        c.togglePrefab=Template<ZenithToggleControl>("ZenithToggle");
        c.selectorPrefab=Template<ZenithCycleSelector>("ZenithSelector");
        c.keyPrefab=Template<ZenithKeybindRow>("ZenithKeybindRow");
        return c;
    }
    static RectTransform CanvasRoot(string name)
    {
        var root=Rect(name);
        root.gameObject.AddComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
        var scaler=root.gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1920,1080); scaler.matchWidthOrHeight=.5f;
        root.gameObject.AddComponent<GraphicRaycaster>();
        ZenithAudioSetup.WireUI(root.gameObject.AddComponent<UIAudioHooks>());
        return root;
    }
    static PauseMenuController Pause()
    {
        var root=CanvasRoot("PauseMenu"); var c=root.gameObject.AddComponent<PauseMenuController>();
        var menu=Rect("Pause",root); Fill(menu); Image(menu,null,true).color=new Color32(11,11,14,190);
        var sheet=Rect("Sheet",menu); Place(sheet,0,0,530,540); Image(sheet,"UI_Panel_BevelFrame");
        var h=Text("pause",sheet,42,true); Place(h.rectTransform,0,178,400,72); h.characterSpacing=6;
        Art("HeaderDivider",sheet,"UI_Brush_Divider",0,130,280,12).color=new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.82f);
        c.resumeButton=ButtonAt("resume",sheet,0,52,350,72);
        c.settingsButton=ButtonAt("settings",sheet,0,-42,350,72);
        c.mainButton=ButtonAt("menu",sheet,0,-136,350,72);
        c.menu=menu.gameObject; c.menu.SetActive(false);
        c.settings=Instance("SettingsPanel",root).GetComponent<SettingsPanelController>(); c.settings.gameObject.SetActive(false);
        return c;
    }
    static void Events()
    {
        var system=Object.FindAnyObjectByType<EventSystem>();
        if (!system) system=new GameObject("EventSystem").AddComponent<EventSystem>();
        foreach (var m in system.GetComponents<BaseInputModule>())
            if (m is not InputSystemUIInputModule) Object.DestroyImmediate(m);
        var module=system.GetComponent<InputSystemUIInputModule>();
        if (!module) module=system.gameObject.AddComponent<InputSystemUIInputModule>();
        const string path="Assets/InputSystem_Actions.inputactions";
        module.actionsAsset=AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
        var references=AssetDatabase.LoadAllAssetsAtPath(path).OfType<InputActionReference>()
            .Where(r=>(r.hideFlags & HideFlags.HideInHierarchy)==0 && r.action?.actionMap.name=="UI")
            .ToDictionary(r=>r.action.name);
        module.point=references["Point"]; module.move=references["Navigate"];
        module.submit=references["Submit"]; module.cancel=references["Cancel"];
        module.leftClick=references["Click"]; module.rightClick=references["RightClick"];
        module.middleClick=references["MiddleClick"]; module.scrollWheel=references["ScrollWheel"];
        module.trackedDevicePosition=references["TrackedDevicePosition"];
        module.trackedDeviceOrientation=references["TrackedDeviceOrientation"];
        EditorUtility.SetDirty(module);
    }
    static void BuildMenu()
    {
        var camera=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
        camera.tag="MainCamera"; camera.transform.position=new Vector3(0,0,-10);
        camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=new Color32(6,6,8,255);

        var root=CanvasRoot("MainMenu"); var c=root.gameObject.AddComponent<MainMenuController>();
        ZenithAudioSetup.WireUI(root.GetComponent<UIAudioHooks>(), true);

        // 2.5D Living Artwork Backdrop (Crimson Sun + Big Ink Smoke + Zenith MC, parallax + breathing + Settings dim)
        var backdropFrame=Rect("BackdropFrame",root); Fill(backdropFrame);
        backdropFrame.gameObject.AddComponent<RectMask2D>();
        var parallaxRoot=Rect("ParallaxRoot",backdropFrame); Fill(parallaxRoot);
        parallaxRoot.localScale=Vector3.one*1.055f;
        var keyArtRect=Rect("KeyArt",parallaxRoot); Fill(keyArtRect);
        var keyArtImg=Image(keyArtRect,"UI_MainMenu_KeyArt");
        keyArtImg.preserveAspect=false;
        var fitter=keyArtRect.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio=16f/9f;

        var backdropFx=backdropFrame.gameObject.AddComponent<MainMenuBackdropFX>();
        backdropFx.keyArt=parallaxRoot;
        backdropFx.keyArtImage=keyArtImg;
        c.backdrop=backdropFx;

        // Soft Glowing Radial Ember Sparks drifting over the hero's fiery fist & red sun
        var emberRect=Rect("EmberOverlay",root); Fill(emberRect);
        var emberFx=emberRect.gameObject.AddComponent<UIEmberOverlay>();
        emberFx.emberSprite=Sprite("FX_Ember_SoftDot");
        emberFx.emberCount=40;

        // Subtle left-side ink wash ensuring crisp text legibility across all screen ratios
        var vignette=Rect("InkVignette",root); Fill(vignette);
        var vigImg=Image(vignette,"UI_Vignette_Ink");
        vigImg.color=new Color(1f,1f,1f,0.58f);

        // Left-aligned asymmetrical navigation column
        var nav=Rect("Navigation",root); Place(nav,336,0,520,900,0,.5f); nav.gameObject.AddComponent<CanvasGroup>(); c.navigation=nav.gameObject;
        Art("Zenith",nav,"UI_Logo_Zenith",-8,220,510,285).preserveAspect=true;
        Art("Divider",nav,"UI_Brush_Divider",-14,62,446,16).color=new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.82f);

        Button Nav(string key,int y)
        {
            var b=Instance("ZenithButton",nav).GetComponent<ZenithMenuButton>();
            Place((RectTransform)b.transform,-12,y,460,78); b.label.GetComponent<LocalizedTMPText>().key=key;
            b.label.text=LocalizationService.Get(key); return b.button;
        }
        c.play=Nav("play",-28); c.options=Nav("settings",-124); c.quit=Nav("quit",-220);

        c.settings=Instance("SettingsPanel",root).GetComponent<SettingsPanelController>(); c.settings.gameObject.SetActive(false);
        var fade=Rect("Fade",root); Fill(fade); Image(fade,null,true).color=Color.black;
        c.fade=fade.gameObject.AddComponent<CanvasGroup>(); c.fade.alpha=0; c.fade.blocksRaycasts=false;
        Events();
    }
}
