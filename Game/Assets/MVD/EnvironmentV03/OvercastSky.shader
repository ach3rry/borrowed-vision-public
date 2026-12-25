Shader "Group9/OvercastSky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                float h = saturate(d.y * 1.7);
                float cloud = sin(d.x * 11 + d.z * 6) * sin(d.z * 15 - d.x * 5) * .018;
                half3 horizon = half3(.70, .75, .75);
                half3 zenith = half3(.39, .49, .56);
                half3 sky = lerp(horizon, zenith, pow(h, .55)) + cloud * saturate(d.y * 5);
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
