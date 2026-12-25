// R17b 视差假室内（interior mapping）：每扇窗后假想一个房间盒，逐像素射线求交画出
// 后墙/侧墙/地板/天花与家具剪影。三档烛金配给：0 黑店（反光玻璃）/ 1 微光 / 2 烛金亮。
// tier 由世界坐标静态 hash 决定（同窗恒定不闪）；亮档带烛光呼吸，HDR 色值供 bloom 取食。
Shader "Group9/BV/InteriorMap"
{
    Properties
    {
        _GlassTint("玻璃基色(煤黑)", Color) = (.078,.086,.10,1)
        _WarmColor("烛金亮档色", Color) = (.85,.64,.25,1)
        _DimColor("微光档色(冷灰)", Color) = (.23,.25,.28,1)
        _LitRatio("亮窗比例", Range(0,1)) = .3
        _InteriorDepth("房间净深(米)", Float) = 2.4
        _ForcedTier("强制档位(-1=auto)", Float) = -1
        _Flicker("烛光呼吸幅度", Range(0,.3)) = .07
        // —— v2 中读书架行（R17d 设计稿 §二：8m 街对面可读的行带节奏；0=旧家具剪影）——
        _ShelfRows("书架行数(0=旧家具)", Float) = 0
        _SpineJitter("书脊高差/进出错动", Range(0,1)) = .3
        _SpineLean("斜倚书比例", Range(0,.3)) = .08
        _SpineWidth("书脊宽(米)", Float) = .034
        _SpineColor0("书脊色 1", Color) = (.14,.16,.19,1)
        _SpineColor1("书脊色 2", Color) = (.27,.28,.29,1)
        _SpineColor2("书脊色 3", Color) = (.39,.29,.21,1)
        _SpineColor3("书脊色 4", Color) = (.20,.23,.25,1)
        [HideInInspector] _SeedOffset("种子偏移", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "InteriorWindow"
            Tags { "LightMode"="UniversalForward" }
            Cull Off          // 双面：玻璃件统一不旋转、背面照渲，房间恒画在 local +Z 墙内
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _GlassTint, _WarmColor, _DimColor;
            half _LitRatio, _InteriorDepth, _ForcedTier, _Flicker, _SeedOffset;
            half _ShelfRows, _SpineJitter, _SpineLean, _SpineWidth;
            half4 _SpineColor0, _SpineColor1, _SpineColor2, _SpineColor3;
            CBUFFER_END

            struct Attributes { float4 positionOS:POSITION; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; float3 objPos:TEXCOORD1; float fog:TEXCOORD2; };

            float Hash12(float2 p)
            {
                p = frac(p*float2(443.897,441.423));
                p += dot(p,p.yx+19.19);
                return frac(p.x*p.y);
            }
            // 稳定 0..1 噪声（家具边沿软化用）
            float BoxMask(float2 uv, float2 c, float2 h, float soft)
            {
                float2 d = abs(uv-c)-h;
                return saturate(1-max(d.x,d.y)/soft);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.objPos = input.positionOS.xyz;             // Box local ∈ [-.5,.5]
                output.world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input):SV_Target
            {
                // —— 房间盒几何（local space：x 横 y 竖 z 深，街面朝 +z）——
                float3 worldScale = float3(length(unity_ObjectToWorld._m00_m10_m20),
                                            length(unity_ObjectToWorld._m01_m11_m21),
                                            length(unity_ObjectToWorld._m02_m12_m22));
                float halfW = .5, halfH = .5;
                float depth = saturate(_InteriorDepth / max(worldScale.x, .3));  // 深度换算进 local 比例
                float3 ro = input.objPos;
                float3 viewW = GetWorldSpaceNormalizeViewDir(input.world);
                float3 rd = normalize(mul((float3x3)unity_WorldToObject, viewW));
                rd.z = abs(rd.z) + 1e-4;                           // 视线只进屋（+z 墙内）
                // 与六面盒求交，取最近命中面
                float tBack   = (depth - ro.z)/rd.z;
                float tSideL  = rd.x < -1e-5 ? (-halfW - ro.x)/rd.x : 1e9;
                float tSideR  = rd.x >  1e-5 ? ( halfW - ro.x)/rd.x : 1e9;
                float tFloor  = rd.y < -1e-5 ? (-halfH - ro.y)/rd.y : 1e9;
                float tCeil   = rd.y >  1e-5 ? ( halfH - ro.y)/rd.y : 1e9;
                float t = min(min(tBack, min(tSideL, tSideR)), min(tFloor, tCeil));
                float3 hit = ro + rd*max(t, 0);
            float3 nW = normalize(mul((float3x3)unity_ObjectToWorld, float3(0,0,-1)));
            float fres = pow(1-saturate(abs(dot(nW, viewW))), 3);   // R17f 前置：tier0 暗窗也要吃 fresnel

                // —— 窗身份 hash：同窗恒定（取窗中心世界坐标量化）——
                float3 wc = unity_ObjectToWorld._m03_m13_m23;      // 物体原点=窗中心
                float seed = Hash12(floor(wc.xz*8.53) + floor(wc.y*3.17).xx + _SeedOffset);
                float variant = frac(seed*7.31);
                int tier = _ForcedTier >= 0 ? (int)_ForcedTier
                         : (seed < _LitRatio ? 2 : (seed < _LitRatio+.32 ? 1 : 0));

                // —— 房间内容（全部程序化，零贴图）——
                half3 wallPaper = lerp(half3(.42,.36,.27), half3(.30,.26,.22), variant);  // 羊皮纸→褐纸墙
                if (variant > .72) wallPaper = half3(.20,.24,.20);                        // 深绿漆墙
                half3 col = wallPaper;
                float2 uv;
                if (t == tBack)
                {
                    uv = float2(hit.x+halfW, hit.y+halfH);           // 后墙 0..1
                    if (_ShelfRows > .5)
                    {
                        // —— v2 中读书架行（R17d）：行带 + 行底搁板暗条 + 米制书脊列 ——
                        // 高差/进出错动(_SpineJitter)、斜倚书(_SpineLean 顶边侧倾)、缺位 12%（有人抽走一本）、
                        // 孤本烛金（>3.5 行的密架偶现一册——书店身份件）。8m 外读"有节律的行"而非噪声。
                        float rowF = uv.y * _ShelfRows;
                        float row = floor(rowF);
                        float fy = frac(rowF);
                        float metersX = uv.x * worldScale.x;                  // 后墙 u → 世界米（书脊宽恒定物理尺寸）
                        float colW = max(_SpineWidth, .012);
                        float colId = floor(metersX / colW);
                        float cx = frac(metersX / colW);
                        float2 hc = float2(colId, row * 7.31 + seed * 13.7);  // seed=窗身份 → 同窗恒定
                        float h1 = Hash12(hc), h2 = Hash12(hc + 17.17), h3 = Hash12(hc + 41.3);
                        float lean = h3 < _SpineLean ? (1 - fy) * .30 * (h1 < .5 ? 1 : -1) : 0;
                        float xc = cx + lean;                                  // 斜倚：顶边侧移的书脊平行四边形
                        float bookH = 1 - _SpineJitter * .32 * h2;             // 行内高差
                        float body = step(abs(xc - .5), .5) * step(fy, bookH)
                                  * step(.06, fy) * step(.12, h1);
                        half3 spineCol = h1 < .5 ? (h1 < .25 ? _SpineColor0.rgb : _SpineColor1.rgb)
                                                : (h1 < .75 ? _SpineColor2.rgb : _SpineColor3.rgb);
                        if (h2 > .965 && _ShelfRows > 3.5) spineCol = _WarmColor.rgb * 1.6;
                        float board = smoothstep(.06, .085, fy);               // 行底搁板（板厚投影暗带）
                        col = lerp(half3(.16,.12,.08), col, board);
                        col = lerp(col, spineCol * (.52 + .28 * body), body * .92);
                        col *= .8 + .2*uv.y;                                   // 顶光渐变（行带也吃）
                    }
                    else
                    {
                        // 家具剪影：矮柜（底）+ 挂画/镜（中）+ 侧门（随机左右）
                        col = lerp(col, half3(.10,.07,.05), BoxMask(uv, float2(.28+.3*variant,.14), float2(.16,.11), .05)*.85);
                        col = lerp(col, half3(.55,.48,.36)*.35, BoxMask(uv, float2(.62-.2*variant,.62), float2(.07,.09), .04));
                        col = lerp(col, wallPaper*.55, BoxMask(uv, float2(variant>.5?.06:.94,.45), float2(.045,.22), .05));
                        col *= .8 + .2*uv.y;                             // 顶光渐变
                    }
                }
                else if (t == tFloor)
                {
                    uv = float2(hit.x+halfW, hit.z/depth);
                    col = half3(.13,.09,.06) * (.55+.45*(1-uv.y));  // 深木地板，近窗处被街光点亮
                    col += half3(.05,.035,.02)*BoxMask(uv, float2(.5,.55), float2(.3,.2), .3); // 地毯
                }
                else if (t == tCeil)
                    col = wallPaper*.45;
                else
                    col = wallPaper*.7;                              // 侧墙（受光弱）

                // —— 档位配色 + 烛光呼吸（静 tier 不闪，亮度缓动）——
                float breath = 1 + _Flicker*sin(_Time.y*(2.2+variant*2.7)+seed*6.2832);
                if (tier == 2)
                {
                    // 烛金：吊灯光斑（天花板中前一块）+ 整房暖化 + HDR 供 bloom
                    // R17e：光斑半宽 .34→.22（大光斑吞家具剪影=「发光贴纸」感主因）；
                    //       逐窗亮度差 1.05–1.9（variant 驱动，亮窗不再全同档）
                    float lampGlow = BoxMask(float2(hit.x+halfW, hit.z/depth), float2(.5,.35), float2(.22,.20), .30);
                    col = lerp(col, _WarmColor.rgb*2.6*breath, .55+.4*lampGlow);
                    col *= half3(1.0,.82,.55)*(1.05 + .85*variant);
                }
                else if (tier == 1)
                {
                    col *= _DimColor.rgb*2.0;                        // 微光：留着住户未归的底火
                    col += _GlassTint.rgb*.4;
                }
                else
                {
                    col = lerp(_GlassTint.rgb*1.4, half3(.26,.30,.36), fres);   // R17f：暗玻璃读数+掠射映天光，不再纯黑洞                         // 黑店：只剩玻璃
                }

                // —— 玻璃面属性：微 fresnel 冷反光叠在房间之上（雨天街面映窗）——
                half3 glass = lerp(_GlassTint.rgb, half3(.30,.34,.40), fres*(tier==0?.9:.3));
                col = lerp(col, glass, tier==0 ? .6 : .22);

                half4 outCol = half4(col, 1);
                outCol.rgb = MixFog(outCol.rgb, input.fog);
                return outCol;
            }
            ENDHLSL
        }
    }
}
