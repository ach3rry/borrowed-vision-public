Shader "MVD/Incision"
{
    Properties
    {
        _BaseMap("Surface",2D)="white"{}
        _BaseColor("Recess",Color)=(.2,.2,.2,1)
        _Lip("Exposed edge",Color)=(.6,.6,.6,1)
        _Depth("Depth in metres",Float)=.001
        _Grain("Grain per metre",Vector)=(900,900,0,0)
        _Metallic("Metallic",Range(0,1))=0
        _Smoothness("Edge polish",Range(0,1))=.25
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Lip;
            float4 _Grain;
            float _Depth, _Metallic, _Smoothness;
            CBUFFER_END
            struct Varyings {
                float4 positionCS:SV_POSITION;
                float3 positionOS:TEXCOORD0;
                float3 normalOS:TEXCOORD1;
                float2 uv:TEXCOORD2;
                float fog:TEXCOORD3;
            };
            Varyings Vert(float3 p:POSITION,float3 normal:NORMAL,float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.positionCS=TransformObjectToHClip(p);
                o.positionOS=p;
                o.normalOS=normal;
                o.uv=uv;
                o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 grain=i.positionOS.xy*_Grain.xy;
                float2 cell=floor(grain);
                float fleck=frac(52.982*frac(dot(cell,float2(.06711,.005837))))-.5;
                fleck*=saturate(1-length(fwidth(grain))*.42);
                float depth=saturate(i.positionOS.z/_Depth);
                half3 n=normalize(i.normalOS);
                half slope=dot(n.xy,half2(-.46,.89));
                half exposed=smoothstep(-.30,.36,slope+fleck*.13);
                half edge=(1-smoothstep(.04,.68,depth+fleck*.23))*exposed;
                half3 fibre=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                // 槽壁朝向和槽深共同控制背光面的遮蔽，槽底保留原材质的纹理。
                half cavity=lerp(lerp(.22,1,exposed),.56+.19*_Metallic,depth);
                SurfaceData s=(SurfaceData)0;
                s.albedo=lerp(_BaseColor.rgb,_Lip.rgb,edge)*lerp(.67,1.15,fibre)*(1+fleck*_Grain.z)*cavity;
                s.metallic=_Metallic;
                s.smoothness=_Smoothness*lerp(.15,1,edge);
                s.occlusion=cavity;
                s.normalTS=half3(0,0,1);
                s.alpha=1;
                InputData d=(InputData)0;
                d.positionWS=TransformObjectToWorld(i.positionOS);
                d.normalWS=TransformObjectToWorldNormal(n);
                d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(d.positionWS);
                d.shadowCoord=TransformWorldToShadowCoord(d.positionWS);
                d.bakedGI=SampleSH(d.normalWS);
                d.shadowMask=half4(1,1,1,1);
                d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
                d.vertexLighting=VertexLighting(d.positionWS,d.normalWS);
                half4 c=UniversalFragmentPBR(d,s);
                return half4(MixFog(c.rgb,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
