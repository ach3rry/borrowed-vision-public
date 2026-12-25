Shader "MVD/Residence Glass"
{
    Properties {
        _Tint("Glass tint",Color)=(.48,.57,.62,.085)
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            CBUFFER_END
            struct Varyings { float4 clip : SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; };
            Varyings Vert(float3 p:POSITION, float3 n:NORMAL)
            {
                Varyings o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half3 v=GetWorldSpaceNormalizeViewDir(i.world);
                half3 n=normalize(i.normal);
                half edge=1-saturate(dot(v,n));
                half f=.04h+.96h*edge*edge*edge*edge*edge;
                half3 env=GlossyEnvironmentReflection(reflect(-v,n),i.world,.24h,1,GetNormalizedScreenSpaceUV(i.clip));
                return half4(lerp(_Tint.rgb,min(env,1.25h),.5h+.48h*f),_Tint.a+f*.55h);
            }
            ENDHLSL
        }
    }
}
