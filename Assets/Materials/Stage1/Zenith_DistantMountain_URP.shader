Shader "Zenith/Environment/DistantMountainURP"
{
    Properties
    {
        _BaseColor ("Foothill Pine Color", Color) = (0.31, 0.43, 0.49, 1)
        _MidColor ("Slate Mountain Color", Color) = (0.43, 0.54, 0.63, 1)
        _PeakColor ("Sunlit Ridge Color", Color) = (0.78, 0.83, 0.87, 1)
        _MistColor ("Horizon Mist Color", Color) = (0.76, 0.85, 0.91, 1)
        _SunRimColor ("Dawn Peak Rim Color", Color) = (1.0, 0.91, 0.74, 1)
        _HeightMin ("Gradient Height Min", Float) = -10.0
        _HeightMax ("Gradient Height Max", Float) = 175.0
        _MistBottom ("Valley Mist Skirt Height", Float) = 28.0
        _MistStrength ("Aerial Perspective Strength", Range(0, 1)) = 0.52
        _RockTex ("Distant Rock Albedo", 2D) = "white" {}
        _RockNormalTex ("Distant Rock Normal", 2D) = "bump" {}
        _RockTiling ("Rock World Tiling", Float) = 0.022
        _RockDetailStrength ("Rock Albedo Detail Strength", Range(0, 1)) = 0.58
        _RockNormalStrength ("Rock Normal Strength", Range(0, 2)) = 1.1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry+10"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Back
        ZWrite On

        Pass
        {
            Name "DistantMountainForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_RockTex);
            TEXTURE2D(_RockNormalTex);
            SAMPLER(sampler_RockTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _MidColor;
                half4 _PeakColor;
                half4 _MistColor;
                half4 _SunRimColor;
                float _HeightMin;
                float _HeightMax;
                float _MistBottom;
                float _MistStrength;
                float _RockTiling;
                float _RockDetailStrength;
                float _RockNormalStrength;
            CBUFFER_END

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
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 posWS = input.positionWS;
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                float3 sunDir = normalize(_MainLightPosition.xyz);

                float hNorm = saturate((posWS.y - _HeightMin) / max(1.0, _HeightMax - _HeightMin));
                half3 rockCol = lerp(_BaseColor.rgb, _MidColor.rgb, smoothstep(0.05, 0.55, hNorm));
                rockCol = lerp(rockCol, _PeakColor.rgb, smoothstep(0.55, 0.98, hNorm));

                // Triplanar stylized rock facet albedo + normal detail on mountain slopes
                float3 bw = pow(abs(normalWS), 4.0);
                bw /= max(bw.x + bw.y + bw.z, 1e-4);
                float3 uvPos = posWS * _RockTiling;
                half3 rx = SAMPLE_TEXTURE2D(_RockTex, sampler_RockTex, uvPos.zy).rgb;
                half3 ry = SAMPLE_TEXTURE2D(_RockTex, sampler_RockTex, uvPos.xz).rgb;
                half3 rz = SAMPLE_TEXTURE2D(_RockTex, sampler_RockTex, uvPos.xy).rgb;
                half3 rockSample = rx * bw.x + ry * bw.y + rz * bw.z;
                half rockLuma = dot(rockSample, half3(0.299, 0.587, 0.114));
                half detailMod = saturate(0.55 + rockLuma * 0.90);
                rockCol *= lerp(1.0h, detailMod, _RockDetailStrength * smoothstep(0.12, 0.45, hNorm));

                half3 nx = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormalTex, sampler_RockTex, uvPos.zy), _RockNormalStrength);
                half3 ny = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormalTex, sampler_RockTex, uvPos.xz), _RockNormalStrength);
                half3 nz = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormalTex, sampler_RockTex, uvPos.xy), _RockNormalStrength);
                float3 rockNormalOffset = float3(0.0, nx.y, nx.x * sign(normalWS.x)) * bw.x
                                      + float3(ny.x, 0.0, ny.y) * bw.y
                                      + float3(nz.x * sign(normalWS.z), nz.y, 0.0) * bw.z;
                float3 perturbedNormal = normalize(normalWS + rockNormalOffset * smoothstep(0.10, 0.40, hNorm));

                // Directional sun shading + cool atmospheric ambient
                half ndl = saturate(dot(perturbedNormal, sunDir));
                half3 direct = _MainLightColor.rgb * (ndl * 0.62);
                half3 ambient = _MistColor.rgb * 0.42 + half3(0.10, 0.14, 0.18);
                half3 col = rockCol * (ambient + direct);

                // Warm sunlit crest rim facing the sun
                float fresnel = pow(1.0 - saturate(dot(perturbedNormal, viewDirWS)), 2.5);
                float sunFacing = saturate(dot(-viewDirWS, sunDir) * 0.5 + 0.5);
                col += _SunRimColor.rgb * (fresnel * sunFacing * smoothstep(0.35, 0.90, hNorm) * 0.28);

                // Soft valley mist skirt at the base of distant mountains + gentle aerial depth
                float dist = length(GetCameraPositionWS() - posWS);
                float distFade = saturate((dist - 220.0) / 480.0) * _MistStrength;
                float lowMist = (1.0 - smoothstep(-5.0, _MistBottom, posWS.y)) * 0.85;
                float mistFactor = saturate(max(distFade, lowMist));
                col = lerp(col, _MistColor.rgb, mistFactor);

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
