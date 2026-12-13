Shader "Zenith/VFX/WaterSlash"
{
    Properties
    {
        _MainTex ("Slash Silhouette (A)", 2D) = "white" {}
        _NoiseTex ("Flow Noise (Perlin)", 2D) = "gray" {}
        _FoamTex ("Cellular Foam (Voronoi)", 2D) = "white" {}
        _DeepColor ("Deep Teal Water", Color) = (0.06, 0.42, 0.56, 1)
        _ShallowColor ("Luminous Aqua Body", Color) = (0.34, 0.88, 0.96, 1)
        [HDR] _FoamColor ("Crest Foam (HDR)", Color) = (1.35, 1.48, 1.55, 1)
        _FlowSpeed ("Dual Scroll Speed (XY, ZW)", Vector) = (-2.6, 0.45, -1.5, -0.35)
        _WaveAmp ("Vertex Whip Amplitude", Range(0, 0.15)) = 0.042
        _FoamThreshold ("Foam Crest Threshold", Range(0.1, 0.95)) = 0.56
        _EdgeSoftness ("Erosion Edge Softness", Range(0.01, 0.25)) = 0.065
        _AlphaBoost ("Opacity Boost", Range(0.2, 2.0)) = 1.15
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+5"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "StylizedWaterSlash"
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_FoamTex); SAMPLER(sampler_FoamTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _ShallowColor;
                float4 _FoamColor;
                float4 _FlowSpeed;
                float _WaveAmp;
                float _FoamThreshold;
                float _EdgeSoftness;
                float _AlphaBoost;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float t = _Time.y;
                // Dynamic sinusoidal liquid whip along the ribbon spine so splash crests lash organically
                float tipMask = sin(saturate(v.uv.x) * 3.14159265);
                float ripple = sin(v.uv.x * 14.0 - t * 18.0 + v.uv.y * 5.0) * _WaveAmp * tipMask;
                float3 posOS = v.positionOS.xyz + v.normalOS * ripple;
                float3 posWS = TransformObjectToWorld(posOS);
                o.positionCS = TransformWorldToHClip(posWS);
                o.color = v.color;
                o.uv = v.uv;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewDirWS = GetWorldSpaceViewDir(posWS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 uv = i.uv;

                // Dual-panning opposing noise scroll along the ribbon length (churning stylized liquid!)
                float nA = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv * float2(2.6, 1.4) + t * _FlowSpeed.xy).r;
                float nB = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv * float2(4.2, 2.2) + t * _FlowSpeed.zw).r;
                float churn = saturate(nA * 0.62 + nB * 0.55);

                // Tapered crescent silhouette (sharp tips at u=0..1, full curved body in middle)
                float silTex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a;
                float tipTaper = smoothstep(0.0, 0.14, uv.x) * smoothstep(1.0, 0.80, uv.x);
                float edgeTaper = smoothstep(0.0, 0.18, uv.y) * smoothstep(1.0, 0.82, uv.y);
                float baseMask = saturate(lerp(tipTaper * edgeTaper, silTex * tipTaper, 0.55));

                // Cellular Voronoi foam concentrated along the sharp leading crest (v -> 1) and breaking droplets
                float2 foamUv = uv * float2(3.8, 2.0) + float2(-t * 2.1, (churn - 0.5) * 0.25);
                float cell = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, foamUv).r;

                // Vertex/particle alpha drives smooth liquid erosion breakup over lifetime
                float lifeAlpha = saturate(i.color.a);
                float field = baseMask * (0.45 + 0.55 * uv.x) + churn * 0.34 - (1.0 - lifeAlpha) * 1.15;
                float cutout = smoothstep(0.0, _EdgeSoftness, field);
                if (cutout < 0.01) discard;

                // Stylized Fresnel rim + bright white-aqua leading foam border along erosion edge
                float3 N = normalize(i.normalWS);
                float3 V = normalize(i.viewDirWS);
                float fresnel = pow(1.0 - abs(dot(N, V)), 2.2);

                float leadingCrest = smoothstep(0.58, 0.92, uv.y + (churn - 0.5) * 0.25);
                float erodeBorder = (1.0 - smoothstep(_EdgeSoftness, _EdgeSoftness * 2.8, field)) * 0.85;
                float foamMask = saturate(max(leadingCrest * smoothstep(_FoamThreshold - 0.18, _FoamThreshold + 0.16, cell + 0.25), erodeBorder));

                // Two-tone anime/stylized water body ramp (deep teal base -> luminous aqua -> HDR crisp white foam)
                float bodyBand = smoothstep(0.28, 0.72, uv.y * 0.65 + churn * 0.45);
                half3 waterCol = lerp(_DeepColor.rgb, _ShallowColor.rgb, bodyBand);
                waterCol += _ShallowColor.rgb * fresnel * 0.45;
                half3 finalCol = lerp(waterCol, _FoamColor.rgb, foamMask) * i.color.rgb;

                half finalAlpha = saturate(cutout * (0.62 + 0.38 * foamMask) * lifeAlpha * _AlphaBoost);
                return half4(finalCol, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
