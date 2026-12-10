Shader "Zenith/Environment/StylizedCloudSkyURP"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.16, 0.44, 0.78, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.38, 0.68, 0.92, 1)
        _HorizonColor ("Horizon Color", Color) = (0.78, 0.89, 0.96, 1)
        _GroundColor ("Ground Color", Color) = (0.56, 0.67, 0.75, 1)

        _SunColor ("Sun Core Color", Color) = (1.0, 0.94, 0.76, 1)
        _SunHaloColor ("Sun Halo Color", Color) = (1.0, 0.82, 0.52, 1)
        _SunSize ("Sun Disc Size", Range(0.995, 0.9999)) = 0.9991
        _SunHaloPower ("Sun Halo Tightness", Range(2.0, 64.0)) = 18.0
        _SunHaloIntensity ("Sun Halo Intensity", Range(0.0, 2.0)) = 0.75

        _CloudLitColor ("Cloud Lit Color", Color) = (1.0, 0.97, 0.91, 1)
        _CloudShadowColor ("Cloud Shadow Color", Color) = (0.64, 0.76, 0.90, 1)
        _CloudRimColor ("Cloud Sun Rim Color", Color) = (1.0, 0.89, 0.70, 1)
        _CloudCoverage ("Cloud Coverage", Range(0.0, 1.0)) = 0.46
        _CloudSoftness ("Cloud Edge Softness", Range(0.02, 0.4)) = 0.14
        _CloudScale ("Cloud Scale", Float) = 1.35
        _CloudSpeed ("Cloud Drift Speed", Vector) = (0.012, 0.004, 0.022, -0.003)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                half4 _SunHaloColor;
                float _SunSize;
                float _SunHaloPower;
                float _SunHaloIntensity;
                half4 _CloudLitColor;
                half4 _CloudShadowColor;
                half4 _CloudRimColor;
                float _CloudCoverage;
                float _CloudSoftness;
                float _CloudScale;
                float4 _CloudSpeed;
            CBUFFER_END

            float _ZenithEditModeFreeze;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDirWS : TEXCOORD0;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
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

            float FbmCloud(float2 p)
            {
                float v = 0.0;
                float amp = 0.52;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 4; i++)
                {
                    v += amp * ValueNoise(p);
                    p = mul(rot, p) * 2.03 + float2(17.1, 31.7);
                    amp *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.viewDirWS = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.viewDirWS);
                float3 sunDir = normalize(_MainLightPosition.xyz);

                float up = saturate(dir.y);
                float down = saturate(-dir.y);

                // Smooth stylized sky gradient
                half3 sky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, pow(up, 0.45));
                sky = lerp(sky, _ZenithColor.rgb, smoothstep(0.18, 0.85, up));
                sky = lerp(sky, _GroundColor.rgb, smoothstep(0.0, 0.25, down));

                // Sun glow and crisp stylized disc
                float sunDot = saturate(dot(dir, sunDir));
                float halo = pow(sunDot, _SunHaloPower) * _SunHaloIntensity;
                float wideGlow = pow(sunDot, 4.0) * 0.28;
                float sunDisc = smoothstep(_SunSize, _SunSize + 0.0005, sunDot) * smoothstep(-0.02, 0.03, dir.y);

                sky += _SunHaloColor.rgb * (halo + wideGlow);
                sky = lerp(sky, _SunColor.rgb * 1.35, saturate(sunDisc));

                // Two drifting stylized cloud layers above the horizon
                float horizonMask = smoothstep(0.0, 0.14, dir.y);
                if (horizonMask > 0.001)
                {
                    float2 proj = dir.xz / (max(dir.y, 0.0) + 0.22);
                    float animTime = _Time.y * (1.0 - saturate(_ZenithEditModeFreeze));

                    float2 uv1 = proj * _CloudScale + animTime * _CloudSpeed.xy;
                    float2 uv2 = proj * (_CloudScale * 1.75) + animTime * _CloudSpeed.zw + float2(9.4, 3.2);

                    float n1 = FbmCloud(uv1);
                    float n2 = FbmCloud(uv2);
                    float cloudNoise = lerp(n1, n2, 0.35);

                    float threshold = 1.0 - _CloudCoverage;
                    float cloudAlpha = smoothstep(threshold, threshold + _CloudSoftness, cloudNoise);

                    // Top/bottom and sun-facing stylized shading
                    float topHighlight = smoothstep(threshold, threshold + _CloudSoftness * 2.2, n1);
                    half3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudLitColor.rgb, topHighlight);

                    float rim = pow(sunDot, 5.0) * (1.0 - cloudAlpha * 0.45);
                    cloudCol += _CloudRimColor.rgb * rim * 0.65;

                    // Blend lightly toward horizon haze in the distance
                    cloudCol = lerp(_HorizonColor.rgb, cloudCol, smoothstep(0.02, 0.24, dir.y));
                    sky = lerp(sky, cloudCol, cloudAlpha * horizonMask * 0.88);
                }

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
