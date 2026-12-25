#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>正式图里的维修手稿必须能打开阅读；抽屉内容不能两份完全一样。</summary>
    public sealed class ResidenceInteractionTests
    {
        string previousSave;

        [TearDown]
        public void Cleanup()
        {
            if (previousSave == null) return;
            AlphaProgressFile.Delete();
            AlphaProgressFile.Path = previousSave;
            previousSave = null;
            AlphaPuzzleRuntime.ResetSession();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator HookAndWallInTown()
        {
            previousSave=AlphaProgressFile.Path;
            AlphaProgressFile.Path=System.IO.Path.Combine(Application.dataPath,"../Logs","wall-"+System.Guid.NewGuid().ToString("N")+".json");
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            var flow=Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return AlphaMainlineTests.SettleStory(flow.Story,"day1");
            flow.Game.SetMode(GameplayMode.Explore);
            yield return new WaitForSecondsRealtime(.5f);
            var home=flow.Phone.GetComponentInParent<RepairmanResidence>().transform;
            foreach(string window in new[]{"WN1","WW1","WS1"})
            {
                var frame=home.Find("Building/"+window+"/"+window+"_Frame").GetComponent<MeshFilter>();
                var path=UnityEditor.AssetDatabase.GetAssetPath(frame.sharedMesh);
                Assert.AreEqual("Assets/MVD/MechanicHomeLab/Meshes/WindowFrames/"+window+"_Frame.asset",path);
            }
            foreach(string side in new[]{"W","E"})
            {
                var hall=GameObject.Find("ArtOverrides/P0_BasementBar").transform;
                var wall=hall.Find("StairWall"+side).GetComponent<Renderer>().bounds;
                float Edge(Bounds b)=>side=="W"?b.max.x:b.min.x;
                foreach(string part in new[]{"CeilingSide"+side,side=="W"?"WallS_L":"WallS_R"})
                {
                    float inset=Edge(wall)-Edge(hall.Find(part).GetComponent<Renderer>().bounds);
                    Assert.AreEqual(side=="W"?.02f:-.02f,inset,.001f,part);
                }
                var slab=GameObject.Find("ArtOverrides/LayoutB/Ground_S"+side).GetComponent<Renderer>().bounds;
                Assert.Greater(Mathf.Abs(Edge(slab)-Edge(wall)),.001f);
            }
            var badge=flow.Phone.Wheel.Find("Printed centre card").GetComponent<MeshRenderer>();
            Assert.AreEqual("MVD/Nazar Enamel",badge.sharedMaterial.shader.name);
            Assert.IsTrue(badge.sharedMaterial.shader.isSupported);
            var apron=System.Array.Find(home.GetComponentsInChildren<MeshRenderer>(),r=>r.name=="Hanging work apron");
            Assert.AreEqual(1,apron.sharedMaterials.Length);
            Assert.IsNotNull(apron.sharedMaterial.GetTexture("_DetailNormalMap"));
            var bounds=apron.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.That(bounds.size.y,Is.InRange(.78f,.88f));
            Assert.That(bounds.max.y+apron.transform.localPosition.y,Is.InRange(1.635f,1.66f));
            var clue=flow.PhoneClues[1];
            var mark=clue.EngravingAnchor;
            var mesh=mark.parent.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(1,mesh.subMeshCount);
            Assert.That(mesh.bounds.size.x,Is.InRange(.75f,.78f));
            var chimney=home.Find("Building/Shell/Chimney solid").GetComponent<BoxCollider>();
            Physics.SyncTransforms();
            foreach(float sign in new[]{-1f,1f})
            {
                var origin=home.TransformPoint(5.65f,1.65f,6.15f+sign*.6f);
                Assert.IsTrue(chimney.Raycast(new Ray(origin,-home.forward*sign),out var hit,.5f));
                Assert.AreEqual(.25f,hit.distance,.005f);
            }
            Assert.AreEqual("MVD/Incision",mark.parent.GetComponent<Renderer>().sharedMaterial.shader.name);
            var view=flow.Player.View;
            var eye=mark.position-mark.forward*.55f;
            view.transform.SetPositionAndRotation(eye,mark.rotation);
            Physics.SyncTransforms();
            var use=flow.Player.GetComponent<PlayerInteractor>();
            Assert.IsTrue(use.Scan());
            Assert.AreEqual("查看墙面",use.Target.Prompt);
            Assert.IsTrue(use.TryInteract());
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsTrue(clue.Reading);
            foreach(var side in new[]{-1f,1f})
            {
                var p=view.WorldToViewportPoint(mark.TransformPoint(side*mesh.bounds.extents.x,0,0));
                Assert.That(p.x,Is.InRange(.01f,.99f));
                Assert.Greater(p.z,view.nearClipPlane);
            }
            flow.Input.Pop();
            Assert.IsFalse(clue.Reading);
            var directory=flow.PhoneClues[3];
            foreach(var detail in new[]{flow.PhoneClues[0],directory.ExtraClue})
            {
                yield return new WaitForSecondsRealtime(.25f);
                var anchor=detail.EngravingAnchor;
                var surface=anchor.parent.GetComponent<MeshFilter>().sharedMesh;
                var incision=surface.GetSubMesh(1).bounds;
                bool book=detail==directory.ExtraClue;
                Assert.That(incision.size.x,Is.GreaterThan(book ? .11f : .20f));
                if(book) Assert.IsNotNull(anchor.parent.GetComponent<Renderer>().sharedMaterial.GetTexture("_DetailNormalMap"));
                var aim=book ? anchor.parent.TransformPoint(0,.037f,0) : anchor.position;
                var start=aim-anchor.forward*.55f-anchor.up*.22f;
                float fov=view.fieldOfView;
                view.transform.SetPositionAndRotation(start,Quaternion.LookRotation(aim-start,anchor.up));
                Physics.SyncTransforms();
                Assert.IsTrue(use.TryInteract(),detail.Caption);
                yield return new WaitForSecondsRealtime(.4f);
                Assert.IsTrue(detail.Reading,detail.Caption);
                foreach(float side in new[]{-1f,1f})
                {
                    var p=view.WorldToViewportPoint(anchor.TransformPoint(side*incision.extents.x,0,0));
                    Assert.Greater(p.z,view.nearClipPlane);
                    Assert.That(p.x,Is.InRange(.01f,.99f));
                }
                if(book)
                {
                    Assert.IsFalse(directory.Reading);
                    foreach(float x in new[]{-1f,1f})
                    foreach(float y in new[]{-1f,1f})
                    {
                        var edge=anchor.parent.TransformPoint(surface.bounds.extents.x*x,surface.bounds.extents.y*y,0);
                        var pixel=view.WorldToViewportPoint(edge);
                        Assert.That(pixel.x,Is.InRange(.06f,.94f));
                        Assert.That(pixel.y,Is.InRange(.16f,.94f));
                    }
                    var pose=new Pose(view.transform.position,view.transform.rotation);
                    Assert.AreEqual(fov,view.fieldOfView,.01f);
                    detail.OpenDirectory();
                    Assert.IsFalse(detail.Reading);
                    Assert.IsTrue(directory.Reading);
                    yield return new WaitForSecondsRealtime(.5f);
                    Assert.AreEqual(fov,view.fieldOfView,.01f);
                    Assert.Less(Vector3.Distance(view.transform.position,pose.position),.001f);
                    Assert.Less(Quaternion.Angle(view.transform.rotation,pose.rotation),.05f);
                    var reading=GameObject.Find("Read "+directory.Caption).transform;
                    Assert.IsNull(reading.Find("Page"));
                    var spread=(RectTransform)reading.Find("Bookcloth");
                    var half=surface.bounds.extents;
                    half.z=0;
                    Vector2 lo=view.WorldToViewportPoint(anchor.parent.TransformPoint(-half));
                    Vector2 hi=view.WorldToViewportPoint(anchor.parent.TransformPoint(half));
                    Assert.Less(Vector2.Distance(lo,spread.anchorMin),.002f);
                    Assert.Less(Vector2.Distance(hi,spread.anchorMax),.002f);
                    Assert.AreEqual(1f,spread.GetComponent<CanvasGroup>().alpha,.01f);
                    Assert.AreEqual(1,flow.Inventory.OfCategory(ItemCategory.PhoneBook).Count);
                }
                flow.Input.Pop();
                Assert.Less(Vector3.Distance(view.transform.position,start),.001f);
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TextilesInFormalTown()
        {
            previousSave=AlphaProgressFile.Path;
            AlphaProgressFile.Path=System.IO.Path.Combine(Application.dataPath,"../Logs","textiles-"+System.Guid.NewGuid().ToString("N")+".json");
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            var flow=Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var home=flow.Phone.GetComponentInParent<RepairmanResidence>().transform;
            yield return AlphaMainlineTests.SettleStory(flow.Story,"day1");
            yield return new WaitForSecondsRealtime(flow.Story.FadeInSeconds*1.3f+.4f);
            Assert.Less(flow.Story.Dialogue.Hud.Fade,.01f);
            foreach(string name in new[]{"Entrance kilim","Hanging work apron","Draped hand towel"})
            {
                var parts=System.Array.FindAll(home.GetComponentsInChildren<MeshRenderer>(),r=>r.name==name);
                Assert.AreEqual(1,parts.Length,name);
                var r=parts[0];
                Assert.IsTrue(r.enabled);
                var fabric=r.sharedMaterials[name=="Entrance kilim" ? 1 : 0];
                Assert.IsNotNull(fabric.GetTexture("_BumpMap"),name);
                Assert.IsNull(r.GetComponent<Collider>());
            }
            var view=flow.Player.View;
            void Shot(string id, Vector3 eye, Vector3 aim)
            {
                view.transform.position=home.TransformPoint(eye);
                view.transform.LookAt(home.TransformPoint(aim));
                RotaryPhonePlayTests.Capture(view,"Fabric-"+id+".png");
            }
            Shot("Entry",new Vector3(3.01f,1.57f,6.31f),new Vector3(3.15f,.87f,8));
            Shot("Mat",new Vector3(2.87f,1.45f,7.14f),new Vector3(2.9f,0,7.66f));
            Shot("Threshold",new Vector3(2.87f,.58f,6.92f),new Vector3(2.9f,0,7.66f));
            Shot("Hooks",new Vector3(3.56f,1.56f,7.24f),new Vector3(3.76f,1.31f,8));
            Shot("Wash",new Vector3(4.23f,1.42f,2.48f),new Vector3(5.4f,.78f,2.41f));
            Shot("Towel",new Vector3(4.8f,.69f,2.4f),new Vector3(5.34f,.52f,2.23f));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator MaintenanceSheetOpensInFormalTown()
        {
            previousSave = AlphaProgressFile.Path;
            AlphaProgressFile.Path = System.IO.Path.Combine(Application.dataPath, "../Logs", "maintenance-" + System.Guid.NewGuid() + ".json");
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            yield return null;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsNotNull(flow);
            var home = Object.FindAnyObjectByType<RepairmanResidence>();
            Assert.IsNotNull(home, "Town 缺维修师住宅");
            var sheet = home.RepairDrawing;
            Assert.IsNotNull(sheet, "缺维修手稿");
            yield return AlphaMainlineTests.SettleStory(flow.Story,"day1");
            yield return new WaitForSecondsRealtime(flow.Story.FadeInSeconds * 1.3f + .2f);
            Assert.Less(flow.Story.Dialogue.Hud.Fade, .01f);
            Assert.AreEqual(GameplayMode.Explore,flow.Game.Mode);
            yield return null;
            var view = flow.Player.View;
            view.transform.position = sheet.transform.position + new Vector3(.28f, .72f, -.58f);
            view.transform.LookAt(sheet.transform);
            sheet.Interact();
            yield return null;
            Assert.IsTrue(sheet.Reading, "维修手稿按 E 后应打开阅读页");
            Assert.IsNotEmpty(sheet.Inscription);
            var document = GameObject.Find("Read " + sheet.Caption + "/Document").GetComponent<RectTransform>();
            var corners = new Vector3[4];
            document.GetWorldCorners(corners);
            var bottom = view.WorldToViewportPoint(corners[0]);
            Assert.Greater(view.WorldToViewportPoint(corners[1]).y - bottom.y, .4f);
            Assert.Greater(view.WorldToViewportPoint(corners[3]).x - bottom.x, .3f);
            RotaryPhonePlayTests.Capture(view, "Town-maintenance.png");
            flow.Input.Pop();
            Assert.IsFalse(sheet.Reading);
            Assert.AreEqual(GameplayMode.Explore, flow.Game.Mode);
        }

        [Test]
        public void WorkbenchDrawersDoNotShareIdenticalContents()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/MVD/MechanicHomeLab/Prefabs/RepairmanResidence.prefab");
            Assert.IsNotNull(prefab);
            var fixtures = prefab.GetComponentsInChildren<ResidenceFixture>(true);
            var drawers = System.Array.FindAll(fixtures, fixture => fixture.OpenPrompt == "拉开工作台抽屉" && fixture.Moving);
            Assert.That(drawers.Length, Is.GreaterThanOrEqualTo(2));
            for (int i = 0; i < drawers.Length; i++)
            for (int j = i + 1; j < drawers.Length; j++)
            {
                var a = Content(drawers[i]);
                var b = Content(drawers[j]);
                Assert.AreNotEqual(a, b, "两个抽屉的内容完全一样：" + a);
            }

            string Content(ResidenceFixture fixture)
            {
                var names = new System.Collections.Generic.List<string>();
                foreach (var child in fixture.Moving.GetComponentsInChildren<Transform>(true))
                    if (child != fixture.Moving && child.gameObject.activeSelf) names.Add(child.name);
                names.Sort(System.StringComparer.Ordinal);
                return string.Join(",", names);
            }
        }
    }
}
#endif
