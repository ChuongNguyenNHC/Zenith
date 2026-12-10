Shader "Zenith/VFX/ErosionFire"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination blend", Float) = 10
        _MainTex ("Silhouette",2D)="white"{}
        _NoiseTex ("Flow noise",2D)="gray"{}
        _RampTex ("Ink and ember palette",2D)="white"{}
        _Tint ("Tint and opacity",Color)=(1,1,1,1)
        _RimColor ("Smoke rim",Color)=(.88,.23,.14,1)
        _TintWeight ("Solid tint",Range(0,1))=0
        _CrackWeight ("Ground crack mask",Range(0,1))=0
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
            Blend SrcAlpha [_DstBlend]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #include "InkEmberCommon.hlsl"
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float2 flow = Flow(uv);
                half4 shape = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
                float mask = lerp(shape.a,shape.r * saturate((.5-distance(uv,.5))*12),_CrackWeight);
                float grain = Noise(uv * 2 + flow * .19 + float2(0,-ZenithAnimTime()*.24));
                float field = mask * (.55 + .5*grain) - (1-i.color.a+_DissolveOffset);
                float alpha = smoothstep(0,_EdgeSoftness,field);
                float heat = saturate(field*.84 + grain*.38);
                half3 ramp = SAMPLE_TEXTURE2D(_RampTex,sampler_RampTex,float2(heat,.5)).rgb;
                half3 hot = lerp(ramp, _Tint.rgb * (.45 + heat), _TintWeight);
                return half4(hot * _EmissionIntensity * i.color.rgb, alpha * mask * _Tint.a);
            }
            ENDHLSL
        }
    }
}
