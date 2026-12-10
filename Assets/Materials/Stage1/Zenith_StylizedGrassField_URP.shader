Shader "Zenith/Nature/StylizedGrassFieldURP"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _RootTint ("Root Ground Blend Tint", Color) = (0.62, 0.72, 0.56, 1)
        _TipTint ("Sunlit Tip Tint", Color) = (1.12, 1.16, 0.94, 1)
        _MeadowVarA ("Meadow Patch Warm Tint", Color) = (1.06, 1.05, 0.90, 1)
        _MeadowVarB ("Meadow Patch Cool Tint", Color) = (0.86, 0.98, 0.88, 1)
        _TranslucencyColor ("Sun Backlight Glow", Color) = (0.85, 0.95, 0.45, 1)
        _TranslucencyStrength ("Backlight Strength", Range(0, 1.5)) = 0.42
        _WindSpeed ("Wind Speed", Float) = 1.65
        _WindAmplitude ("Wind Amplitude", Float) = 0.14
        _WindFrequency ("World Wave Frequency", Float) = 0.16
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

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _RootTint;
            half4 _TipTint;
            half4 _MeadowVarA;
            half4 _MeadowVarB;
            half4 _TranslucencyColor;
            float _TranslucencyStrength;
            float _WindSpeed;
            float _WindAmplitude;
            float _WindFrequency;
        CBUFFER_END

        // Global freeze flag controlled by SceneViewAnimationFreeze (kept outside UnityPerMaterial for SRP Batcher compatibility).
        float _ZenithEditModeFreeze;

        float3 ApplyStylizedGrassWindWS(float3 posWS, half4 vcol)
        {
            float animScale = 1.0 - saturate(_ZenithEditModeFreeze);
            if (animScale <= 0.0001)
            {
                return posWS;
            }

            float heightNorm = saturate(vcol.r);
            float phase = vcol.g * 6.2831853;
            float windFlex = saturate(vcol.a);
            float weight = pow(heightNorm, 1.6) * windFlex;

            float wave = sin(dot(posWS.xz, float2(0.82, 0.57)) * _WindFrequency - _Time.y * _WindSpeed + phase);
            float gust = sin(dot(posWS.xz, float2(-0.41, 0.91)) * (_WindFrequency * 1.7) - _Time.y * (_WindSpeed * 1.35) + phase * 0.7);
            float2 windDir = normalize(float2(0.82, 0.57));
            float sway = (0.28 + 0.72 * wave + 0.30 * gust) * _WindAmplitude * weight * animScale;

            posWS.xz += windDir * sway;
            posWS.y -= abs(sway) * 0.14 * weight;
            return posWS;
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
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                half4  color      : COLOR;
                float  fogFactor  : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                posWS = ApplyStylizedGrassWindWS(posWS, input.color);

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half heightNorm = saturate(input.color.r);
                half varBlend = saturate(input.color.b);

                half3 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 meadowTint = lerp(_MeadowVarA.rgb, _MeadowVarB.rgb, varBlend);
                half3 heightTint = lerp(_RootTint.rgb, _TipTint.rgb, heightNorm);
                half3 albedo = texColor * _BaseColor.rgb * meadowTint * heightTint;

                // Bias grass normals softly upward so low-poly blades blend naturally into the meadow.
                float3 rawNormalWS = normalize(input.normalWS);
                float3 normalWS = normalize(lerp(rawNormalWS, float3(0.0, 1.0, 0.0), 0.55));
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                half aoFactor = 1.0h;
                half directAO = 1.0h;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);
                    aoFactor = lerp(1.0h, ao.indirectAmbientOcclusion, 0.55h);
                    directAO = lerp(1.0h, ao.directAmbientOcclusion, 0.45h);
                #endif

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half NdotL = saturate(dot(normalWS, mainLight.direction));
                half3 direct = mainLight.color * (NdotL * mainLight.shadowAttenuation * directAO);
                half3 ambient = max(SampleSH(normalWS), half3(0.20, 0.24, 0.24)) * albedo * aoFactor;

                half backScatter = pow(saturate(dot(viewDirWS, -mainLight.direction)), 3.0h) * heightNorm;
                half3 translucency = _TranslucencyColor.rgb * mainLight.color * (backScatter * _TranslucencyStrength * mainLight.shadowAttenuation);

                half3 color = ambient + albedo * direct + translucency;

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
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                posWS = ApplyStylizedGrassWindWS(posWS, input.color);
                output.positionCS = TransformWorldToHClip(posWS);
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
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                posWS = ApplyStylizedGrassWindWS(posWS, input.color);
                output.positionCS = TransformWorldToHClip(posWS);
                float3 rawN = TransformObjectToWorldNormal(input.normalOS);
                output.normalWS = normalize(lerp(rawN, float3(0.0, 1.0, 0.0), 0.55));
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
