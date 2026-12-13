Shader "Zenith/URP/SoftParticle"
{
    Properties
    {
        _BaseMap ("Particle Texture", 2D) = "white" {}
        [HDR] _BaseColor ("Tint Color", Color) = (1, 1, 1, 1)
        _GlowBoost ("Glow Multiplier", Range(0.5, 4.0)) = 1.0
        _EdgeFeather ("Radial Edge Feather", Range(0.0, 1.0)) = 1.0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SoftParticleForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _GlowBoost;
                float _EdgeFeather;
            CBUFFER_END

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

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.color = input.color;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                // Guaranteed soft circular edge feather so particle quads can never render hard square edges
                float dist = length(input.uv - float2(0.5, 0.5));
                float feather = lerp(1.0, smoothstep(0.50, 0.24, dist), _EdgeFeather);

                half4 col = tex * input.color * (half4)_BaseColor;
                col.rgb *= (half)_GlowBoost;
                col.a *= (half)feather;
                if (col.a < 0.004) discard;
                return col;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
