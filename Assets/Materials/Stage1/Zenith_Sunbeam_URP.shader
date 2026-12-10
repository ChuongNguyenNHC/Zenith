Shader "Zenith/VFX/StylizedSunbeamURP"
{
    Properties
    {
        _Color ("Ray Tint", Color) = (1.0, 0.90, 0.66, 1.0)
        _Intensity ("Intensity", Range(0.0, 2.0)) = 0.24
        _ShimmerSpeed ("Shimmer Speed", Float) = 0.45
        _EdgeFade ("View Edge Fade", Range(0.3, 4.0)) = 1.35
        _DepthFade ("Soft Ground Fade", Range(0.2, 6.0)) = 2.2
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity;
                float _ShimmerSpeed;
                float _EdgeFade;
                float _DepthFade;
            CBUFFER_END

            float _ZenithEditModeFreeze;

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
                float eyeDepth : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.eyeDepth = -TransformWorldToView(output.positionWS).z;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float vFade = smoothstep(0.0, 0.28, input.uv.y) * (1.0 - smoothstep(0.58, 1.0, input.uv.y));
                float hFade = pow(saturate(sin(input.uv.x * 3.14159265)), 2.2);

                float animTime = _Time.y * (1.0 - saturate(_ZenithEditModeFreeze));
                float shimmer = 0.86 + 0.14 * sin(input.uv.x * 12.0 + animTime * _ShimmerSpeed + input.positionWS.z * 0.1);

                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 normalWS = normalize(input.normalWS);
                float facingFade = pow(abs(dot(normalWS, viewDir)), _EdgeFade);

                // Soft depth fade into terrain & architecture so rays never clip with a hard line
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float depthFade = saturate((sceneEyeDepth - input.eyeDepth) / max(0.1, _DepthFade));

                float alpha = saturate(vFade * hFade * shimmer * facingFade * depthFade * _Intensity);
                return half4(_Color.rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
