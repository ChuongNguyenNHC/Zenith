Shader "Zenith/URP/SunburnAuraOverlay"
{
    Properties
    {
        _BurnNoiseTex ("Ember Noise (R=FBM, G=Cracks, B=Flames)", 2D) = "white" {}
        _HeatIntensity ("Heat Intensity", Range(0, 1)) = 0
        _CoolIntensity ("Cool Relief Intensity", Range(0, 1)) = 0
        _OutlineWidth ("Outline Extrude Width", Range(0, 0.06)) = 0.030
        _NoiseScale ("Crack & Flame Tiling", Float) = 1.95
        _ScrollSpeed ("Flame Scroll Speed", Float) = 1.45
        _FresnelPower ("Fresnel Rim Power", Range(0.8, 6.0)) = 1.95
        [HDR] _FireCoreColor ("Fire Core Color (HDR)", Color) = (2.5, 1.42, 0.18, 1)
        [HDR] _FireEdgeColor ("Fire Outer Edge Color (HDR)", Color) = (1.45, 0.14, 0.02, 1)
        _CharColor ("Charred Sear Color", Color) = (0.14, 0.03, 0.01, 1)
        [HDR] _CoolMistColor ("Crystal Water Cooling Sheen", Color) = (0.38, 0.92, 1.02, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "IgnoreProjector" = "True"
        }

        // =====================================================================
        // PASS 1: Bold Licking Fiery Silhouette Outline / Cool Jade Rim Shell
        // Alpha-blended so saturated crimson-vermilion flame tongues read clearly
        // even against bright sunlit sandstone & mountain daylight!
        // =====================================================================
        Pass
        {
            Name "SunburnFieryOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex VertOutline
            #pragma fragment FragOutline
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BurnNoiseTex);
            SAMPLER(sampler_BurnNoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float _HeatIntensity;
                float _CoolIntensity;
                float _OutlineWidth;
                float _NoiseScale;
                float _ScrollSpeed;
                float _FresnelPower;
                float4 _FireCoreColor;
                float4 _FireEdgeColor;
                float4 _CharColor;
                float4 _CoolMistColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posOS      : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
            };

            Varyings VertOutline(Attributes input)
            {
                Varyings o;
                float heat = saturate(_HeatIntensity);
                float activeAmt = heat;

                float t = _Time.y;
                float wave1 = sin(input.positionOS.y * 16.0 - t * 10.5 + input.positionOS.x * 8.0) * 0.5 + 0.5;
                float wave2 = cos(input.positionOS.z * 13.0 - t * 7.8 - input.positionOS.y * 6.0) * 0.5 + 0.5;
                float lickWave = wave1 * 0.65 + wave2 * 0.35;

                float extrude = _OutlineWidth * (0.68 + 0.85 * lickWave) * saturate(activeAmt * 1.15);
                // Bias fire silhouette slightly upward so flame licks naturally rise off shoulders & forearms
                float3 dirOS = normalize(input.normalOS + float3(0, 0.30 * heat * lickWave, 0));
                float3 extrudedOS = input.positionOS.xyz + dirOS * extrude;

                float3 posWS = TransformObjectToWorld(extrudedOS);
                o.positionCS = TransformWorldToHClip(posWS);
                o.posOS = input.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.viewDirWS = GetWorldSpaceViewDir(posWS);
                return o;
            }

            half4 FragOutline(Varyings input) : SV_Target
            {
                float heat = saturate(_HeatIntensity);
                if (heat < 0.01) discard;

                float t = _Time.y;
                float2 uvFlame = float2((input.posOS.x + input.posOS.z) * _NoiseScale, input.posOS.y * _NoiseScale * 0.9 - t * _ScrollSpeed);
                float4 n1 = SAMPLE_TEXTURE2D(_BurnNoiseTex, sampler_BurnNoiseTex, uvFlame);
                float4 n2 = SAMPLE_TEXTURE2D(_BurnNoiseTex, sampler_BurnNoiseTex, uvFlame * 1.65 + float2(0.41, -t * 0.85));

                float flameMask = saturate(n1.b * 0.58 + n2.r * 0.52);
                // Vivid continuous inner blaze + licking serrated flame tips
                float outerFlame = smoothstep(lerp(0.55, 0.14, heat), 0.72, flameMask);
                float hotCore = smoothstep(0.42, 0.86, flameMask);

                // Dark crimson outer silhouette -> blazing vermilion -> incandescent gold inner edge
                float3 fireCol = lerp(_FireEdgeColor.rgb, _FireCoreColor.rgb, hotCore);
                float flicker = 0.86 + 0.14 * sin(t * 13.0 + input.posOS.y * 9.0);
                float fireAlpha = saturate((0.35 + 0.65 * outerFlame) * heat * flicker * 0.94);

                return half4(fireCol, fireAlpha);
            }
            ENDHLSL
        }

        // =====================================================================
        // PASS 2: Dark Souls / Elden Ring Style Charred Sear + Molten Ember Cracks
        // & Saturated Fiery Rim / Cool Translucent Jade Breath Veil
        // =====================================================================
        Pass
        {
            Name "SunburnBodyEmberVeins"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex VertBody
            #pragma fragment FragBody
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BurnNoiseTex);
            SAMPLER(sampler_BurnNoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float _HeatIntensity;
                float _CoolIntensity;
                float _OutlineWidth;
                float _NoiseScale;
                float _ScrollSpeed;
                float _FresnelPower;
                float4 _FireCoreColor;
                float4 _FireEdgeColor;
                float4 _CharColor;
                float4 _CoolMistColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posOS      : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
            };

            Varyings VertBody(Attributes input)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                o.posOS = input.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.viewDirWS = GetWorldSpaceViewDir(posWS);
                return o;
            }

            half4 FragBody(Varyings input) : SV_Target
            {
                float heat = saturate(_HeatIntensity);
                float cool = saturate(_CoolIntensity);
                if (heat < 0.01 && cool < 0.01) discard;

                float3 N = normalize(input.normalWS);
                float3 V = normalize(input.viewDirWS);
                float ndotv = saturate(dot(N, V));
                float fresnel = pow(1.0 - ndotv, _FresnelPower);

                float t = _Time.y;
                float2 uvBase = float2((input.posOS.x + input.posOS.z) * _NoiseScale, input.posOS.y * _NoiseScale);
                float4 turb = SAMPLE_TEXTURE2D(_BurnNoiseTex, sampler_BurnNoiseTex, uvBase * 0.85 - float2(0, t * _ScrollSpeed * 0.55));
                float2 warpedUv = uvBase + (turb.ra - 0.5) * 0.16;
                float4 crackSample = SAMPLE_TEXTURE2D(_BurnNoiseTex, sampler_BurnNoiseTex, warpedUv);

                float pulse = 0.84 + 0.16 * sin(t * 9.0 + turb.r * 6.0);

                // Charred scorch halo immediately framing every glowing ember crack (high daylight contrast!)
                float charBand = smoothstep(lerp(0.50, 0.16, heat), lerp(0.70, 0.42, heat), crackSample.g) * heat;
                // Blazing molten orange-gold ember vein inside the charred seam
                float emberCore = smoothstep(lerp(0.68, 0.34, heat), 0.90, crackSample.g) * heat;
                // Saturated fiery rim wrapping muscles & cloth silhouette
                float rimFlame = fresnel * (0.68 + 0.48 * turb.b) * heat;

                float3 veinCol = lerp(_CharColor.rgb, _FireEdgeColor.rgb, saturate(emberCore * 1.45 + rimFlame * 0.85));
                veinCol = lerp(veinCol, _FireCoreColor.rgb, saturate(emberCore * 1.15 * pulse));

                float heatAlpha = saturate(charBand * 0.58 + emberCore * 0.92 + rimFlame * 0.88);

                // Crisp visible crystal-aqua wet water sheen & downward streaming ripples while IN WATER / COOLED
                // (zero thick extruded neon face outline — pure translucent Fresnel liquid flow across body!)
                float2 uvCool = float2((input.posOS.x - input.posOS.z) * 2.2, input.posOS.y * 1.85 + t * 1.35);
                float waterStream = SAMPLE_TEXTURE2D(_BurnNoiseTex, sampler_BurnNoiseTex, uvCool).g;
                float waterRipple = SAMPLE_TEXTURE2D(_BurnNoiseTex, sampler_BurnNoiseTex, uvCool * 1.45 + float2(0.3, t * 0.65)).r;
                float wetSpecularRim = pow(1.0 - ndotv, 2.35);
                float streamSheen = smoothstep(0.46, 0.88, waterStream) * (0.65 + 0.35 * waterRipple);
                float coolAlpha = saturate((wetSpecularRim * 0.62 + streamSheen * 0.36) * cool);

                float totalW = max(0.0001, heatAlpha + coolAlpha);
                float3 rgb = (veinCol * heatAlpha + _CoolMistColor.rgb * coolAlpha) / totalW;
                float alpha = saturate(max(heatAlpha, coolAlpha));
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
