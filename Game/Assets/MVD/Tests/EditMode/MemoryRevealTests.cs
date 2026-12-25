using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Tests
{
    /// <summary>#23 D/E/F：不加载正式场景，覆盖真实缓存、三视角显隐、冲突所有权与特殊材质保留；
    /// Shader 源码契约之外还用 ShaderUtil 编译新增 pass，避免把文本存在误当编译通过。</summary>
    public sealed class MemoryRevealTests
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        const string ShaderPath = "Assets/Art/RainyTown/Shaders/MemoryReveal.shader";
        static readonly PerspectiveId[] Ids = { PerspectiveId.Reality, PerspectiveId.StationMaster, PerspectiveId.Archivist };

        static T Field<T>(ImmersiveVision vision, string name) =>
            (T)typeof(ImmersiveVision).GetField(name, Hidden).GetValue(vision);
        static MethodInfo Method(string name) => typeof(ImmersiveVision).GetMethod(name, Hidden);

        static VisionProfile Profile(PerspectiveId id)
        {
            var profile = ScriptableObject.CreateInstance<VisionProfile>();
            profile.Id = id; profile.FogDensity = .01f; profile.FogColor = Color.gray; profile.SunColor = Color.white;
            return profile;
        }

        static ImmersiveVision CreateVision(out GameObject host, out PerspectiveManager manager)
        {
            host = new GameObject("MemoryRevealTestHost");
            var game = host.AddComponent<PrototypeGameManager>();
            manager = host.AddComponent<PerspectiveManager>(); game.Perspectives = manager;
            manager.Sun = host.AddComponent<Light>();   // ApplyInstant 只要求 Sun/Profiles，不需要 Player。
            var experience = host.AddComponent<ImmersiveExperience>(); experience.Game = game;
            var vision = host.AddComponent<ImmersiveVision>(); vision.Experience = experience;
            vision.Profiles = new[] { Profile(PerspectiveId.Reality), Profile(PerspectiveId.StationMaster), Profile(PerspectiveId.Archivist) };
            vision.Bindings = Array.Empty<VisionBinding>();
            vision.RevealShader = Shader.Find("Group9/Immersion/MemoryReveal");
            Assert.IsNotNull(vision.RevealShader);
            return vision;
        }

        static GameObject Root(string name, Transform parent)
        {
            var root = new GameObject(name); root.transform.SetParent(parent, false); return root;
        }

        static Material Lit(string name, List<Material> originals)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            originals.Add(material); return material;
        }

        static void Cleanup(GameObject host, List<Material> originals)
        {
            if (host != null)
            {
                var vision = host.GetComponent<ImmersiveVision>();
                if (vision != null)
                {
                    if (vision.Profiles != null)
                        foreach (var profile in vision.Profiles) if (profile != null) Object.DestroyImmediate(profile);
                    var owned = Field<List<Material>>(vision, "owned");
                    foreach (var material in owned) if (material != null) Object.DestroyImmediate(material);
                    owned.Clear(); // 避免 EditMode 下 OnDestroy 再调运行时 Destroy。
                }
                Object.DestroyImmediate(host);
            }
            foreach (var material in originals) if (material != null) Object.DestroyImmediate(material);
        }

        [Test]
        public void A_MultiSlotCache_PreservesSlots_DeduplicatesSameVisibility_AndWritesPerSlot()
        {
            GameObject host = null; var originals = new List<Material>();
            try
            {
                var vision = CreateVision(out host, out var manager);
                var unlit = Shader.Find("Universal Render Pipeline/Unlit");
                Assert.IsNotNull(unlit);
                // Shader 没有 HasProperty（那是 Material 的 API）——用临时 Material 代问。
                var unlitProbe = new Material(unlit); originals.Add(unlitProbe);
                Assert.IsTrue(unlitProbe.HasProperty("_BaseMap"), "非 Lit 对照也带 _BaseMap，不能只凭属性名转换");
                var bridge = Root("Bridge", host.transform);
                var nested = Root("NestedStationMemory", bridge.transform);
                manager.Bridge = bridge; manager.Alcove = Root("EmptyAlcove", host.transform); manager.Seal = Root("Seal", host.transform);
                // 父根与重复 Binding 都是 StationMaster：允许共享 Renderer，且不得重复克隆。
                vision.Bindings = new[]
                {
                    new VisionBinding { Target = nested, VisibleIn = PerspectiveId.StationMaster },
                    new VisionBinding { Target = nested, VisibleIn = PerspectiveId.StationMaster }
                };
                var supportedA = Lit("SupportedA", originals); supportedA.SetFloat("_Metallic", .73f);
                supportedA.SetColor("_BaseColor", new Color(.2f, .4f, .6f, 1f));
                var supportedB = Lit("SupportedB", originals);
                var nonLit = new Material(unlit) { name = "NonLitWithBaseMap" }; originals.Add(nonLit);
                var mixed = nested.AddComponent<MeshRenderer>();
                mixed.sharedMaterials = new[] { supportedA, null, nonLit, supportedB };
                var plain = manager.Seal.AddComponent<MeshRenderer>(); plain.sharedMaterial = nonLit;

                var cache = Method("Cache"); cache.Invoke(vision, null);
                var converted = mixed.sharedMaterials;
                Assert.AreEqual(4, converted.Length);
                Assert.AreSame(vision.RevealShader, converted[0].shader);
                Assert.IsNull(converted[1], "null 槽必须原样保留");
                Assert.AreSame(nonLit, converted[2], "非 URP Lit 即使带 _BaseMap 也必须保留");
                Assert.AreSame(vision.RevealShader, converted[3].shader);
                Assert.AreNotSame(converted[0], converted[3]);
                Assert.AreEqual(.73f, converted[0].GetFloat("_Metallic"), .0001f);
                Assert.AreEqual(supportedA.GetColor("_BaseColor"), converted[0].GetColor("_BaseColor"));
                Assert.AreSame(Shader.Find("Universal Render Pipeline/Lit"), supportedA.shader, "不得就地修改共享原材质");
                Assert.AreEqual(2, Field<List<Material>>(vision, "owned").Count, "同可见性嵌套与重复 Binding 不得重复克隆");
                cache.Invoke(vision, null);
                Assert.AreEqual(2, Field<List<Material>>(vision, "owned").Count);
                Assert.AreEqual(4, Field<Dictionary<GameObject, Renderer[]>>(vision, "renderers").Count);

                var supportedSentinel = new MaterialPropertyBlock(); supportedSentinel.SetFloat("_Sentinel", 23f);
                mixed.SetPropertyBlock(supportedSentinel, 0);
                var unsupportedSentinel = new MaterialPropertyBlock(); unsupportedSentinel.SetFloat("_Sentinel", 19f);
                mixed.SetPropertyBlock(unsupportedSentinel, 2);
                var appearance = Method("Appearance"); appearance.Invoke(vision, new object[] { bridge, .25f });
                Assert.IsTrue(mixed.enabled, "有转换槽时 alpha>.001 即保持 Renderer 可见");
                for (int slot = 0; slot < 4; slot++)
                {
                    var probe = new MaterialPropertyBlock(); mixed.GetPropertyBlock(probe, slot);
                    if (slot == 0 || slot == 3)
                        Assert.AreEqual(.25f, probe.GetFloat("_Reveal"), .0001f, "每个转换槽都要收到 _Reveal");
                    if (slot == 0) Assert.AreEqual(23f, probe.GetFloat("_Sentinel"), "转换槽已有逐槽块必须保留其他值");
                    if (slot == 2) Assert.AreEqual(19f, probe.GetFloat("_Sentinel"), "未转换槽的 PropertyBlock 不得被覆写");
                    if (slot == 1) Assert.IsTrue(probe.isEmpty, "null 槽不得写入 _Reveal");
                }
                appearance.Invoke(vision, new object[] { bridge, 0f }); Assert.IsFalse(mixed.enabled);
                appearance.Invoke(vision, new object[] { manager.Seal, .25f });
                Assert.IsFalse(plain.enabled, "无转换槽仍沿用 alpha>.5 的整显隐策略");
                appearance.Invoke(vision, new object[] { manager.Seal, .75f }); Assert.IsTrue(plain.enabled);
            }
            finally { Cleanup(host, originals); }
        }

        [Test]
        public void B_TransparentAlphaClipEmissionAndRendererBlock_ArePreserved()
        {
            GameObject host = null; var originals = new List<Material>();
            try
            {
                var vision = CreateVision(out host, out var manager);
                var specials = Root("SpecialMaterials", host.transform);
                manager.Bridge = specials; manager.Alcove = Root("RendererBlock", host.transform); manager.Seal = Root("EmptySeal", host.transform);
                var transparent = Lit("TransparentSurface", originals); transparent.SetFloat("_Surface", 1f);
                var alphaClip = Lit("AlphaClip", originals); alphaClip.SetFloat("_AlphaClip", 1f); alphaClip.EnableKeyword("_ALPHATEST_ON");
                var baseAlpha = Lit("TransparentBaseColor", originals); baseAlpha.SetColor("_BaseColor", new Color(1, 1, 1, .5f));
                var emissive = Lit("EffectiveEmission", originals); emissive.EnableKeyword("_EMISSION"); emissive.SetColor("_EmissionColor", Color.white);
                var valid = Lit("OpaqueControl", originals);
                var renderer = specials.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = new[] { transparent, alphaClip, baseAlpha, emissive, valid };
                var blockedA = Lit("RendererBlockA", originals); var blockedB = Lit("RendererBlockB", originals);
                var blocked = manager.Alcove.AddComponent<MeshRenderer>(); blocked.sharedMaterials = new[] { blockedA, blockedB };
                var existing = new MaterialPropertyBlock(); existing.SetFloat("_Existing", 37f); blocked.SetPropertyBlock(existing);

                Method("Cache").Invoke(vision, null);
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < 4; i++) Assert.AreSame(originals[i], slots[i], $"特殊材质槽 {i} 不得转成 Opaque MemoryReveal");
                Assert.AreSame(vision.RevealShader, slots[4].shader, "普通不透明 Lit 是对照组，仍应转换");
                Assert.AreSame(blockedA, blocked.sharedMaterials[0]);
                Assert.AreSame(blockedB, blocked.sharedMaterials[1]);
                var preserved = new MaterialPropertyBlock(); blocked.GetPropertyBlock(preserved);
                Assert.AreEqual(37f, preserved.GetFloat("_Existing"), "已有 Renderer 级块时整只保留且不清块");
                Assert.AreEqual(1, Field<List<Material>>(vision, "owned").Count, "只有普通对照槽允许克隆");
            }
            finally { Cleanup(host, originals); }
        }

        [Test]
        public void C_ConflictingNestedBindings_ThrowObjectAndBothRootNames_InEitherOrder()
        {
            for (int order = 0; order < 2; order++)
            {
                GameObject host = null; var originals = new List<Material>();
                try
                {
                    var vision = CreateVision(out host, out var manager);
                    manager.Bridge = Root("EmptyBridge", host.transform); manager.Alcove = Root("EmptyAlcove", host.transform); manager.Seal = Root("EmptySeal", host.transform);
                    var parent = Root("ParentRoot", host.transform); var child = Root("ChildRoot", parent.transform);
                    var sharedObject = Root("SharedRenderer", child.transform);
                    var shared = sharedObject.AddComponent<MeshRenderer>(); shared.sharedMaterial = Lit("SharedMaterial", originals);
                    sharedObject.AddComponent<BoxCollider>();
                    var bindings = new[]
                    {
                        new VisionBinding { Target = parent, VisibleIn = PerspectiveId.StationMaster },
                        new VisionBinding { Target = child, VisibleIn = PerspectiveId.Archivist }
                    };
                    if (order == 1) Array.Reverse(bindings);
                    vision.Bindings = bindings;
                    var exception = Assert.Throws<TargetInvocationException>(() => Method("Cache").Invoke(vision, null));
                    Assert.IsInstanceOf<InvalidOperationException>(exception.InnerException);
                    StringAssert.Contains("SharedRenderer", exception.InnerException.Message);
                    StringAssert.Contains("ChildRoot", exception.InnerException.Message);
                    StringAssert.Contains("ParentRoot", exception.InnerException.Message);
                    Assert.AreEqual(0, Field<List<Material>>(vision, "owned").Count, "冲突必须在任何材质转换前报出");
                    Assert.AreSame(originals[0], shared.sharedMaterial);
                }
                finally { Cleanup(host, originals); }
            }
        }

        [Test]
        public void D_ThreeViewApplyPhysicsAndInstant_AreBindingOrderIndependent()
        {
            GameObject host = null; var originals = new List<Material>();
            try
            {
                var vision = CreateVision(out host, out var manager);
                manager.Bridge = Root("EmptyBridge", host.transform); manager.Alcove = Root("EmptyAlcove", host.transform); manager.Seal = Root("EmptySeal", host.transform);
                var parent = Root("StationParent", host.transform); var child = Root("StationChild", parent.transform);
                vision.Bindings = new[]
                {
                    new VisionBinding { Target = parent, VisibleIn = PerspectiveId.StationMaster },
                    new VisionBinding { Target = child, VisibleIn = PerspectiveId.StationMaster }
                };
                var renderer = child.AddComponent<MeshRenderer>(); renderer.sharedMaterial = Lit("StationOpaque", originals);
                var collider = child.AddComponent<BoxCollider>(); collider.enabled = true;

                void AssertAllViews()
                {
                    foreach (var id in Ids)
                    {
                        bool visible = id == PerspectiveId.StationMaster;
                        vision.ApplyPhysics(id); Assert.AreEqual(visible, collider.enabled, $"ApplyPhysics {id} 受根顺序影响");
                        vision.ApplyInstant(id); Assert.AreEqual(visible, renderer.enabled, $"ApplyInstant {id} 受根顺序影响");
                        Assert.AreEqual(visible, collider.enabled, $"ApplyInstant 内 ApplyPhysics {id} 受根顺序影响");
                        var probe = new MaterialPropertyBlock(); renderer.GetPropertyBlock(probe, 0);
                        Assert.AreEqual(visible ? 1f : 0f, probe.GetFloat("_Reveal"), $"ApplyInstant {id} 的逐槽显隐错误");
                    }
                }
                AssertAllViews();
                Array.Reverse(vision.Bindings);
                AssertAllViews();
            }
            finally { Cleanup(host, originals); }
        }

        [Test]
        public void E_ShaderPassesCompile_AndUrpMetalOcclusionWorkflowIsSeparated()
        {
            // 本测试须由主会话在 Unity 中实际运行后才构成编译证据；本轮禁止启动 Unity，不预写通过结论。
            var source = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), ShaderPath));
            StringAssert.Contains("Name \"ShadowCaster\"", source);
            StringAssert.Contains("Tags {\"LightMode\"=\"ShadowCaster\"}", source);
            StringAssert.Contains("Name \"DepthOnly\"", source);
            StringAssert.Contains("Tags {\"LightMode\"=\"DepthOnly\"}", source);
            StringAssert.Contains("ApplyShadowBias(w,n,light)", source);
            StringAssert.Contains("return i.p.z;", source, "DepthOnly 遵循本机 URP 17.6 的深度返回约定");
            const string dither = "clip(_Reveal-InterleavedGradientNoise(i.p.xy,0)-.00001);";
            Assert.AreEqual(3, source.Split(new[] { dither }, StringSplitOptions.None).Length - 1,
                "Forward/ShadowCaster/DepthOnly 必须使用同一 dither 显隐判据");
            StringAssert.Contains("#pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP", source);
            StringAssert.Contains("#ifdef _METALLICSPECGLOSSMAP", source);
            StringAssert.Contains("surface.metallic=mask.r;", source, "有金属图时遵循 URP Lit：直接使用 mask.r");
            StringAssert.Contains("surface.metallic=_Metallic;", source, "无金属图时遵循 URP Lit：使用 _Metallic");
            Assert.IsFalse(source.Contains("mask.r*_Metallic"), "有图工作流不得再乘 _Metallic");
            StringAssert.Contains("_OcclusionMap(\"Ambient Occlusion (G)\",2D)=\"white\"{}", source);
            StringAssert.Contains("surface.smoothness=mask.a*_Smoothness;", source);
            StringAssert.Contains("surface.occlusion=occlusion;", source);
            Assert.IsFalse(source.Contains("surface.occlusion=mask.g;"), "mask.g 不得继续冒充 AO");

            var shader = Shader.Find("Group9/Immersion/MemoryReveal"); Assert.IsNotNull(shader);
            var material = new Material(shader);
            try
            {
                Assert.GreaterOrEqual(material.FindPass("ShadowCaster"), 0);
                Assert.GreaterOrEqual(material.FindPass("DepthOnly"), 0);
                for (int pass = 0; pass < material.passCount; pass++) ShaderUtil.CompilePass(material, pass, true);
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader), "Forward/ShadowCaster/DepthOnly 均须实际编译通过");
            }
            finally { Object.DestroyImmediate(material); }
        }
    }
}
