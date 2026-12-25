// MPFB 的两眼共用一张图，透明角膜占右下角的蓝色小岛。
Shader "MVD/Character Eye"
{
    Properties
    {
        _IrisColor ("Iris", Color) = (0.32, 0.14, 0.06, 1)
        _ScleraColor ("Sclera", Color) = (0.78, 0.72, 0.65, 1)
        [MainTexture] _BaseMap ("Eye atlas", 2D) = "white" {}
        _RestForward ("Head forward", Vector) = (0, 0, 1, 0)
        _EyeForward ("Eye forward (world)", Vector) = (0, 0, 1, 0)
        _RightEyeForward ("Right eye forward (world)", Vector) = (0, 0, 1, 0)
        _EyeMidpoint ("Eye midpoint (world)", Vector) = (0, 0, 0, 0)
        _EyeAxis ("Eye separation axis (world)", Vector) = (1, 0, 0, 0)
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
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _IrisColor;
                float4 _ScleraColor;
                float4 _RestForward;
                float4 _EyeForward;
                float4 _RightEyeForward;
                float4 _EyeMidpoint;
                float4 _EyeAxis;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float side = step(0.0, dot(input.positionWS - _EyeMidpoint.xyz, _EyeAxis.xyz));
                float3 f = normalize(lerp(_EyeForward.xyz, _RightEyeForward.xyz, side));
                clip(max(.84 - input.uv.x, input.uv.y - .16));
                float3 delta = f - _RestForward.xyz;
                float3 up = SafeNormalize(cross(_RestForward.xyz, _EyeAxis.xyz));
                float2 uv = input.uv - .185 * float2(dot(delta, _EyeAxis.xyz), dot(delta, up));
                half3 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                float radius = min(distance(uv, float2(.292,.29)), distance(uv, float2(.706,.703)));
                half iris = 1 - smoothstep(.105, .120, radius);
                half pupilEdge = smoothstep(.043, .054, radius);
                half3 pigment = _IrisColor.rgb * (sqrt(texel.r) * 1.5 + .14) * pupilEdge;
                pigment *= (1 - .55 * smoothstep(.084, .107, radius));
                half3 albedo = lerp(texel * _ScleraColor.rgb, pigment + .006, iris);
                // Fake a soft upper-lid shadow: a bare eyeball sphere reads too wide and lifeless otherwise.
                float3 eyeUp = SafeNormalize(cross(_RestForward.xyz, _EyeAxis.xyz));
                float lid = smoothstep(.12, .66, dot(n, eyeUp));
                albedo *= 1.0 - .30 * lid;

                Light mainLight = GetMainLight();
                half3 ambient = SampleSH(n);
                half ndl = saturate(dot(n, mainLight.direction));
                half3 diffuse = ambient + mainLight.color * ndl * .65 + .14;
                float3 view = SafeNormalize(GetCameraPositionWS() - input.positionWS);
                float3 h = SafeNormalize(mainLight.direction + view);
                half3 reflection = mainLight.color * pow(saturate(dot(n, h)), 145.0) * .24;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light lamp = GetAdditionalLight(lightIndex, input.positionWS);
                        half3 incident = lamp.color * lamp.distanceAttenuation;
                        diffuse += incident * saturate(dot(n, lamp.direction)) * .21;
                        float3 halfVector = SafeNormalize(lamp.direction + view);
                        reflection += incident * pow(saturate(dot(n, halfVector)), 220.0) * .32;
                    LIGHT_LOOP_END
                #endif
                float3 reflected = reflect(-view, n);
                half sky = smoothstep(.1, .76, reflected.y);
                half wet = .018 + .15 * pow(1 - saturate(dot(view, n)), 4);
                half3 color = albedo * min(diffuse, 1.16) + min(reflection, .8)
                    + sky * wet * (1 - lid) * half3(.74, .84, 1);
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
