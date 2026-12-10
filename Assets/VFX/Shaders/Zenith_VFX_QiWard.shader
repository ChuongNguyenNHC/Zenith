Shader "Zenith/VFX/QiWard"
{
    Properties
    {
        _NoiseTex ("Flow noise", 2D) = "gray" {}
        _CrackTex ("Lattice / Voronoi mask", 2D) = "black" {}
        _Tint ("Core edge tint", Color) = (0.94, 0.70, 0.24, 1)
        _HotColor ("Peak Fresnel highlight", Color) = (1.0, 0.94, 0.68, 1)
        _FresnelPower ("Fresnel power", Range(0.8, 6.0)) = 2.6
        _EmissionIntensity ("HDR intensity", Range(0, 6)) = 2.4
        _Opacity ("Overall opacity", Range(0, 1)) = 0.85
        _CrackStrength ("Filigree strength", Range(0, 2)) = 0.65
        _ScrollSpeed ("Upward scroll speed", Range(-3, 3)) = 0.55
        _SweepSpeed ("Energy sweep speed", Range(0, 6)) = 1.8
        _GroundFade ("Ground edge softness", Range(0.01, 0.5)) = 0.18
        _HitFlash ("Impact deflect pulse", Range(0, 2)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" }
        Pass
        {
            Cull Back
            ZWrite Off
            Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_CrackTex); SAMPLER(sampler_CrackTex);

            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            float4 _HotColor;
            float _FresnelPower;
            float _EmissionIntensity;
            float _Opacity;
            float _CrackStrength;
            float _ScrollSpeed;
            float _SweepSpeed;
            float _GroundFade;
            float _HitFlash;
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
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float heightN : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                o.uv = v.uv;
                // Works cleanly for both custom bell mesh (uv.y 0..1) and humanoid baked meshes
                o.heightN = v.uv.y;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(i.viewDirWS);
                float ndv = saturate(abs(dot(N, V)));

                // Crisp grazing-angle Fresnel rim — crystal clear center so fighter stays 100% readable!
                float fresnel = pow(1.0 - ndv, _FresnelPower);
                float razorEdge = pow(1.0 - ndv, _FresnelPower * 2.1);

                float animTime = _Time.y * (1.0 - saturate(_ZenithEditModeFreeze));

                // Flowing ink-brush Perlin modulation
                float2 uvFlow = float2(i.uv.x * 2.5, i.uv.y * 1.8 - animTime * _ScrollSpeed);
                float n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uvFlow).r;
                float n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uvFlow * 1.9 + float2(0.31, -animTime * 0.25)).r;
                float mist = saturate(n1 * 0.65 + n2 * 0.55);

                // Subtle Voronoi calligraphy filigree revealed near rim and during deflect pulse
                float2 crackUV = float2(i.uv.x * 3.0 + n1 * 0.06, i.uv.y * 2.4 - animTime * (_ScrollSpeed * 0.35));
                float crackSample = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, crackUV).r;
                float filigree = smoothstep(0.45, 0.85, crackSample) * _CrackStrength * (fresnel * 0.85 + 0.18 + _HitFlash * 0.65);

                // Travelling vertical Qi sweep ring
                float sweepPhase = frac(animTime * (_SweepSpeed * 0.35));
                float sweepBand = exp(-pow((i.heightN - sweepPhase) * 9.5, 2.0)) * 0.48 * (0.35 + fresnel * 0.65);

                // Soft dissolve at floor contact so zero harsh intersection seam
                float groundMask = smoothstep(0.0, _GroundFade, i.heightN);
                float topRim = smoothstep(1.0, 0.88, i.heightN) * 0.72 + 0.28;

                float intensity = (fresnel * (0.55 + mist * 0.75) + filigree + sweepBand + _HitFlash * (0.45 + fresnel * 0.85)) * groundMask * topRim;
                half3 col = lerp(_Tint.rgb, _HotColor.rgb, saturate(razorEdge * 1.3 + sweepBand * 0.8 + _HitFlash * 0.6));
                float alpha = saturate(intensity * _Opacity);

                return half4(col * _EmissionIntensity * (1.0 + _HitFlash * 1.15), alpha);
            }
            ENDHLSL
        }
    }
}
