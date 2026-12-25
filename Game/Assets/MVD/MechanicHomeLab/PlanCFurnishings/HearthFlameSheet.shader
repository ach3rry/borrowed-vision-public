Shader "MVD/Hearth Flame Sheet"
{
    Properties
    {
        _BaseMap("Unity Flames temperature", 2D) = "black" {}
        _Heat("Heat", Range(0,1)) = .64
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-4" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float _Heat;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; half4 color:COLOR; float4 frames:TEXCOORD0; float mixAmount:TEXCOORD1; };
            struct Varyings { float4 positionCS:SV_POSITION; half4 color:COLOR; float4 frames:TEXCOORD0; float mixAmount:TEXCOORD1; float eyeDepth:TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.eyeDepth = -TransformWorldToView(world).z;
                o.color = v.color; o.frames = v.frames; o.mixAmount = v.mixAmount;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float a = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.frames.xy).r;
                float b = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.frames.zw).r;
                float temperature = lerp(a,b,saturate(i.mixAmount));
                // 图集里的温度已经包含火焰内部的层次；保留热区的亮度差。
                float incandescence = saturate(temperature * (.93 + .10 * _Heat));
                float3 red = float3(.29,.019,.002);
                float3 orange = float3(1.08,.19,.014);
                float3 gold = float3(1.62,.83,.15);
                float3 color = lerp(red,orange,smoothstep(.11,.55,incandescence));
                color = lerp(color,gold,smoothstep(.58,.96,incandescence));
                float opaqueDepth = LinearEyeDepth(SampleSceneDepth(i.positionCS.xy / _ScaledScreenParams.xy), _ZBufferParams);
                float soft = saturate((opaqueDepth-i.eyeDepth)/.036);
                float opacity = smoothstep(.055,.84,temperature)*i.color.a*soft;
                return half4(color*opacity*i.color.rgb, opacity);
            }
            ENDHLSL
        }
    }
}
