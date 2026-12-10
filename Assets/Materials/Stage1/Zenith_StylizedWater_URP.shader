Shader "Zenith/Environment/StylizedWaterURP"
{
    Properties
    {
        _DeepColor ("Deep Jade Color", Color) = (0.06, 0.34, 0.40, 1)
        _ShallowColor ("Shallow Clear Turquoise", Color) = (0.68, 0.94, 0.93, 1)
        _FoamColor ("Foam Color", Color) = (0.86, 0.95, 0.98, 1)
        _SkyReflectColor ("Sky Reflection Tint", Color) = (0.62, 0.82, 0.92, 1)
        _FlowSpeed ("Flow Speed (XY, ZW)", Vector) = (0.16, -0.44, -0.12, -0.30)
        _RippleScale ("Ripple Scale", Float) = 1.25
        _DepthAbsorption ("Water Depth Absorption", Range(0.1, 4.0)) = 0.52
        _DeepOpacity ("Deep Water Opacity", Range(0.05, 0.95)) = 0.36
        _RefractionStrength ("Refraction Strength", Range(0.0, 0.05)) = 0.012
        _FoamWidth ("Shore & Rock Foam Width", Range(0.02, 1.0)) = 0.11
        _FoamThreshold ("Surface Foam Threshold", Range(0.45, 0.99)) = 0.90
        _CausticsStrength ("Underwater Caustics Strength", Range(0.0, 1.0)) = 0.14
        _SpecularPower ("Sun Specular Power", Range(8.0, 200.0)) = 120.0
        _SpecularIntensity ("Sun Specular Intensity", Range(0.0, 2.5)) = 0.38
        _FresnelStrength ("Fresnel Sky Reflection", Range(0.0, 1.0)) = 0.22
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Back
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _FoamColor;
                half4 _SkyReflectColor;
                float4 _FlowSpeed;
                float _RippleScale;
                float _DepthAbsorption;
                float _DeepOpacity;
                float _RefractionStrength;
                float _FoamWidth;
                float _FoamThreshold;
                float _CausticsStrength;
                float _SpecularPower;
                float _SpecularIntensity;
                float _FresnelStrength;
            CBUFFER_END

            // Global freeze flag controlled by SceneViewAnimationFreeze (kept outside UnityPerMaterial for SRP Batcher compatibility).
            float _ZenithEditModeFreeze;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
                float  eyeDepth   : TEXCOORD3;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float animScale = 1.0 - saturate(_ZenithEditModeFreeze);
                float animTime = _Time.y * animScale;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                posWS.y += (sin(posWS.x * 0.8 + animTime * 2.2) * 0.012 + cos(posWS.z * 0.9 - animTime * 1.8) * 0.012) * animScale;

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.eyeDepth = -TransformWorldToView(posWS).z;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 posWS = input.positionWS;
                float animTime = _Time.y * (1.0 - saturate(_ZenithEditModeFreeze));

                float2 uv1 = posWS.xz * _RippleScale + animTime * _FlowSpeed.xy;
                float2 uv2 = posWS.xz * (_RippleScale * 1.85) + animTime * _FlowSpeed.zw;

                float n1 = ValueNoise(uv1);
                float n2 = ValueNoise(uv2);
                float n3 = ValueNoise(uv1 * 1.45 + float2(5.2, 8.7));
                float ripple = (n1 + n2) * 0.5;

                float2 rippleOffset = float2(n1 - n3, n2 - ripple) * 2.0;

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float surfaceEyeDepth = input.eyeDepth;
                float sceneEyeDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float waterDepth = max(0.0, sceneEyeDepth - surfaceEyeDepth);

                float2 refractUV = saturate(screenUV + rippleOffset * (_RefractionStrength * saturate(waterDepth * 1.5)));
                float refractEyeDepth = LinearEyeDepth(SampleSceneDepth(refractUV), _ZBufferParams);

                float2 finalUV = screenUV;
                float finalDepth = waterDepth;
                if (refractEyeDepth >= surfaceEyeDepth)
                {
                    finalUV = refractUV;
                    finalDepth = max(0.0, refractEyeDepth - surfaceEyeDepth);
                }

                half3 underWater = SampleSceneColor(finalUV);

                // Beer-Lambert clarity curve so shallow brook & pond bed remain crystal clear
                float depthT = saturate(1.0 - exp(-finalDepth * _DepthAbsorption));

                // Subtle sunlit caustics on shallow riverbed/rocks
                float2 cUV = posWS.xz * 1.7 + float2(animTime * 0.35, -animTime * 0.28) + rippleOffset * 0.30;
                float causticsWave = abs(sin(cUV.x + sin(cUV.y * 1.3)) * cos(cUV.y - cos(cUV.x * 1.1)));
                float caustics = pow(saturate(causticsWave), 5.0);
                float causticsMask = (1.0 - depthT * 0.65) * smoothstep(0.04, 0.22, finalDepth);
                underWater += half3(0.55, 0.80, 0.85) * (caustics * causticsMask * _CausticsStrength);

                float3 baseNormalWS = normalize(input.normalWS);
                float3 normalWS = normalize(baseNormalWS + float3(rippleOffset.x * 0.16, 0.0, rippleOffset.y * 0.16));
                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light mainLight = GetMainLight(shadowCoord);

                // Clamp intense directional light so bright daylight sun never blows water/foam into HDR white
                half3 safeSun = min(mainLight.color, half3(1.12, 1.06, 0.98));
                half lightTerm = lerp(0.58h, 1.0h, mainLight.shadowAttenuation) * (saturate(dot(normalWS, mainLight.direction)) * 0.35h + 0.65h);

                // Crystal-clear shallow tint -> gentle translucent jade depth
                half3 shallowMod = lerp(half3(1.0, 1.0, 1.0), _ShallowColor.rgb, saturate(depthT * 0.62));
                half3 waterBody = underWater * shallowMod;
                waterBody = lerp(waterBody, _DeepColor.rgb * safeSun * lightTerm, depthT * _DeepOpacity);

                // Crisp delicate shoreline foam + sparse stream streaks
                float shoreFoamRaw = 1.0 - smoothstep(0.01, _FoamWidth, finalDepth);
                float shoreFoam = smoothstep(0.42, 0.78, shoreFoamRaw + (ripple - 0.5) * 0.22);
                float streak = sin(posWS.x * 1.5 + posWS.z * 2.1 - animTime * 2.4 + n1 * 3.0) * 0.5 + 0.5;
                float surfaceFoam = smoothstep(_FoamThreshold, _FoamThreshold + 0.06, lerp(ripple, streak, 0.50));
                float foamMask = saturate(max(shoreFoam * 0.65, surfaceFoam * 0.35));
                half3 foamLit = _FoamColor.rgb * (safeSun * lerp(0.65h, 1.0h, mainLight.shadowAttenuation) * 0.55 + half3(0.32, 0.34, 0.36));

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                float3 halfVec = SafeNormalize(mainLight.direction + viewDirWS);
                float spec = pow(saturate(dot(normalWS, halfVec)), _SpecularPower) * _SpecularIntensity * mainLight.shadowAttenuation;
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), 4.0) * _FresnelStrength;

                half3 color = lerp(waterBody, foamLit, foamMask);
                color = lerp(color, _SkyReflectColor.rgb, fresnel * 0.45);
                color += safeSun * spec;

                color = MixFog(color, input.fogFactor);

                // Smooth shoreline alpha feather so water melts seamlessly into wet soil & rocks
                half alpha = smoothstep(0.0, 0.14, finalDepth);
                alpha = saturate(max(alpha, foamMask * smoothstep(0.0, 0.05, finalDepth)));
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
