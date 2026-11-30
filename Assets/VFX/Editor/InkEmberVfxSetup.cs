using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class InkEmberVfxSetup
{
    const string Root = "Assets/VFX/";
    static readonly Color Gold = new Color32(229,169,60,255);

    static Material flash, sparks, ring, cracks, fire, smoke, slash, swirl, haze, ink, parryRing;
    static Mesh arc, spiral, sphere;

    public static GameObject Effect(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Prefabs/VFX_"+name+".prefab");

    public static void Build()
    {
        foreach (var folder in new[]{"Materials","Prefabs"})
            if (!AssetDatabase.IsValidFolder(Root+folder)) AssetDatabase.CreateFolder("Assets/VFX",folder);
        foreach (string path in Directory.GetFiles(Root+"Textures","*.png"))
        {
            var importer=(TextureImporter)AssetImporter.GetAtPath(path.Replace('\\','/'));
            bool repeat=path.Contains("Tileable");
            importer.wrapMode=repeat?TextureWrapMode.Repeat:TextureWrapMode.Clamp;
            importer.sRGBTexture=path.Contains("Ramp");
            importer.alphaIsTransparency=!repeat && !path.Contains("Ramp");
            importer.filterMode=FilterMode.Bilinear;
            importer.mipmapEnabled=true;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        flash=Surface("Gold flash","ErosionFire","Cross",Gold,3.2f,true);
        sparks=Surface("Sheared sparks","ErosionFire","Spark",Gold,3.2f,true);
        parryRing=Surface("Deflect ring","ErosionFire","Scorch",Gold,3.1f,true);
        ring=Surface("Lava rim","ErosionFire","Scorch",Color.white,3f);
        cracks=Surface("Cooling crust","ErosionFire","Tileable_VoronoiCracks",Color.white,2.6f);
        cracks.SetFloat("_CrackWeight",1);
        fire=Surface("Rising flame","ErosionFire","Smoke",Color.white,3.4f);
        smoke=Surface("Carbon plume","InkSmoke","Smoke",new Color32(11,11,14,235),1f);
        ink=Surface("Brush impact","InkSmoke","InkSplash_Mask",new Color32(11,11,14,255),1f);
        slash=Surface("Striking edge","SlashArc","Slash",Color.white,3.2f);
        swirl=Surface("Ember whirl","ErosionFire","Swirl",Color.white,2.8f);
        haze=Surface("Thermal lens","HeatHaze","Smoke",new Color(1,1,1,.22f),1);
        haze.renderQueue=2980;
        arc=Ribbon("Swing arc",false); spiral=Ribbon("Mantle spiral",true);
        var primitive=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere=primitive.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(primitive);
        Bake("Boss_LavaSlam",Slam);
        Bake("Boss_Phase2Aura",Aura);
        Bake("Boss_HeavySwingTrail",Swing);
        Bake("Combat_ParryBurst",Parry);
        Bake("Combat_HitImpact",Hit);
        Bake("Boss_Fireball",Fireball);
        AssetDatabase.SaveAssets();
    }

    static Texture2D Texture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"Textures/FX_"+name+".png");
    static Material Surface(string name,string shaderName,string mask,Color tint,float gain,bool solid=false)
    {
        var shader=Shader.Find("Zenith/VFX/"+shaderName);
        if (!shader || !shader.isSupported || ShaderUtil.GetShaderMessages(shader).Length>0)
            throw new InvalidOperationException("Check shader "+shaderName+": "+(shader?string.Join("\n",ShaderUtil.GetShaderMessages(shader).Select(m=>m.message)):"missing"));
        string path=Root+"Materials/"+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat) { mat=new Material(shader); AssetDatabase.CreateAsset(mat,path); }
        mat.shader=shader;
        mat.SetTexture("_MainTex",Texture(mask)); mat.SetTexture("_NoiseTex",Texture("Tileable_PerlinNoise"));
        mat.SetTexture("_RampTex",Texture("Ramp_InkEmber")); mat.SetColor("_Tint",tint);
        mat.SetFloat("_EmissionIntensity",gain); mat.SetFloat("_TintWeight",solid?1:0);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(solid || mask == "Scorch" ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        EditorUtility.SetDirty(mat);
        return mat;
    }
    static Mesh Ribbon(string name,bool helical)
    {
        string path=Root+"Prefabs/"+name+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!mesh) { mesh=new Mesh { name=name }; AssetDatabase.CreateAsset(mesh,path); }
        const int segments=48;
        var vertices=new Vector3[(segments+1)*2]; var uv=new Vector2[vertices.Length];
        var indices=new int[segments*6];
        for(int i=0;i<=segments;i++)
        {
            float u=(float)i/segments, angle=(helical?320:145)*Mathf.Deg2Rad*u;
            float width=.04f+Mathf.Sin(u*Mathf.PI)*.19f;
            var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            var center=radial*(helical?1.05f:.67f)+Vector3.up*(helical?u*1.55f:(u-.5f)*.42f);
            var cross=helical?Vector3.up:radial;
            vertices[2*i]=center-cross*width; vertices[2*i+1]=center+cross*width;
            uv[2*i]=new Vector2(u,0); uv[2*i+1]=new Vector2(u,1);
            if(i<segments)
            {
                int j=2*i,k=6*i;
                indices[k]=j; indices[k+1]=j+1; indices[k+2]=j+2;
                indices[k+3]=j+2; indices[k+4]=j+1; indices[k+5]=j+3;
            }
        }
        mesh.Clear(); mesh.vertices=vertices; mesh.uv=uv; mesh.triangles=indices;
        mesh.RecalculateNormals(); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh);
        return mesh;
    }
    static void Bake(string name,Action<Transform> populate)
    {
        var root=new GameObject("VFX_"+name);
        try { populate(root.transform); PrefabUtility.SaveAsPrefabAsset(root,Root+"Prefabs/"+root.name+".prefab"); }
        finally { Object.DestroyImmediate(root); }
    }
    // Each layer owns its timing, so all five prefabs can also be previewed in isolation.
    static ParticleSystem Layer(Transform root,string name,Material mat,float delay,float life,float size,
        int count=1,float speed=0,float height=0,bool ground=false,float rate=0,Mesh mesh=null,float cone=30,
        float expansion=1)
    {
        var go=new GameObject(name);
        go.transform.SetParent(root,false); go.transform.localPosition=Vector3.up*height;
        var ps=go.AddComponent<ParticleSystem>();
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main;
        main.duration=rate>0?1:Mathf.Max(.06f,life);
        main.loop=rate>0; main.startLifetime=life; main.startSize=size;
        main.startSpeed=speed; main.startDelay=delay; main.maxParticles=64;
        main.cullingMode=rate>0?ParticleSystemCullingMode.Automatic:ParticleSystemCullingMode.AlwaysSimulate;
        main.scalingMode=ParticleSystemScalingMode.Hierarchy;
        var emission=ps.emission; emission.rateOverTime=rate;
        if(rate==0) emission.SetBursts(new[]{new ParticleSystem.Burst(0,(short)count)});
        var shape=ps.shape; shape.enabled=speed!=0 || rate>0 && mesh==null;
        shape.shapeType=ParticleSystemShapeType.Cone; shape.angle=cone; shape.radius=rate>0?.25f:.04f;
        shape.rotation=new Vector3(-90,0,0);
        if(expansion!=1)
        {
            var growth=ps.sizeOverLifetime; growth.enabled=true;
            growth.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1/expansion,1,1));
        }
        var color=ps.colorOverLifetime; color.enabled=true;
        var grad=new Gradient();
        grad.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.94f,.32f),new GradientAlphaKey(0,1)});
        color.color=grad;
        var renderer=ps.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial=mat;
        renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
        renderer.renderMode=mesh?ParticleSystemRenderMode.Mesh:ground?ParticleSystemRenderMode.HorizontalBillboard:ParticleSystemRenderMode.Billboard;
        if(mesh) renderer.mesh=mesh;
        if(mat==sparks)
        {
            renderer.renderMode=ParticleSystemRenderMode.Stretch;
            renderer.lengthScale=3.8f; renderer.velocityScale=.08f;
        }
        return ps;
    }
    static void Slam(Transform r)
    {
        Layer(r,"Ignition",flash,0,.05f,1.3f,height:.45f);
        Layer(r,"Expanding rim",ring,.05f,.42f,5.4f,ground:true,expansion:8);
        Layer(r,"Thermal front",haze,.06f,.34f,3.4f,height:.45f,mesh:sphere,expansion:3);
        Layer(r,"Flame jets",fire,.05f,.43f,.86f,9,3.5f,cone:24);
        Layer(r,"Ejected sparks",sparks,.05f,.48f,.11f,23,6.7f,cone:68);
        Layer(r,"Ink plume",smoke,.16f,.7f,.85f,5,1.9f,cone:34);
        Layer(r,"Cooling fissures",cracks,.20f,2.3f,4.7f,height:.015f,ground:true);
    }
    static void Aura(Transform r)
    {
        var ribbon = Layer(r,"Spiral",slash,0,1.55f,1,height:.30f,rate:1,mesh:spiral);
        var spin = ribbon.rotationOverLifetime;
        spin.enabled = true; spin.separateAxes = true;
        spin.y = 2.6f; spin.z = 0f;
        var spiralEmission = ribbon.emission;
        spiralEmission.rateOverTime = 0;
        spiralEmission.SetBursts(new[] {new ParticleSystem.Burst(0, (short)1)});
        Layer(r,"Circulating coals",swirl,.06f,1.1f,1.65f,height:.2f,ground:true,rate:1);
        Layer(r,"Rising embers",sparks,.12f,1.05f,.095f,speed:1.5f,height:.9f,rate:9);
        Layer(r,"Mantle haze",haze,.05f,1.25f,1.35f,height:1.4f,rate:1,mesh:sphere);
    }
    static void Swing(Transform r)
    {
        Layer(r,"Knuckle flash",flash,0,.048f,.26f);
        Layer(r,"Curved cutting edge",slash,.025f,.26f,1.4f,mesh:arc);
        Layer(r,"Trailing cinders",sparks,.10f,.25f,.10f,4,1.8f);
    }
    static void Parry(Transform r)
    {
        Layer(r,"Cross flare",flash,0,.14f,1.65f);
        Layer(r,"Gold pressure ring",parryRing,.035f,.26f,1.8f,expansion:5);
        var filings = Layer(r,"Deflected filings",sparks,0,.34f,.12f,24,6.8f);
        var spray = filings.shape;
        spray.shapeType = ParticleSystemShapeType.Sphere;
        spray.radius = .07f;
    }
    static void Hit(Transform r)
    {
        Layer(r,"Contact",flash,0,.05f,.47f);
        var brush=Layer(r,"Ink spatter",ink,.015f,.32f,.9f,2,.38f,cone:7);
        var shape=brush.shape; shape.rotation=Vector3.zero;
        Layer(r,"Ember spray",sparks,.04f,.29f,.15f,7,3.4f,cone:62);
    }

    static void Fireball(Transform r)
    {
        var core = Layer(r,"Magma core",fire,0,.18f,.48f,rate:38);
        var main = core.main; main.useUnscaledTime = true;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var ignition = core.emission;
        ignition.SetBursts(new[] {new ParticleSystem.Burst(0,(short)3)});
        var cinders = Layer(r,"Burning cinders",sparks,0,.22f,.055f,speed:.75f,rate:24);
        main = cinders.main; main.useUnscaledTime = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var trail = r.gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = fire;
        trail.time = .16f;
        trail.minVertexDistance = .025f;
        trail.widthCurve = AnimationCurve.Linear(0,.30f,1,0);
        trail.numCapVertices = 2;
        trail.textureMode = LineTextureMode.Stretch;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        var gradient = new Gradient();
        gradient.SetKeys(new[] {new GradientColorKey(Gold,0),new GradientColorKey(new Color(1,.15f,.04f),1)},
            new[] {new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});
        trail.colorGradient = gradient;
        var light = r.gameObject.AddComponent<Light>();
        light.type = LightType.Point; light.color = new Color(1,.26f,.06f);
        light.intensity = 2.4f; light.range = 2.4f; light.shadows = LightShadows.None;
    }
}
