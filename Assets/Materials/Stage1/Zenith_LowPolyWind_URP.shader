Shader "Zenith/Nature/LowPolyWindURP"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.12
        _Desaturation ("Color Desaturation", Range(0, 1)) = 0.0
        _BottomTint ("Bottom Shadow Tint", Color) = (1, 1, 1, 1)
        _TopTint ("Top Canopy Tint", Color) = (1, 1, 1, 1)
        _RimColor ("Mist Rim Color", Color) = (0, 0, 0, 1)
        _RimPower ("Mist Rim Power", Range(1, 8)) = 3.2
        _NoiseTex ("Wind Noise Texture", 2D) = "gray" {}
        _WindDir ("Wind Direction (Deg)", Range(0, 360)) = 35.0
        _WindSpeed ("Wind Speed", Float) = 1.1
        _WindAmplitude ("Wind Amplitude", Float) = 0.22
        _WindMaxHeight ("Wind Max Height", Float) = 9.0
        _NoiseScale ("World Noise Scale", Float) = 0.04
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Back
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NoiseTex);
        SAMPLER(sampler_NoiseTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _Smoothness;
            float _Desaturation;
            half4 _BottomTint;
            half4 _TopTint;
            half4 _RimColor;
            float _RimPower;
            float4 _NoiseTex_ST;
            float _WindDir;
            float _WindSpeed;
            float _WindAmplitude;
            float _WindMaxHeight;
            float _NoiseScale;
        CBUFFER_END

        float _ZenithEditModeFreeze;

        float3 ApplyLowPolyWind(float3 positionOS, out float heightNormOut)
        {
            heightNormOut = saturate(max(0.0, positionOS.y - 0.05) / max(0.25, _WindMaxHeight));

            float animScale = 1.0 - saturate(_ZenithEditModeFreeze);
            if (animScale <= 0.0001)
            {
                return positionOS;
            }
            float animTime = _Time.y * animScale;

            float3 originWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
            float2 windScroll = float2(0.06, 0.04) * (animTime * _WindSpeed);
            float2 noiseUV = originWS.xz * _NoiseScale + windScroll;
            float noiseVal = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, noiseUV, 0).r;

            float heightWeight = pow(heightNormOut, 1.45);

            float angleRad = radians(_WindDir + (noiseVal - 0.5) * 32.0);
            float3 windDirWS = float3(cos(angleRad), 0.0, sin(angleRad));
            float3 windDirOS = mul((float3x3)GetWorldToObjectMatrix(), windDirWS);
            float lenOS = length(windDirOS);
            windDirOS = lenOS > 1e-4 ? (windDirOS / lenOS) : float3(1.0, 0.0, 0.0);

            float phase = (originWS.x + originWS.z) * 0.45 + animTime * _WindSpeed * 1.65 + noiseVal * 3.14159;
            float gust = sin(phase) + 0.45 * sin(phase * 2.13 + 1.1) + 0.25 * sin(phase * 0.55);
            float sway = (0.35 + gust) * _WindAmplitude * heightWeight * animScale;

            float3 displaced = positionOS + windDirOS * sway;
            displaced.y -= abs(sway) * 0.06 * heightWeight;
            return displaced;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                float  heightNorm : TEXCOORD4;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float hNorm;
                float3 posOS = ApplyLowPolyWind(input.positionOS.xyz, hNorm);
                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                output.heightNorm = hNorm;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half luma = dot(texColor.rgb, half3(0.299, 0.587, 0.114));
                half3 tonedTex = lerp(texColor.rgb, half3(luma, luma, luma), _Desaturation);
                half3 heightGradient = lerp(_BottomTint.rgb, _TopTint.rgb, input.heightNorm);
                half3 albedo = tonedTex * _BaseColor.rgb * heightGradient;

                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                half aoFactor = 1.0h;
                half directAO = 1.0h;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);
                    aoFactor = ao.indirectAmbientOcclusion;
                    directAO = ao.directAmbientOcclusion;
                #endif

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half NdotL = saturate(dot(normalWS, mainLight.direction));
                half3 direct = mainLight.color * (NdotL * mainLight.shadowAttenuation * directAO);

                // Subtle matte specular
                float3 halfVec = SafeNormalize(mainLight.direction + viewDirWS);
                half specPower = lerp(4.0, 48.0, _Smoothness);
                half spec = pow(saturate(dot(normalWS, halfVec)), specPower) * _Smoothness * 0.25 * mainLight.shadowAttenuation * directAO;

                half3 ambient = max(SampleSH(normalWS), half3(0.18, 0.21, 0.24)) * albedo * aoFactor;
                half rim = pow(1.0 - saturate(dot(normalWS, viewDirWS)), _RimPower) * (0.35 + 0.65 * input.heightNorm);
                half3 color = ambient + albedo * direct + mainLight.color * spec + _RimColor.rgb * (rim * 0.38);

                #ifdef _ADDITIONAL_LIGHTS
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
                {
                    Light addLight = GetAdditionalLight(lightIndex, input.positionWS);
                    half addNdotL = saturate(dot(normalWS, addLight.direction));
                    color += albedo * addLight.color * (addNdotL * addLight.distanceAttenuation * addLight.shadowAttenuation);
                }
                #endif

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                float hNorm;
                float3 posOS = ApplyLowPolyWind(input.positionOS.xyz, hNorm);
                float3 positionWS = TransformObjectToWorld(posOS);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                float hNorm;
                float3 posOS = ApplyLowPolyWind(input.positionOS.xyz, hNorm);
                output.positionCS = TransformObjectToHClip(posOS);
                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output;
                float hNorm;
                float3 posOS = ApplyLowPolyWind(input.positionOS.xyz, hNorm);
                output.positionCS = TransformObjectToHClip(posOS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFrag(Varyings input) : SV_Target
            {
                return half4(normalize(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
