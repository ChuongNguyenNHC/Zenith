Shader "Zenith/VFX/StylizedSunbeamURP"
{
    Properties
    {
        _Color ("Ray Tint", Color) = (1.0, 0.90, 0.66, 1.0)
        _Intensity ("Intensity", Range(0.0, 2.0)) = 0.26
        _ShimmerSpeed ("Shimmer Speed", Float) = 0.45
        _EdgeFade ("View Edge Fade", Range(0.3, 4.0)) = 1.35
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity;
                float _ShimmerSpeed;
                float _EdgeFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Soft vertical fade (top and ground end)
                float vFade = smoothstep(0.0, 0.28, input.uv.y) * (1.0 - smoothstep(0.60, 1.0, input.uv.y));

                // Smooth horizontal bell curve across quad width
                float hFade = pow(saturate(sin(input.uv.x * 3.14159265)), 2.2);

                // Subtle slow shimmer
                float shimmer = 0.85 + 0.15 * sin(input.uv.x * 12.0 + _Time.y * _ShimmerSpeed + input.positionWS.z * 0.1);

                // View-angle Fresnel fade so crossed planes stay soft from oblique angles
                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 normalWS = normalize(input.normalWS);
                float facingFade = pow(abs(dot(normalWS, viewDir)), _EdgeFade);

                float alpha = saturate(vFade * hFade * shimmer * facingFade * _Intensity);
                return half4(_Color.rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
