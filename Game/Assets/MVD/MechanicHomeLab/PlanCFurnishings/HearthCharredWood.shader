Shader "MVD/Hearth Charred Wood"
{
    Properties
    {
        _BaseMap("Scan color", 2D) = "white" {}
        _BumpMap("Scan normal", 2D) = "bump" {}
        _Mask("Crevices R, AO G, Smoothness A", 2D) = "black" {}
        _Heat("Temperature", Float) = .55
        _Seed("Piece seed", Float) = 0
        _Ash("Ash coverage", Range(0,1)) = .3
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../ProceduralFire/Shaders/FuelHeatCore.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            CBUFFER_START(UnityPerMaterial)
            float _Heat, _Seed, _Ash;
            CBUFFER_END
            struct Attributes { float4 p:POSITION; float3 n:NORMAL; float4 t:TANGENT; float2 uv:TEXCOORD0; };
            struct Varyings { float4 p:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1; float4 t:TEXCOORD2; float2 uv:TEXCOORD3; };
            Varyings Vert(Attributes i)
            {
                Varyings o; o.w=TransformObjectToWorld(i.p.xyz); o.p=TransformWorldToHClip(o.w);
                o.n=TransformObjectToWorldNormal(i.n); o.t=float4(TransformObjectToWorldDir(i.t.xyz),i.t.w*GetOddNegativeScale()); o.uv=i.uv;
                return o;
            }
            float Hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float Grain(float2 p)
            {
                float2 i=floor(p), f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
            }
            half4 Frag(Varyings i):SV_Target
            {
                half4 scan=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                half4 mask=SAMPLE_TEXTURE2D(_Mask,sampler_Mask,i.uv);
                float cooling=Grain(i.uv*13+float2(_Time.y*.19,_Seed))*.65+Grain(i.uv*31+float2(_Seed,-_Time.y*.46))*.35;
                float warm=smoothstep(.34,.82,cooling*.66+_Heat*.34);
                float cracks=smoothstep(.056,.46,mask.r)*lerp(.48,1,Grain(i.uv*22+_Seed));
                float ash=smoothstep(.31,.75,Grain(i.uv*36+_Seed)+(1-mask.g)*.28)*_Ash*(1-warm*.48);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=lerp(scan.rgb*float3(.62,.55,.50)+float3(.012,.010,.009),
                    float3(.19,.17,.15),ash);
                surface.normalTS=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),.78);
                surface.smoothness=mask.a*.42; surface.occlusion=mask.g; surface.alpha=1;
                float3 emberColor=lerp(float3(.58,.026,.002),float3(2.35,.29,.023),smoothstep(.38,.92,warm));
                surface.emission=emberColor*cracks*warm*(1-ash)*FuelHeatStrength(_Heat);
                InputData input=(InputData)0;
                input.positionWS=i.w; input.positionCS=i.p; input.normalWS=NormalizeNormalPerPixel(TransformTangentToWorld(surface.normalTS,half3x3(i.t.xyz,cross(i.n,i.t.xyz)*i.t.w,i.n)));
                input.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.w); input.shadowCoord=TransformWorldToShadowCoord(i.w);
                input.bakedGI=SampleSH(input.normalWS); input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.p); input.shadowMask=half4(1,1,1,1);
                return UniversalFragmentPBR(input,surface);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
