Shader "Zenith/UI/InkWipe"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Zenith Ink Wipe)]
        _WipeProgress ("Wipe Progress", Range(0, 1)) = 1.0
        _WipeAngle ("Slash Slope", Range(-0.5, 0.5)) = 0.21
        _EdgeSoftness ("Edge Softness", Range(0.005, 0.25)) = 0.06
        _EmberEdgeColor ("Ember Edge Color", Color) = (0.839, 0.220, 0.141, 1)
        _EmberEdgeWidth ("Ember Edge Width", Range(0, 0.2)) = 0.055
        _EmberGlowBoost ("Ember Glow Boost", Range(0, 3)) = 1.4

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
            "RenderPipeline"="UniversalPipeline"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "ZenithUIInkWipe"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                float4 worldPos   : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4  _Color;
                half4  _TextureSampleAdd;
                float4 _ClipRect;
                float4 _MainTex_ST;
                float  _WipeProgress;
                float  _WipeAngle;
                float  _EdgeSoftness;
                half4  _EmberEdgeColor;
                float  _EmberEdgeWidth;
                float  _EmberGlowBoost;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                OUT.worldPos = IN.positionOS;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color * _Color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv) + _TextureSampleAdd;
                half4 col = tex * IN.color;

                // Diagonal 12-degree ink slash wipe left -> right
                float slopedX = IN.uv.x - (IN.uv.y - 0.5) * _WipeAngle;
                float threshold = lerp(-_EdgeSoftness - abs(_WipeAngle), 1.0 + _EdgeSoftness + abs(_WipeAngle), _WipeProgress);
                float dist = threshold - slopedX;

                float wipeMask = smoothstep(0.0, _EdgeSoftness, dist);

                // Subtle vermilion ember edge only while wiping (fades out cleanly at 0 and 1)
                float activeWipe = smoothstep(0.0, 0.08, _WipeProgress) * smoothstep(1.0, 0.92, _WipeProgress);
                float edgeBand = (1.0 - smoothstep(0.0, _EmberEdgeWidth, abs(dist))) * activeWipe;
                col.rgb += _EmberEdgeColor.rgb * edgeBand * _EmberGlowBoost;
                col.a *= wipeMask;

                #ifdef UNITY_UI_CLIP_RECT
                float2 inside = step(_ClipRect.xy, IN.worldPos.xy) * step(IN.worldPos.xy, _ClipRect.zw);
                col.a *= inside.x * inside.y;
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif

                return col;
            }
            ENDHLSL
        }
    }
}
