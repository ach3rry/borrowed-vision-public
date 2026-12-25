Shader "Group9/Rainy/Puddle"
{
    Properties
    {
        _BaseColor("Water tint", Color) = (.10,.14,.15,.5)
        _Smoothness("Smoothness", Range(0,1)) = .96
        _ReflectionTex("Shared planar reflection", 2D) = "black" {}
        _RippleStrength("Ripple distortion", Range(0,.025)) = .003
        _RingStrength("Raindrop ring scale", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" }
        Pass
        {
            Name "ShallowWater"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_ReflectionTex); SAMPLER(sampler_ReflectionTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _Smoothness, _RippleStrength, _RingStrength;
            float4x4 _WorldToReflectionClip;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; float2 uv:TEXCOORD1; float fog:TEXCOORD2; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                float2 p = input.world.xz;
                float t = _Time.y;
                float2 wave = float2(sin(p.x*7.3+p.y*5.1+t*1.7), cos(p.y*8.1-p.x*4.2-t*1.4));
                // 稀疏的同心波打破平面倒影，避免整片路面成为镜面。
                float2 cell = floor(p*1.3);
                float seed = frac(sin(dot(cell,float2(127.1,311.7)))*43758.5453);
                float phase = frac(t*.48+seed);
                float2 center = frac(p*1.3)-.5;
                float distanceToDrop = length(center);
                float ring = sin((distanceToDrop-phase*.7)*65)*exp(-abs(distanceToDrop-phase*.7)*32)*(1-phase);
                wave += normalize(center+float2(.001,.001))*ring*.5*_RingStrength;   // #22：无雨世界可关雨滴环，只留轻波动
                float3 normal = normalize(float3(wave.x*.025,1,wave.y*.025));
                float3 view = GetWorldSpaceNormalizeViewDir(input.world);
                float fresnel = .06+.68*pow(1-saturate(dot(normal,view)),4);
                float4 projected = mul(_WorldToReflectionClip,float4(input.world,1));
                float2 reflectedUV = ComputeNormalizedDeviceCoordinates(input.world,_WorldToReflectionClip);
                reflectedUV += wave*_RippleStrength;
                half3 reflection = SAMPLE_TEXTURE2D(_ReflectionTex,sampler_ReflectionTex,saturate(reflectedUV)).rgb;
                float valid = step(0,projected.w)*step(0,reflectedUV.x)*step(reflectedUV.x,1)*step(0,reflectedUV.y)*step(reflectedUV.y,1);
                half3 color = lerp(_BaseColor.rgb,reflection,fresnel*_Smoothness*valid);
                // 水洼由独立局部网格确定范围，边缘轻微淡出到湿石面。
                float edge = 1-smoothstep(.82,1,length((input.uv-.5)*2));
                float opacity = lerp(_BaseColor.a,.88,fresnel)*edge;
                return half4(MixFog(color,input.fog),opacity);
            }
            ENDHLSL
        }
    }
}
