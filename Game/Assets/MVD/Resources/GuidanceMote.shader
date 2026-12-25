Shader "BorrowedVision/Guidance Mote"
{
    Properties
    {
        _Tint ("Light", Color) = (1,.85,.56,1)
        _Core ("Core", Float) = .26
        _Edge ("Edge", Float) = .16
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Core, _Edge;
            CBUFFER_END
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Output Vert(float3 pos:POSITION, float2 uv:TEXCOORD0)
            {
                Output o;
                o.pos = TransformObjectToHClip(pos);
                o.uv = uv * 2 - 1;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float r = length(i.uv);
                float centre = 1 - smoothstep(_Core * .5, _Core * 1.35, r);
                float halo = 1 - smoothstep(0, 1, r);
                return half4(_Tint.rgb * (1.15 + centre * 1.6), _Tint.a * saturate(centre + halo * _Edge * 2));
            }
            ENDHLSL
        }
    }
}
