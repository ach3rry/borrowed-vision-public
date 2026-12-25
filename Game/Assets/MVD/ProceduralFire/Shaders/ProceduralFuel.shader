Shader "MVD/Procedural Fire/Fuel"
{
    // 燃料表面：保留真实木炭/木柴的贴图与明暗，裂缝与余热只随 _Heat 发亮。
    // 冷态 _Heat = 0 时完全不发光（Debug 包与燃烧规范的硬要求）；裂纹遮罩用程序化哈希，不用火焰图集。
    Properties
    {
        _BaseMap("Fuel albedo", 2D) = "white" {}
        _BaseColor("Tint", Color) = (.055, .048, .043, 1)
        _Heat("Heat", Range(0,1)) = 0
        _Seed("Instance seed", Float) = 0
        _CrackScale("Crack scale", Float) = 27
        _Emission("Emission gain", Float) = 2.6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        float4 _BaseColor;
        float _Heat, _Seed, _CrackScale, _Emission;
        CBUFFER_END
        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        ENDHLSL
        Pass
        {
            Name "FuelForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
            struct V { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1; float2 uv:TEXCOORD2; };
            V Vert(A a)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(a.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(a.normalOS);
                o.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                return o;
            }
            float Hash(float3 p) { p = frac(p * .1031); p += dot(p, p.yzx + 33.33); return frac((p.x + p.y) * p.z); }
            float4 Frag(V i) : SV_Target
            {
                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                // 炭块没有可用 UV：用世界位置哈希做块面明暗，冷态也能读出颗粒，不是一块纯黑。
                float grain = .62 + .38 * Hash(floor(i.positionWS * 34) + _Seed);
                albedo *= grain;
                float3 n = normalize(i.normalWS);
                Light main = GetMainLight();
                float3 lit = albedo * (main.color * saturate(dot(n, main.direction)) +
                                       SampleSH(n));
                float heat = saturate(_Heat);
                // 裂纹：两层哈希，只在热态露出暗红到橙的余烬；冷态乘 0 完全无光。
                float3 q = i.positionWS * _CrackScale + _Seed;
                float crack = smoothstep(.62, .95, Hash(floor(q)) * .6 + Hash(floor(q * .47 + 7.1)) * .6);
                float flicker = .86 + .09 * sin(_Time.y * 4.3 + _Seed * 19.1) + .05 * sin(_Time.y * 8.7 + _Seed * 3.7);
                float3 ember = lerp(float3(.48, .018, .001), float3(2.35, .29, .023), smoothstep(.25, .95, heat));
                lit += ember * crack * heat * heat * flicker * _Emission;
                return float4(lit, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
