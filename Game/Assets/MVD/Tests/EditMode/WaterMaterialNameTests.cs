using NUnit.Framework;

namespace Group9.MVD.Tests
{
    /// <summary>#22/#23：水面材质判定不再命中水坑（"rainwater" 含 "water" 的模糊匹配
    /// 曾把 Puddle_ShallowRainwater 的半透明覆写成不透明）。</summary>
    public sealed class WaterMaterialNameTests
    {
        [Test]
        public void IsWaterMaterial_ExcludesPuddles_KeepsRealWater()
        {
            Assert.IsFalse(Group9.MVD.Editor.P1AtmosphereSetup.IsWaterMaterial("Puddle_ShallowRainwater"),
                "水坑材质不得被大气针覆写（贴地镜片感成因之一）");
            Assert.IsFalse(Group9.MVD.Editor.P1AtmosphereSetup.IsWaterMaterial("puddle_small_01"));
            Assert.IsTrue(Group9.MVD.Editor.P1AtmosphereSetup.IsWaterMaterial("CanalWater"));
            Assert.IsTrue(Group9.MVD.Editor.P1AtmosphereSetup.IsWaterMaterial("P1_WetCanal"));
            Assert.IsTrue(Group9.MVD.Editor.P1AtmosphereSetup.IsWaterMaterial("river_water_dark"));
            Assert.IsFalse(Group9.MVD.Editor.P1AtmosphereSetup.IsWaterMaterial("Street_Slate"));
        }
    }
}
