Shader "Zenith/Nature/LowPolyTerrainURP"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Smoothness ("Base Smoothness", Range(0, 1)) = 0.14

        _GrassTex ("Forest Grass Texture", 2D) = "white" {}
        _GrassDarkTex ("Forest Moss Variation Texture", 2D) = "white" {}
        _TrailTex ("Dirt Trail Texture", 2D) = "white" {}
        _CliffTex ("Cliff Rock Texture", 2D) = "white" {}
        _CliffNormalTex ("Cliff Normal Map", 2D) = "bump" {}
        _StoneTex ("Courtyard Stone Texture", 2D) = "white" {}

        _GrassTint ("Forest Grass Tint", Color) = (0.95, 1.00, 0.92, 1)
        _TrailTint ("Trail Earth Tint", Color) = (0.96, 0.92, 0.86, 1)
        _StoneTint ("Courtyard Stone Tint", Color) = (0.86, 0.90, 0.93, 1)
        _CliffTint ("Cliff Rock Tint", Color) = (0.76, 0.82, 0.88, 1)
        _RiverbedTint ("Riverbed Damp Tint", Color) = (0.38, 0.48, 0.54, 1)

        _GrassTiling ("Grass World Tiling", Float) = 0.22
        _TrailTiling ("Trail World Tiling", Float) = 0.24
        _StoneTiling ("Stone World Tiling", Float) = 0.26
        _CliffTiling ("Cliff Triplanar Tiling", Float) = 0.12
        _CliffNormalStrength ("Cliff Normal Strength", Range(0, 2)) = 0.85
        _BumpStrength ("Texture Bump Strength", Range(0, 1.5)) = 0.55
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

        TEXTURE2D(_GrassTex);
        TEXTURE2D(_GrassDarkTex);
        TEXTURE2D(_TrailTex);
        TEXTURE2D(_CliffTex);
        TEXTURE2D(_CliffNormalTex);
        TEXTURE2D(_StoneTex);
        SAMPLER(sampler_GrassTex);

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Smoothness;
            half4 _GrassTint;
            half4 _TrailTint;
            half4 _StoneTint;
            half4 _CliffTint;
            half4 _RiverbedTint;
            float _GrassTiling;
            float _TrailTiling;
            float _StoneTiling;
            float _CliffTiling;
            float _CliffNormalStrength;
            float _BumpStrength;
        CBUFFER_END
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
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half4  color      : COLOR;
                float  fogFactor  : TEXCOORD2;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.53);
                return frac(p.x * p.y);
            }

            float ValueNoise2D(float2 p)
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

            half3 SampleTriplanarCliff(float3 posWS, float3 nWS)
            {
                float3 bw = pow(abs(nWS), 4.0);
                bw /= max(bw.x + bw.y + bw.z, 1e-4);

                half3 cx = SAMPLE_TEXTURE2D(_CliffTex, sampler_GrassTex, posWS.zy * _CliffTiling).rgb;
                half3 cy = SAMPLE_TEXTURE2D(_CliffTex, sampler_GrassTex, posWS.xz * _CliffTiling).rgb;
                half3 cz = SAMPLE_TEXTURE2D(_CliffTex, sampler_GrassTex, posWS.xy * _CliffTiling).rgb;
                return cx * bw.x + cy * bw.y + cz * bw.z;
            }

            float3 SampleTriplanarCliffNormalOffset(float3 posWS, float3 nWS)
            {
                float3 bw = pow(abs(nWS), 4.0);
                bw /= max(bw.x + bw.y + bw.z, 1e-4);

                half3 nx = UnpackNormalScale(SAMPLE_TEXTURE2D(_CliffNormalTex, sampler_GrassTex, posWS.zy * _CliffTiling), _CliffNormalStrength);
                half3 ny = UnpackNormalScale(SAMPLE_TEXTURE2D(_CliffNormalTex, sampler_GrassTex, posWS.xz * _CliffTiling), _CliffNormalStrength);
                half3 nz = UnpackNormalScale(SAMPLE_TEXTURE2D(_CliffNormalTex, sampler_GrassTex, posWS.xy * _CliffTiling), _CliffNormalStrength);

                return float3(0.0, nx.y, nx.x * sign(nWS.x)) * bw.x
                     + float3(ny.x, 0.0, ny.y) * bw.y
                     + float3(nz.x * sign(nWS.z), nz.y, 0.0) * bw.z;
            }

            float SampleTerrainBumpHeight(float3 posWS, float3 nWS, float trailW, float stoneW, float cliffW)
            {
                half3 gCol = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, posWS.xz * _GrassTiling).rgb;
                half3 tCol = SAMPLE_TEXTURE2D(_TrailTex, sampler_GrassTex, posWS.xz * _TrailTiling).rgb;
                half3 sCol = SAMPLE_TEXTURE2D(_StoneTex, sampler_GrassTex, posWS.xz * _StoneTiling).rgb;
                half3 cCol = SampleTriplanarCliff(posWS, nWS);

                half3 blended = lerp(gCol, tCol, trailW);
                blended = lerp(blended, sCol, stoneW);
                blended = lerp(blended, cCol, cliffW);
                return dot(blended, half3(0.299, 0.587, 0.114));
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 posWS = input.positionWS;
                float3 baseNormal = normalize(input.normalWS);

                // Dual-frequency organic mask noise so transitions never look grid-aligned
                float macroNoise = ValueNoise2D(posWS.xz * 0.065) * 0.65 + ValueNoise2D(posWS.xz * 0.19 + float2(7.3, 19.1)) * 0.35;

                // Splat weights from smooth vertex colors: R=trail, G=courtyard stone, B=cliff, A=riverbed
                float trailMask = smoothstep(0.18, 0.72, input.color.r + (macroNoise - 0.5) * 0.42);
                float stoneMask = smoothstep(0.24, 0.76, input.color.g + (macroNoise - 0.5) * 0.28);
                float slopeCliff = smoothstep(0.86, 0.56, saturate(baseNormal.y));
                float cliffMask = saturate(max(input.color.b, slopeCliff));
                cliffMask = smoothstep(0.12, 0.68, cliffMask + (macroNoise - 0.5) * 0.24);
                float riverMask = smoothstep(0.18, 0.72, input.color.a + (macroNoise - 0.5) * 0.20);

                // 1. Forest grass with rotated variation blend to eliminate visible tiling
                float2 grassUV1 = posWS.xz * _GrassTiling;
                float2 grassUV2 = float2(posWS.z * 0.866 - posWS.x * 0.5, posWS.x * 0.866 + posWS.z * 0.5) * (_GrassTiling * 0.78);
                half3 grassA = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, grassUV1).rgb;
                half3 grassB = SAMPLE_TEXTURE2D(_GrassDarkTex, sampler_GrassTex, grassUV2).rgb;
                half3 forestCol = lerp(grassA, grassB, smoothstep(0.32, 0.72, macroNoise)) * _GrassTint.rgb;

                // 2. Dirt & pebble trail
                half3 trailSample = SAMPLE_TEXTURE2D(_TrailTex, sampler_GrassTex, posWS.xz * _TrailTiling).rgb;
                half3 trailCol = trailSample * _TrailTint.rgb;

                // 3. Courtyard gravel/stone
                half3 stoneSample = SAMPLE_TEXTURE2D(_StoneTex, sampler_GrassTex, posWS.xz * _StoneTiling).rgb;
                half3 stoneCol = stoneSample * _StoneTint.rgb;

                // 4. Triplanar cliff rock with mossy upper ledges
                half3 cliffCol = SampleTriplanarCliff(posWS, baseNormal) * _CliffTint.rgb;
                float ledgeMoss = smoothstep(0.66, 0.88, baseNormal.y) * smoothstep(0.42, 0.75, macroNoise);
                cliffCol = lerp(cliffCol, forestCol * 0.90, ledgeMoss * 0.55);

                // Height-modulated blending for crisp transitions at stone/dirt borders
                float hTrail = dot(trailSample, half3(0.33, 0.34, 0.33));
                float trailBlend = saturate(trailMask + (hTrail - 0.5) * 0.35 * trailMask);

                half3 albedo = lerp(forestCol, trailCol, trailBlend);
                albedo = lerp(albedo, stoneCol, stoneMask);
                albedo = lerp(albedo, cliffCol, cliffMask);
                albedo = lerp(albedo, cliffCol * _RiverbedTint.rgb * 1.35, riverMask);
                albedo *= _BaseColor.rgb;

                // Texture-derived micro bump normal for crisp sunlight & grazing relief
                float eps = 0.08;
                float h0 = SampleTerrainBumpHeight(posWS, baseNormal, trailBlend, stoneMask, cliffMask);
                float hx = SampleTerrainBumpHeight(posWS + float3(eps, 0.0, 0.0), baseNormal, trailBlend, stoneMask, cliffMask);
                float hz = SampleTerrainBumpHeight(posWS + float3(0.0, 0.0, eps), baseNormal, trailBlend, stoneMask, cliffMask);
                float3 cliffNormalOffset = SampleTriplanarCliffNormalOffset(posWS, baseNormal) * cliffMask;
                float3 perturbedNormal = normalize(baseNormal + float3((h0 - hx) * _BumpStrength, 0.0, (h0 - hz) * _BumpStrength) + cliffNormalOffset);

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light mainLight = GetMainLight(shadowCoord);

                half aoFactor = 1.0h;
                half directAO = 1.0h;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);
                    aoFactor = ao.indirectAmbientOcclusion;
                    directAO = ao.directAmbientOcclusion;
                #endif

                half NdotL = saturate(dot(perturbedNormal, mainLight.direction));
                half3 direct = mainLight.color * (NdotL * mainLight.shadowAttenuation * directAO);

                float localSmooth = saturate(_Smoothness + riverMask * 0.35 + stoneMask * 0.06);
                float3 halfVec = SafeNormalize(mainLight.direction + viewDirWS);
                half specPower = lerp(6.0, 48.0, localSmooth);
                half spec = pow(saturate(dot(perturbedNormal, halfVec)), specPower) * localSmooth * 0.22 * mainLight.shadowAttenuation * directAO;

                half3 ambientSH = max(SampleSH(perturbedNormal), half3(0.22, 0.25, 0.28)) * aoFactor;
                half3 color = ambientSH * albedo + albedo * direct + mainLight.color * spec;

                #ifdef _ADDITIONAL_LIGHTS
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
                {
                    Light addLight = GetAdditionalLight(lightIndex, posWS);
                    half addNdotL = saturate(dot(perturbedNormal, addLight.direction));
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
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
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
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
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
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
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
