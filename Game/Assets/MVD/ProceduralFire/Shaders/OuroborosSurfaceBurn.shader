Shader "MVD/Procedural Fire/Ouroboros Surface Burn"
{
    // 衔尾蛇门楣的表面燃烧：石雕保持完整，裂纹按环向路径依次点亮。
    // 路径用物体空间的环向角度（模型竖直、蛇身绕成环），不依赖额外遮罩贴图，接缝放在咬尾处。
    Properties
    {
        _BaseMap("Stone albedo", 2D) = "white" {}
        _BaseColor("Stone tint", Color) = (.36, .31, .24, 1)
        _NormalMap("Stone normal", 2D) = "bump" {}
        _RingRadius("Ring radius (object units)", Float) = 1
        _RingWidth("Ring width", Range(.02,.6)) = .22
        _Progress("Propagation", Float) = 0
        _Heat("Heat", Range(0,1)) = 0
        _CharFade("Char", Range(0,1)) = 0
        _EdgeWidth("Edge width", Float) = .035
        _TimeValue("Time", Float) = 0
        _Intensity("Emission intensity", Float) = 5
        [HDR] _EmberColor("Ember", Color) = (.58, .026, .002, 1)
        [HDR] _HotColor("Hot front", Color) = (2.35, .5, .05, 1)
        _CrackScale("Crack scale", Float) = 22
        _Seed("Seed", Float) = 0
        _VertexPath("Use baked body path (R=path, G=crack)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "BurnCore.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        float4 _BaseColor;
        float _RingRadius, _RingWidth, _Progress, _Heat, _CharFade, _EdgeWidth, _TimeValue, _Intensity, _CrackScale, _Seed, _VertexPath;
        float4 _EmberColor, _HotColor;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
        ENDHLSL
        Pass
        {
            Name "SurfaceBurn"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct V { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1; float2 uv:TEXCOORD2; float3 positionOS:TEXCOORD3; float4 color:COLOR; };
            V Vert(A a)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(a.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(a.normalOS);
                o.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                o.positionOS = a.positionOS.xyz;
                o.color = a.color;
                return o;
            }
            float Hash(float3 p) { p = frac(p * .1031); p += dot(p, p.yzx + 33.33); return frac((p.x + p.y) * p.z); }
            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float4 Frag(V i) : SV_Target
            {
                // 环向路径：以门楣中心为轴，从正上方起顺时针归一化到 0..1；咬尾接缝在 0 处。
                float2 q = i.positionOS.xy / max(.0001, _RingRadius);
                float radius = length(q);
                // 顶点色烘焙的蛇身路径：0 = 蛇首，沿身体到咬尾；没有烘焙数据时退回环向角度。
                float path = _VertexPath > .5 ? i.color.r : frac(atan2(q.x, q.y) / 6.2831853 + .5);
                // 模型只有蛇环本身时不需要环形遮罩；留着半径参数给以后带背板的版本。
                float band = 1.0;
                // 裂纹：世界米制的多尺度脊线；模型本身的物体空间可能是 FBX 的百倍单位，不能直接用。
                float3 noiseSpace = (i.positionWS - TransformObjectToWorld(float3(0, 0, 0))) / max(.0001, _RingRadius) * _CrackScale + _Seed;
                float ridge = 1 - abs(2 * Noise(noiseSpace) - 1);
                float ridge2 = 1 - abs(2 * Noise(noiseSpace * 2.7 + 11.3) - 1);
                // 只让细窄的脊线发光：幂次把宽泛的噪声压成裂缝，避免整圈变成均匀灯带。
                float vein = pow(saturate(ridge), 9.0) * 1.25 + pow(saturate(ridge2), 11.0) * .75;
                float crack = smoothstep(.10, .45, vein) * band * lerp(1.0, saturate(i.color.g), _VertexPath);
                float region = 1.0;
                float detail = Noise(noiseSpace * .37 + 5.1);
                float4 mask = float4(crack, path, detail, region);

                float3 emission; float chared; float front;
                BurnCore_float(mask, _Progress, _Heat, _CharFade, _EdgeWidth, _TimeValue, _Intensity,
                    _EmberColor.rgb, _HotColor.rgb, emission, chared, front);

                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                albedo = lerp(albedo, albedo * .18, chared * .85);
                float3 n = normalize(i.normalWS);
                Light main = GetMainLight();
                float3 lit = albedo * (main.color * saturate(dot(n, main.direction)) + SampleSH(n));
                return float4(lit + emission, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
