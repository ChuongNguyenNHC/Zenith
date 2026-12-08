Shader "Zenith/UI/SkillIconInkRim"
{
    Properties
    {
        _RenderMode ("Render Mode (0=WhiteFill, 1=LinearDepth)", Float) = 0
        _FillColor ("Silhouette Fill Color", Color) = (0.985, 0.980, 0.970, 1)
        _ShadeColor ("Soft Wrap Shade Color", Color) = (0.850, 0.855, 0.885, 1)
        _ContourColor ("Grazing Contour Color", Color) = (0.200, 0.210, 0.250, 1)
        _KeyLightDir ("Key Light Direction", Vector) = (0.55, 0.72, -0.42, 0)
        _ShadeStrength ("Soft Wrap Shade Strength", Range(0.0, 1.0)) = 0.24
        _ContourPower ("Contour Fresnel Power", Range(1.0, 6.0)) = 3.2
        _ContourStrength ("Contour Strength", Range(0.0, 1.0)) = 0.62
        _DepthNear ("Depth Near", Float) = 1.0
        _DepthFar ("Depth Far", Float) = 10.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "Queue"="Geometry"
            "RenderType"="Opaque"
        }

        Cull Back
        ZWrite On
        ZTest LEqual

        Pass
        {
            Name "ZenithSkillIconInkRim"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _RenderMode;
                half4 _FillColor;
                half4 _ShadeColor;
                half4 _ContourColor;
                float4 _KeyLightDir;
                half _ShadeStrength;
                half _ContourPower;
                half _ContourStrength;
                float _DepthNear;
                float _DepthFar;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 viewDirWS  : TEXCOORD1;
                float  viewDepth  : TEXCOORD2;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                float3 posVS = TransformWorldToView(posWS);
                OUT.viewDepth = -posVS.z;
                return OUT;
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                if (_RenderMode > 0.5)
                {
                    float d01 = saturate((IN.viewDepth - _DepthNear) / max(0.001, _DepthFar - _DepthNear));
                    return float4(d01, d01, d01, 1.0);
                }

                half3 N = normalize((half3)IN.normalWS);
                half3 V = normalize((half3)IN.viewDirWS);
                half3 L = normalize((half3)_KeyLightDir.xyz);

                half ndv = saturate(dot(N, V));
                // Half-Lambert smooth wrap lighting so low-poly flat triangles stay silky white
                half wrap = saturate(dot(N, L) * 0.5h + 0.5h);
                half3 fill = lerp(_ShadeColor.rgb, _FillColor.rgb, lerp(1.0h, wrap, _ShadeStrength));

                // Soft charcoal ink contour along silhouette grazing edges
                half fresnel = pow(max(0.0001h, 1.0h - ndv), _ContourPower);
                half edgeMask = smoothstep(0.42h, 0.86h, fresnel) * _ContourStrength;
                half3 finalRGB = lerp(fill, _ContourColor.rgb, edgeMask);

                return float4(finalRGB, 1.0);
            }
            ENDHLSL
        }
    }
}
