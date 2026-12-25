// R17f 剧院式雨幕（weather scrim）：竖直大面片上的滚动细雨条纹，additive。
// EditMode 的中远景雨幕与运行时 RainyWeather 的近景粒子共存。
// 雨痕用加法混合，逐层亮度与雾衰减控制可见度。
Shader "Group9/BV/RainSheet"
{
    Properties
    {
        _BaseColor("条纹色(铅灰白)", Color) = (.62,.68,.74,1)
        _Intensity("亮度系数", Range(0,2)) = .5
        _Speed("下落速度(uv/秒)", Float) = .55
        _Density("条纹密度", Range(4,240)) = 26
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" }
        Pass
        {
            Name "RainSheet"
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Intensity, _Speed, _Density;
            CBUFFER_END

            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float fog:TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input):SV_Target
            {
                float2 uv = input.uv;
                float column = floor(uv.x * _Density);
                float inCol = frac(uv.x * _Density);
                float thin = saturate(1 - abs(inCol - .5) * 7);
                float rnd = frac(sin(column * 78.233) * 43758.5453);
                float lengthVariation = frac(sin((column + 13.0) * 39.346) * 24634.6345);
                float y = uv.y + _Time.y * _Speed;
                float phase = frac(y * lerp(4.5, 8.5, rnd) + rnd);
                float streak = saturate(1 - abs(phase - .5) * lerp(2.6, 6.1, lengthVariation));
                streak *= streak;
                float edgeFade = smoothstep(0, .05, uv.x) * (1 - smoothstep(.95, 1, uv.x));
                half a = thin * streak * edgeFade * _Intensity * lerp(.5, 1, rnd);
                a *= saturate(input.fog + .15);
                half3 col = _BaseColor.rgb * a;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
