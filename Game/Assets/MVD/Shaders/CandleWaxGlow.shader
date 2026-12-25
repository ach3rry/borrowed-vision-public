// Additive warm shell over the upper part of a taper: fakes light scattering through wax near the flame.
// Drawn from both sides so the candle silhouette gets a soft rim even from the side.
Shader "MVD/Candle Wax Glow"
{
    Properties
    {
        [HDR] _GlowColor ("Glow", Color) = (1, .62, .28, 1)
        _GlowHeight ("Mesh height", Float) = .32
        _GlowStart ("Glow start (object Y)", Float) = .22
        _GlowIntensity ("Intensity", Range(0, 2)) = .38
        _NoiseScale ("Noise scale", Float) = 90
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+2" "RenderType"="Transparent" }
        Pass
        {
            Name "Glow"
            Cull Off
            ZWrite Off
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _GlowColor;
                float _GlowHeight, _GlowStart, _GlowIntensity, _NoiseScale;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; float3 normalWS : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionOS = input.positionOS.xyz;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float height = saturate((input.positionOS.y - _GlowStart) / max(.001, _GlowHeight - _GlowStart));
                // Break the glow into soft wax veins instead of a clean gradient.
                float noise = .72 + .28 * sin(input.positionOS.x * _NoiseScale + input.positionOS.z * _NoiseScale * 1.7);
                float rim = .55 + .45 * saturate(1 - abs(input.normalWS.y));
                half amount = height * height * rim * noise * _GlowIntensity;
                return half4(_GlowColor.rgb * amount, amount);
            }
            ENDHLSL
        }
    }
}
