Shader "Zenith/Boss/AoETelegraph"
{
    Properties
    {
        _RingTex ("Ring Texture", 2D) = "white" {}
        _CrackTex ("Crack Noise", 2D) = "black" {}
        _BaseColor ("Danger Color", Color) = (0.95, 0.16, 0.08, 1)
        _HotColor ("Core Hot Color", Color) = (1.0, 0.72, 0.20, 1)
        _Progress ("Fill Progress", Range(0, 1)) = 0.0
        _Opacity ("Master Opacity", Range(0, 1)) = 0.92
        _Intensity ("Glow Intensity", Range(0.5, 4.0)) = 1.85
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
            "RenderPipeline"="UniversalPipeline"
        }

        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "BossAoETelegraph"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            TEXTURE2D(_RingTex);
            SAMPLER(sampler_RingTex);
            TEXTURE2D(_CrackTex);
            SAMPLER(sampler_CrackTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _HotColor;
                float _Progress;
                float _Opacity;
                float _Intensity;
            CBUFFER_END

            float _ZenithEditModeFreeze;

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 centered = (IN.uv - 0.5) * 2.0;
                float radius = length(centered);
                if (radius > 1.0) discard;

                float animTime = _Time.y * (1.0 - saturate(_ZenithEditModeFreeze));
                half ringSample = SAMPLE_TEXTURE2D(_RingTex, sampler_RingTex, IN.uv).a;
                float2 scrollUv = IN.uv * 2.2 + float2(animTime * 0.08, -animTime * 0.06);
                half crack = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, scrollUv).r;

                // Inner expanding fill circle that reaches the outer danger rim at _Progress == 1
                float fillRadius = lerp(0.05, 0.90, saturate(_Progress));
                float insideFill = 1.0 - smoothstep(fillRadius - 0.04, fillRadius + 0.015, radius);
                float leadingEdge = 1.0 - smoothstep(0.0, 0.055, abs(radius - fillRadius));

                float pulse = 0.78 + 0.22 * sin(animTime * 14.0);
                float alpha = saturate(ringSample * 0.95 + insideFill * (0.28 + crack * 0.45) + leadingEdge * 0.95);
                alpha *= _Opacity * (1.0 - smoothstep(0.95, 1.0, radius));

                half3 color = lerp(_BaseColor.rgb, _HotColor.rgb, saturate(leadingEdge * 0.85 + crack * _Progress * 0.75));
                color *= _Intensity * pulse;

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
