Shader "Group9/Rainy/Sky"
{
    Properties
    {
        _ZenithColor("Zenith", Color) = (.16,.21,.25,1)
        _HorizonColor("Horizon", Color) = (.38,.44,.46,1)
        _CloudColor("Cloud body", Color) = (.25,.30,.33,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Background" "Queue"="Background" "PreviewType"="Skybox" }
        Pass
        {
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _ZenithColor, _HorizonColor, _CloudColor;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 direction:TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS=TransformObjectToHClip(input.positionOS.xyz);
                output.direction=input.positionOS.xyz;
                return output;
            }
            float Hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float Noise(float2 p)
            {
                float2 cell=floor(p), f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(Hash(cell),Hash(cell+float2(1,0)),f.x),
                    lerp(Hash(cell+float2(0,1)),Hash(cell+1),f.x),f.y);
            }
            half4 Frag(Varyings input):SV_Target
            {
                float3 direction=normalize(input.direction);
                float height=saturate(direction.y);
                float2 p=direction.xz/(.35+abs(direction.y))*.8+_Time.y*float2(.0015,.0004);
                float cloud=Noise(p*2)*.55+Noise(p*4.1)*.30+Noise(p*8.3)*.15;
                half3 sky=lerp(_HorizonColor.rgb,_ZenithColor.rgb,pow(height,.6));
                sky=lerp(sky,_CloudColor.rgb,smoothstep(.25,.8,cloud)*smoothstep(0,.25,height)*.6);
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
