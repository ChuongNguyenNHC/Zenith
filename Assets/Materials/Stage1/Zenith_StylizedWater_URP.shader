Shader "Zenith/Environment/StylizedWaterURP"
{
    Properties
    {
        _DeepColor ("Deep Jade Color", Color) = (0.13, 0.41, 0.48, 1)
        _ShallowColor ("Shallow Turquoise Color", Color) = (0.29, 0.65, 0.70, 1)
        _FoamColor ("Foam Color", Color) = (0.90, 0.98, 1.0, 1)
        _FlowSpeed ("Flow Speed (XY, ZW)", Vector) = (0.38, -0.52, -0.22, -0.34)
        _RippleScale ("Ripple Scale", Float) = 0.55
        _FoamThreshold ("Foam Threshold", Range(0.45, 0.95)) = 0.72
        _SpecularPower ("Sun Specular Power", Range(8.0, 128.0)) = 48.0
        _SpecularIntensity ("Sun Specular Intensity", Range(0.0, 2.0)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _FoamColor;
                float4 _FlowSpeed;
                float _RippleScale;
                float _FoamThreshold;
                float _SpecularPower;
                float _SpecularIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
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
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                posWS.y += sin(posWS.x * 0.8 + _Time.y * 2.2) * 0.025 + cos(posWS.z * 0.9 - _Time.y * 1.8) * 0.025;

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv1 = input.positionWS.xz * _RippleScale + _Time.y * _FlowSpeed.xy;
                float2 uv2 = input.positionWS.xz * (_RippleScale * 1.65) + _Time.y * _FlowSpeed.zw;

                float n1 = ValueNoise(uv1);
                float n2 = ValueNoise(uv2);
                float ripple = (n1 + n2) * 0.5;

                // Stylized flowing streaks along world space
                float streak = sin(input.positionWS.x * 1.3 + input.positionWS.z * 1.7 - _Time.y * 2.6 + n1 * 3.0) * 0.5 + 0.5;
                float foamMask = smoothstep(_FoamThreshold, _FoamThreshold + 0.08, lerp(ripple, streak, 0.45));

                half3 waterCol = lerp(_DeepColor.rgb, _ShallowColor.rgb, smoothstep(0.28, 0.72, ripple));
                waterCol = lerp(waterCol, _FoamColor.rgb, foamMask * 0.85);

                // Perturbed stylized normal for sunlit creek sparkle
                float3 normalWS = normalize(input.normalWS + float3((n1 - 0.5) * 0.28, 0.0, (n2 - 0.5) * 0.28));
                Light mainLight = GetMainLight();
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 halfVec = normalize(mainLight.direction + viewDirWS);

                float ndl = saturate(dot(normalWS, mainLight.direction)) * 0.55 + 0.45;
                float spec = pow(saturate(dot(normalWS, halfVec)), _SpecularPower) * _SpecularIntensity;
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), 3.0) * 0.35;

                half3 color = waterCol * (mainLight.color * ndl + half3(0.28, 0.36, 0.42))
                            + mainLight.color * spec
                            + half3(0.65, 0.85, 0.95) * fresnel;

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
