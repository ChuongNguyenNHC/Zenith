#ifndef ZENITH_INK_EMBER_INCLUDED
#define ZENITH_INK_EMBER_INCLUDED
TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
TEXTURE2D(_RampTex); SAMPLER(sampler_RampTex);
CBUFFER_START(UnityPerMaterial)
float4 _Tint, _RimColor;
float _TintWeight, _EmissionIntensity, _EdgeSoftness, _DissolveOffset, _Distortion, _CrackWeight;
CBUFFER_END
float _ZenithEditModeFreeze;
float ZenithAnimTime() { return _Time.y * (1.0 - saturate(_ZenithEditModeFreeze)); }
struct Attributes
{
    float4 positionOS : POSITION;
    float2 uv : TEXCOORD0;
    half4 color : COLOR;
};
struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    half4 color : COLOR;
};
Varyings Vert(Attributes v)
{
    Varyings o;
    o.positionCS=TransformObjectToHClip(v.positionOS.xyz);
    o.uv=v.uv;
    o.color=v.color;
    return o;
}
float Noise(float2 uv) { return SAMPLE_TEXTURE2D(_NoiseTex,sampler_NoiseTex,uv).r; }
float2 Flow(float2 uv)
{
    float t = ZenithAnimTime();
    return float2(Noise(uv+t*float2(.13,-.26)),Noise(uv*1.83+t*float2(-.18,.21)))-.5;
}
#endif
