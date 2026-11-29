Shader "Zenith/VFX/SumiImpact"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} _Beat ("Beat", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Beat;
            CBUFFER_END
            struct A { float4 p:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct V { float4 p:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            V Vert(A i) { V o; o.p=TransformObjectToHClip(i.p.xyz); o.uv=i.uv; o.color=i.color; return o; }
            half4 Frag(V i):SV_Target
            {
                float2 uv=GetNormalizedScreenSpaceUV(i.p);
                half3 scene=SampleSceneColor(uv);
                float luminance=dot(scene,float3(.2126,.7152,.0722));
                float paper=step(.25,luminance);
                half3 ink=lerp(half3(.0033,.0033,.0044),half3(.863,.815,.723),paper);
                float2 d=i.uv-.5;
                float angle=atan2(d.y,d.x);
                float streak=pow(abs(sin(angle*19+sin(angle*7)*2)),14);
                float radius=length(d);
                float brush=step(.30-streak*.12,radius);
                ink=lerp(ink,half3(.863,.815,.723),brush*.85);
                float redEdge=step(.42,radius)*step(.62,streak);
                ink=lerp(ink,half3(.745,.042,.015),redEdge);
                return half4(ink,i.color.a);
            }
            ENDHLSL
        }
    }
}
