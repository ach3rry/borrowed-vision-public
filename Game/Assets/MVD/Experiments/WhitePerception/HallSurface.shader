Shader "Group9/Perception/HallSurface"
{
    Properties
    {
        _BaseMap ("石面色图", 2D) = "white" {}
        [Normal] _BumpMap ("表面法线", 2D) = "bump" {}
        _BaseColor ("日常基色", Color) = (0.5, 0.5, 0.5, 1)
        _ChalkColor ("石膏基色", Color) = (0.85, 0.85, 0.85, 1)
        _SacredColor ("显现基色", Color) = (0.95, 0.93, 0.86, 1)
        _TextureWeight ("色图强度", Range(0, 1)) = 0.65
        _BumpStrength ("日常法线强度", Range(0, 1)) = 0.55
        _Smoothness ("日常光滑度", Range(0, 1)) = 0.22
        _Metallic ("日常金属度", Range(0, 1)) = 0
        _Role ("显隐 0 常驻 / 1 器械 / 2 显现", Float) = 0
        _Perception ("样板状态", Range(0, 2)) = 0
        _HallOrigin ("过渡起点", Vector) = (0, 0, 0, 1)
        _HallAxis ("过渡轴线与长度", Vector) = (0, 0, 1, 16)
        _Feather ("过渡柔度", Range(0.03, 0.2)) = 0.12
        [HideInInspector] _Cutoff ("Cutoff", Range(0, 1)) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _HallOrigin, _HallAxis;
                half4 _BaseColor, _ChalkColor, _SacredColor;
                half _BumpStrength, _TextureWeight, _Smoothness, _Metallic, _Role, _Perception, _Feather;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half4 fogAndVertexLight : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs basis = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = basis.normalWS;
                output.tangentWS = half4(basis.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogAndVertexLight = half4(ComputeFogFactor(position.positionCS.z),
                    VertexLighting(position.positionWS, basis.normalWS));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float relative = dot(input.positionWS - _HallOrigin.xyz, _HallAxis.xyz) / _HallAxis.w;
                float edge = lerp(.16, .84, saturate(relative));
                half chalk = smoothstep(edge - _Feather, edge + _Feather, _Perception);
                half sacred = smoothstep(edge - _Feather, edge + _Feather, _Perception - 1);
                if (_Role > .5)
                {
                    // 仅局部器物显隐。阈值固定在空间中，镜头移动时不会在屏幕上闪烁。
                    float threshold = frac(sin(dot(floor(input.positionWS * 90), float3(12.9898, 78.233, 37.719))) * 43758.5453);
                    half visibility = _Role > 1.5 ? sacred : 1 - sacred;
                    if (visibility < .999) clip(visibility - threshold - .001);
                }

                half3 mapRgb = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half stoneGrain = dot(mapRgb, half3(.2126, .7152, .0722));
                half3 everyday = _BaseColor.rgb * lerp(1, mapRgb, _TextureWeight);
                half3 plaster = _ChalkColor.rgb * lerp(.83, 1, stoneGrain);
                half3 revealed = _SacredColor.rgb * lerp(.93, 1, stoneGrain);

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv),
                    lerp(_BumpStrength, .08, chalk));
                half3 bitangent = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
                data.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS,
                    half3x3(input.tangentWS.xyz, bitangent, input.normalWS)));
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.fogCoord = input.fogAndVertexLight.x;
                data.vertexLighting = input.fogAndVertexLight.yzw;
                data.bakedGI = SampleSH(data.normalWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = lerp(lerp(everyday, plaster, chalk), revealed, sacred);
                surface.metallic = _Metallic * (1 - chalk);
                surface.smoothness = lerp(lerp(_Smoothness, .28, chalk), .36, sacred);
                surface.normalTS = normalTS;
                surface.occlusion = lerp(.83, 1, chalk);
                surface.alpha = 1;
                surface.emission = surface.albedo * (_Role > 1.5 ? .24 * sacred : .024 + .028 * sacred);
                half4 result = UniversalFragmentPBR(data, surface);
                result.rgb = MixFog(result.rgb, data.fogCoord);
                return result;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
