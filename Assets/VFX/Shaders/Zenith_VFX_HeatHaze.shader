Shader "Zenith/VFX/HeatHaze"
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
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "InkEmberCommon.hlsl"
            half4 Frag(Varyings i) : SV_Target
            {
                float2 disc=i.uv*2-1;
                float fade=saturate(1-dot(disc,disc));
                float2 screenUV=GetNormalizedScreenSpaceUV(i.positionCS);
                float2 offset=Flow(i.uv*1.4)*_Distortion*fade;
                float valid=step(8.0,_CameraOpaqueTexture_TexelSize.z);
                return half4(SampleSceneColor(saturate(screenUV+offset)),valid*fade*fade*i.color.a*_Tint.a);
            }
            ENDHLSL
        }
    }
}
