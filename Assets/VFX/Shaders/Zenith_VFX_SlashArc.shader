Shader "Zenith/VFX/SlashArc"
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
                float2 uv=i.uv;
                float n=Noise(float2(uv.x*3-ZenithAnimTime()*2,uv.y)+Flow(uv)*.12);
                float mask=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).a;
                float field=mask*(.3+.7*uv.x) + n*.26 - (1-i.color.a+_DissolveOffset);
                float heat=saturate(uv.x*.92+n*.17);
                half3 color=SAMPLE_TEXTURE2D(_RampTex,sampler_RampTex,float2(heat,.5)).rgb;
                return half4(color*_EmissionIntensity*i.color.rgb,mask*smoothstep(0,_EdgeSoftness,field)*_Tint.a);
            }
            ENDHLSL
        }
    }
}
