Shader "Zenith/PostFX/VolumetricSunShaftsURP"
{
    Properties
    {
        _SunColor ("Sun Shaft Color", Color) = (1.0, 0.91, 0.72, 1.0)
        _Intensity ("Shaft Intensity", Range(0.0, 2.0)) = 0.42
        _Density ("Ray Density", Range(0.2, 1.5)) = 0.92
        _Decay ("Ray Decay", Range(0.85, 0.995)) = 0.95
        _Weight ("Sample Weight", Range(0.01, 0.25)) = 0.075
        _MaxRadius ("Sun Radial Falloff", Range(0.2, 1.8)) = 0.95
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ZenithVolumetricSunShafts"
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SunColor;
                float _Intensity;
                float _Density;
                float _Decay;
                float _Weight;
                float _MaxRadius;
            CBUFFER_END

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 sunDirWS = normalize(_MainLightPosition.xyz);
                float3 camForwardWS = normalize(-UNITY_MATRIX_V[2].xyz);
                float sunDot = dot(camForwardWS, sunDirWS);
                float sunAlign = smoothstep(-0.25, 0.75, sunDot);
                if (sunAlign <= 0.001)
                {
                    return half4(0, 0, 0, 0);
                }

                float3 sunWorldPos = GetCameraPositionWS() + sunDirWS * 500.0;
                float4 sunClip = TransformWorldToHClip(sunWorldPos);
                if (sunClip.w <= 0.001)
                {
                    return half4(0, 0, 0, 0);
                }

                float4 sunScreen = ComputeScreenPos(sunClip);
                float2 sunUV = sunScreen.xy / sunScreen.w;

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);

                const int NUM_SAMPLES = 28;
                float2 deltaUV = (screenUV - sunUV) * (_Density / (float)NUM_SAMPLES);

                // Interleaved gradient noise jitter eliminates radial ray-march banding
                float jitter = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(0.06711056, 0.00583715))));
                float2 sampleUV = screenUV - deltaUV * jitter;

                float illuminationDecay = 1.0;
                float accum = 0.0;

                [unroll]
                for (int i = 0; i < NUM_SAMPLES; i++)
                {
                    sampleUV -= deltaUV;
                    if (all(sampleUV >= 0.001) && all(sampleUV <= 0.999))
                    {
                        float rawDepth = SampleSceneDepth(sampleUV);
                        float linear01 = Linear01Depth(rawDepth, _ZBufferParams);
                        float skyMask = smoothstep(0.96, 0.999, linear01);
                        accum += skyMask * illuminationDecay * _Weight;
                    }
                    illuminationDecay *= _Decay;
                }

                // Soft distance falloff around the sun position in screen space
                float2 aspectVec = (screenUV - sunUV) * float2(_ScreenParams.x / max(1.0, _ScreenParams.y), 1.0);
                float radialFalloff = saturate(1.0 - length(aspectVec) / max(0.1, _MaxRadius));
                radialFalloff = radialFalloff * radialFalloff * (3.0 - 2.0 * radialFalloff);

                half3 rayCol = _SunColor.rgb * _MainLightColor.rgb * (accum * _Intensity * sunAlign * radialFalloff);
                return half4(rayCol, 0.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
