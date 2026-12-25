#ifndef MVD_FUEL_HEAT_CORE_INCLUDED
#define MVD_FUEL_HEAT_CORE_INCLUDED
// Optional Shader Graph custom function. Feed existing physically based surface and data masks; no animated texture.
// HLSL helper for hand-written surface shaders: heat^2 so a cold fuel never glows at all.
float FuelHeatStrength(float Heat) { return saturate(Heat) * saturate(Heat); }
void FuelHeatCore_float(float CrackMask, float AshMask, float Heat, float Seed, float TimeValue, out float3 Emission)
{
 float h=saturate(Heat);
 float f=.86+.09*sin(TimeValue*4.3+Seed*19.1)+.05*sin(TimeValue*8.7+Seed*3.7);
 float3 color=lerp(float3(.48,.018,.001),float3(2.35,.29,.023),smoothstep(.25,.95,h));
 Emission=color*saturate(CrackMask)*(1-saturate(AshMask))*h*h*f;
}
#endif
