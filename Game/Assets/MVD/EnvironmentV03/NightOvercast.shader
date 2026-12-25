Shader "Group9/NightOvercast"
{
    Properties
    {
        _SkyExposure ("Sky exposure", Float) = 1
        _SkyDesaturation ("Sky desaturation", Range(0, 1)) = 0
    }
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
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _SkyExposure;
                float _SkyDesaturation;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.direction = positionOS.xyz;
                return output;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + float3(.17, .23, .41));
                p *= 17;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                float4 a = float4(Hash(i), Hash(i + float3(1,0,0)),
                                  Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)));
                float4 b = float4(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)),
                                  Hash(i + float3(0,1,1)), Hash(i + 1));
                float4 c = lerp(a, b, f.z);
                return lerp(lerp(c.x, c.y, f.x), lerp(c.z, c.w, f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                float height = saturate(d.y * 2.35);
                float3 p = (d + float3(_Time.y * .001, 0, 0)) * float3(7, 19, 7);
                float cloud = .64 * Noise(p) + .26 * Noise(p * 1.91) + .10 * Noise(p * 3.79);
                float ceiling = smoothstep(.36, .68, cloud) * smoothstep(.025, .19, height);
                half3 horizon = SRGBToLinear(half3(78, 88, 99) / 255.0);
                half3 zenith = SRGBToLinear(half3(37, 46, 58) / 255.0);
                half3 gap = lerp(horizon, zenith, smoothstep(0, 1, height));
                half gray = dot(gap, half3(.2126, .7152, .0722));
                return half4(lerp(gap, gray.xxx, _SkyDesaturation) * _SkyExposure * lerp(1, .48, ceiling), 1);
            }
            ENDHLSL
        }
    }
}
