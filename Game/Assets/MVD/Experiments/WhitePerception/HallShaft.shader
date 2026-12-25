Shader "Group9/Perception/HallShaft"
{
    Properties
    {
        _Tint ("光色", Color) = (0.82, 0.87, 1, 1)
        _Intensity ("散射亮度", Range(0, 0.4)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half side = smoothstep(0, 0.77, 1 - abs(2 * input.uv.x - 1));
                half lengthFade = smoothstep(0, .13, input.uv.y) * (1 - smoothstep(.40, 1, input.uv.y));
                return half4(_Tint.rgb * (side * side * lengthFade * _Intensity), 0);
            }
            ENDHLSL
        }
    }
}
