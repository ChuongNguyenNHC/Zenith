Shader "Zenith/VFX/InkSmoke"
{
    Properties
    {
        _MainTex ("Silhouette",2D)="white"{}
        _NoiseTex ("Flow noise",2D)="gray"{}
        _RampTex ("Ink and ember palette",2D)="white"{}
        _Tint ("Tint and opacity",Color)=(1,1,1,1)
        _RimColor ("Smoke rim",Color)=(.88,.23,.14,1)
        _TintWeight ("Solid tint",Range(0,1))=0
        _EmissionIntensity ("HDR gain",Range(0,4))=3
        _EdgeSoftness ("Edge softness",Range(.01,.2))=.045
        _DissolveOffset ("Erosion bias",Range(-.5,.5))=.03
        _Distortion ("Refraction",Range(0,.03))=.008
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #include "InkEmberCommon.hlsl"
            half4 Frag(Varyings i) : SV_Target
            {
                float mask = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a;
                float n = Noise(i.uv*2 + Flow(i.uv)*.23 + float2(0,-ZenithAnimTime()*.16));
                float field = mask * (.43+.56*n) - (1-i.color.a+_DissolveOffset);
                float rim = 1-smoothstep(.035,.12,field);
                return half4(lerp(_Tint.rgb,_RimColor.rgb*1.5,rim),smoothstep(0,_EdgeSoftness,field)*mask*_Tint.a);
            }
            ENDHLSL
        }
    }
}
