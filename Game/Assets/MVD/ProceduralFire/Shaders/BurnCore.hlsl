#ifndef MVD_BURN_CORE_INCLUDED
#define MVD_BURN_CORE_INCLUDED
// 表面传播燃烧的核心（OuroborosBurnLab 计划 5.2）：点亮区域、传播前沿、热量、闪烁、焦化五个量分开。
// 几何保持完整，不用 dissolve 裁面；Progress 与 Heat 独立，移开/冷却时原地熄灭。
void BurnCore_float(
    float4 Mask, float Progress, float Heat, float CharFade,
    float EdgeWidth, float TimeValue, float Intensity,
    float3 EmberColor, float3 HotColor,
    out float3 Emission, out float CharAmount, out float Front)
{
    float crack = saturate(Mask.r);
    float path = saturate(Mask.g);
    float n = saturate(Mask.b);
    float region = saturate(Mask.a);
    float w = max(EdgeWidth, 0.001);
    float h = saturate(Heat);

    // 噪声只扰动阈值，不破坏传播顺序。
    float d = Progress - path + (n - 0.5) * w * 0.6;
    float burned = smoothstep(0.0, w, d);
    float front = burned * (1.0 - smoothstep(w, 3.0 * w, d));
    float flicker = 0.85 + 0.10 * sin(TimeValue * 4.7 + n * 19.0)
                         + 0.05 * sin(TimeValue * 9.3 + path * 31.0);

    float3 color = EmberColor * burned * (0.35 + 0.40 * h)
                 + HotColor * (front * 1.7 + burned * 0.25) * h;
    Emission = color * crack * region * flicker * h * max(Intensity, 0.0);
    CharAmount = burned * region * saturate(CharFade);
    Front = front * region * h;
}
#endif
