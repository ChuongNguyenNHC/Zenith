Shader "Zenith/VFX/WaterRipple"
{
    Properties
    {
        _NoiseTex ("Organic Edge Noise", 2D) = "gray" {}
        _TintColor ("Translucent Wet Tint", Color) = (0.18, 0.62, 0.74, 1)
        [HDR] _CrestColor ("Ripple Crest Glint", Color) = (0.95, 1.15, 1.22, 1)
        _Fade ("Lifecycle Alpha", Range(0, 1)) = 1
        _RippleSpeed ("Ripple Outward Speed", Float) = 2.4
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+2"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "StylizedWaterRipple"
            Cull Off
            ZWrite Off
            Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _TintColor;
                float4 _CrestColor;
                float _Fade;
                float _RippleSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 1.0) discard;

                float t = _Time.y;
                float ang = atan2(p.y, p.x);
                // Organic splashed contour (breaks up geometric circle silhouette!)
                float n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, i.uv * 2.2 + float2(t * 0.08, -t * 0.06)).r;
                float warpedR = r + (n - 0.5) * 0.16;

                // Soft wet outer stain fading seamlessly into terrain (NO opaque plastic blue disc!)
                float outerMask = 1.0 - smoothstep(0.62, 0.96, warpedR);

                // Two staggered concentric outward-expanding water ripple crests
                float wave1 = frac(warpedR * 2.4 - t * (_RippleSpeed * 0.38));
                float ring1 = smoothstep(0.76, 0.90, wave1) * (1.0 - smoothstep(0.90, 0.99, wave1));
                float wave2 = frac(warpedR * 3.6 - t * (_RippleSpeed * 0.55) + 0.45);
                float ring2 = smoothstep(0.80, 0.92, wave2) * (1.0 - smoothstep(0.92, 0.99, wave2)) * 0.65;

                // Delicate foam rim near the outer splash border
                float outerRim = smoothstep(0.58, 0.78, warpedR) * (1.0 - smoothstep(0.78, 0.94, warpedR)) * (0.45 + 0.55 * n);
                float crest = saturate(max(max(ring1, ring2) * (1.0 - r * 0.45), outerRim * 0.75));

                half3 rgb = lerp(_TintColor.rgb, _CrestColor.rgb, crest);
                // Keep base puddle whisper-translucent (0.20) while crisp white-aqua ripples read cleanly (0.68)!
                half alpha = saturate((outerMask * 0.22 + crest * 0.58) * outerMask * saturate(_Fade));
                if (alpha < 0.008) discard;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
