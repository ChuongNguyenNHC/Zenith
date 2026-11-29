Shader "Zenith/Boss/LavaShockwave"
{
    Properties
    {
        _MainTex ("Shockwave Texture", 2D) = "white" {}
        _Color ("Outer Color", Color) = (0.95, 0.24, 0.08, 1)
        _CoreColor ("Hot Core Color", Color) = (1.0, 0.80, 0.30, 1)
        _Alpha ("Opacity", Range(0, 1)) = 1.0
        _Intensity ("HDR Boost", Range(0.5, 5.0)) = 2.2
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent+10"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
            "RenderPipeline"="UniversalPipeline"
        }

        Cull Off
        ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            Name "BossLavaShockwave"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _CoreColor;
                float _Alpha;
                float _Intensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv).a;
                half3 col = lerp(_Color.rgb, _CoreColor.rgb, saturate(mask * 1.15)) * _Intensity;
                half a = mask * _Alpha * IN.color.a;
                return half4(col * IN.color.rgb, a);
            }
            ENDHLSL
        }
    }
}
