Shader "Group9/FacadeDamp"
{
    Properties { _StainColor("Stain Color", Color) = (0.078, 0.086, 0.102, 0.68) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1   // 贴墙湿痕抬高深度，避免与墙面 z-fighting

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _StainColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                output.uv = input.uv;
                return output;
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 t = smoothstep(0, 1, frac(p));
                float2 offsets = float2(127.1, 311.7);
                float4 samples = frac(sin(dot(cell, offsets) + float4(0, offsets.x, offsets.y, 438.8)) * 43758.5453);
                return lerp(lerp(samples.x, samples.y, t.x), lerp(samples.z, samples.w, t.x), t.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float u = input.uv.x;
                float v = input.uv.y;
                float2 wall = float2(input.positionWS.x + input.positionWS.z * .27, input.positionWS.y);
                float stain = Noise(wall * float2(14, 5));
                float dampLine = lerp(.42, .86, Noise(wall * float2(4, .25)));
                float risingDamp = (1 - smoothstep(.13, dampLine, v)) * lerp(.36, 1, stain);
                float streak = 1 - smoothstep(.06, lerp(.19, .43, stain), abs(u - 2.49));
                streak *= smoothstep(0, .18, v) * (1 - smoothstep(.71, 1, v));
                half alpha = _StainColor.a * (u > 1.5 ? streak * .67 : risingDamp);
                return half4(MixFog(_StainColor.rgb, input.fog), alpha);
            }
            ENDHLSL
        }
    }
}
