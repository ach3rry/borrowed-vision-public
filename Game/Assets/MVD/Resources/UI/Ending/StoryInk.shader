Shader "BorrowedVision/StoryInk"
{
 Properties {
    [PerRendererData] _MainTex ("UI", 2D) = "white" {}
    _Plate0 ("Landscape", 2D) = "black" {}
    _Plate1 ("Middle", 2D) = "black" {}
    _Plate2 ("Near", 2D) = "black" {}
    _Border ("Inner border px", Range(0,12)) = 2
    _BorderColor ("Inner border colour", Color) = (0.455,0.357,0.251,0.85)
    _Window ("Window size", Vector) = (1920,1080,0,0)
 }
 SubShader {
 Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
 Blend SrcAlpha OneMinusSrcAlpha
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma target 3.0
 #include "UnityCG.cginc"
 float4 _Frame0,_Frame1,_Frame2,_Motion,_Window;
 float _Shot,_Border;
 half4 _BorderColor;
 struct v2f {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR;};
 v2f vert(appdata_full v) {
    v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy; o.color=v.color;
    float2 nearUV=o.uv*_Frame2.xy+_Frame2.zw;
    float2 focus=_Shot<.5 ? float2(.22,.38) : float2(.30,.48);
    float influence=1-smoothstep(.01,.14,length((nearUV-focus)*float2(1.6,1)));
    if (_Shot<.5 || _Shot>1.5)
        o.pos.y+=o.pos.w*.0024*influence*sin(_Motion.x*1.47+nearUV.x*4);
    return o;
 }
 sampler2D _Plate0,_Plate1,_Plate2;
 float hash(float2 p) {
    float3 q=frac(p.xyx*float3(.1031,.103,.0973));
    q+=dot(q,q.yzx+33.33); return frac((q.x+q.y)*q.z);
 }
 float wash(float2 p) {
    float2 i=floor(p), f=frac(p); f=f*f*(3-2*f);
    return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
 }
 half3 ApplyBorder(half3 c, float2 uv, float2 window) {
    float e = min(min(uv.x, 1 - uv.x) * window.x, min(uv.y, 1 - uv.y) * window.y);
    float border = 1 - smoothstep(_Border, _Border + 1.4, e);
    c = lerp(c, _BorderColor.rgb, border * _BorderColor.a);
    return c;
 }
 half4 frag(v2f i):SV_Target {
    float2 uv=i.uv;
    float s=_Motion.x;
    float2 a=uv*_Frame0.xy+_Frame0.zw, b=uv*_Frame1.xy+_Frame1.zw, c=uv*_Frame2.xy+_Frame2.zw;
    float fog=wash(uv*float2(5,9)+float2(-s*.051,s*.018));
    float brush=wash(uv*float2(13,64)+fog)*.13+wash(uv*float2(31,270))*.05+hash(floor(uv*float2(1892,744)))*.027;
    if (_Shot<.5) {
        float scarf=1-smoothstep(.02,.09,length((c-float2(.186,.50))*float2(1.4,1)));
        c.y+=scarf*.004*sin(3*s+42*c.x);
    } else if (_Shot<1.5) {
        b.x+=.0025*(fog-.5)*smoothstep(.5,.78,b.y);
    }
    half4 sky=tex2D(_Plate0,a), mid=tex2D(_Plate1,b), nearInk=tex2D(_Plate2,c);
    half3 col=lerp(sky.rgb,mid.rgb,mid.a);
    col=lerp(col,nearInk.rgb,nearInk.a);
    col=ApplyBorder(col,uv,_Window.xy);
    float start=_Shot<.5?length((uv-float2(.38,.48))*float2(.85,.66)):(_Shot<1.5?1-uv.y:uv.x);
    float endField=_Shot<1.5?uv.x:1-uv.y;
    float reveal=smoothstep(-.11,.06,_Motion.z*1.4-start-brush);
    float fade=smoothstep(-.09,.05,_Motion.w*1.35-endField-brush);
    if (_Shot>1.5) fade=smoothstep(0,.87,_Motion.w);
    return half4(col,i.color.a*reveal*fade);
 }
 ENDCG
 }
 }
}
