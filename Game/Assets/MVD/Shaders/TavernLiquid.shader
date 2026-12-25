// 酒馆液面：琥珀色、主光高光、SH 环境、轻微动态波纹；不倒影，不透明，杯内体积保持。
Shader "MVD/Tavern Liquid"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.72, 0.42, 0.12, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.86
        _RippleStrength ("Ripple Strength", Range(0, 0.05)) = 0.012
        _RippleScale ("Ripple Scale", Float) = 26
        _Speed ("Ripple Speed", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Smoothness;
                float _RippleStrength;
                float _RippleScale;
                float _Speed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float height : TEXCOORD3;   // 0 杯底、1 液面：体积-高度色调
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                // 圆柱原始高度 2（y -1..1）；杯子只沿 Y 缩放，所以这个比例随液面高度拉伸，始终是 0..1。
                output.height = saturate(input.positionOS.y * .5 + .5);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                float2 rippleUV = input.uv * _RippleScale;
                float wave = sin(rippleUV.x * 1.7 + _Time.y * _Speed)
                           * sin(rippleUV.y * 2.1 + _Time.y * _Speed * .8) * _RippleStrength;
                normal = normalize(normal + float3(wave, 0, wave));

                float3 view = SafeNormalize(GetCameraPositionWS() - input.positionWS);
                Light mainLight = GetMainLight();
                float3 halfVector = SafeNormalize(mainLight.direction + view);
                float specular = pow(saturate(dot(normal, halfVector)), max(8.0, _Smoothness * 128.0)) * _Smoothness;
                half3 ambient = SampleSH(normal);
                // 体积-高度 LUT：杯底深、液面亮，模拟光穿过酒液。
                half3 body = lerp(_BaseColor.rgb * .55, _BaseColor.rgb * 1.08, saturate(input.height));
                half3 diffuse = body * (ambient + mainLight.color * saturate(dot(normal, mainLight.direction)) * .55);
                float fresnel = pow(1.0 - saturate(dot(normal, view)), 4.0);
                half3 color = diffuse + mainLight.color * specular * .7 + body * fresnel * .35;
                color = MixFog(color, ComputeFogFactor(input.positionCS.z));
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
