using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    static partial class ChurchStep12Layout
    {
        const string BrassMaps = "Assets/Art/Props/PolyHaven/brass_candleholders/textures/brass_candleholders_01_";

        [MenuItem("Tools/Group 9/P1/Refresh Church Interior")]
        public static void RefreshInterior()
        {
            var church = PrefabUtility.LoadPrefabContents(P1ChurchNave.PrefabPath);
            try
            {
                FitInterior(church.transform);
                if (!PrefabUtility.SaveAsPrefabAsset(church, P1ChurchNave.PrefabPath))
                    throw new IOException(P1ChurchNave.PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(church); }
            AssetDatabase.SaveAssets();
            Debug.Log("CHURCH_INTERIOR_SAVED");
        }

        static Material Finish(string key, string color, float gloss, Texture texture = null, float metal = 0)
        {
            var path = Kit + "Nave" + key + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            if (!ColorUtility.TryParseHtmlString(color, out var tint)) throw new ArgumentException(color);
            mat.SetColor("_BaseColor", tint);
            mat.SetTexture("_BaseMap", texture);
            mat.SetFloat("_Smoothness", gloss);
            mat.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D BrassTexture(string suffix, TextureImporterType type)
        {
            string path = BrassMaps + suffix + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != type || importer.sRGBTexture)
            {
                importer.textureType = type;
                importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }
            return Need<Texture2D>(path);
        }

        static Dictionary<string,Material> Finishes()
        {
            var chased = Finish("ChasedBrass","#F4D6A9",.66f,Need<Texture2D>(BrassMaps+"diff_1k.png"),.74f);
            chased.SetTexture("_BumpMap", BrassTexture("nor_gl_1k",TextureImporterType.NormalMap));
            chased.SetTexture("_MetallicGlossMap", BrassTexture("MetallicGloss",TextureImporterType.Default));
            chased.EnableKeyword("_NORMALMAP");
            chased.EnableKeyword("_METALLICSPECGLOSSMAP");
            var wood = Need<Material>("Assets/Art/Props/RoomKit/Tavern/TavernOak.mat");
            var ivory = Need<Texture2D>(Kit+"VeinedIvory.jpg");
            var dove = Need<Texture2D>(Kit+"DoveMarble.jpg");
            var finishes = new Dictionary<string,Material>
            {
                ["Ivory"]=Finish("Ivory","#F1E9DA",.36f,ivory),
                ["Slate"]=Finish("Slate","#887E70",.37f,dove),
                ["Stone"]=Finish("Stone","#E4DDCF",.27f,dove),
                ["Paving"]=Finish("Paving","#C9BFB5",.4f,ivory),
                ["Oak"]=Finish("Oak","#FFDFBF",.38f,wood.mainTexture),
                ["ShadowOak"]=Finish("ShadowOak","#967158",.25f,wood.mainTexture),
                ["Brass"]=Finish("Brass","#CF9C50",.42f,null,.56f),
                ["Braid"]=Finish("Braid","#CC9E56",.26f,null,.24f),
                ["Cobalt"]=Finish("Cobalt","#344D73",.56f),
                ["Garnet"]=Finish("Garnet","#873D39",.52f),
                ["Honey"]=Finish("Honey","#C58A50",.55f),
                ["Damask"]=Finish("Damask","#762637",.16f),
                ["ChasedBrass"]=chased,
                ["Wax"]=Finish("Wax","#F7DCAC",.33f),
                ["Wick"]=Finish("Wick","#342119",.08f)
            };
            foreach (var key in new[]{"Oak","ShadowOak"})
            {
                var mat = finishes[key];
                mat.SetTexture("_BumpMap", wood.GetTexture("_BumpMap"));
                mat.SetFloat("_BumpScale",.45f);
                mat.EnableKeyword("_NORMALMAP");
            }
            finishes["Paving"].mainTextureScale = new Vector2(7,9);
            finishes["Stone"].mainTextureScale = new Vector2(2,3);
            foreach (var key in new[]{"Braid","Damask","Cobalt","Garnet","Honey"})
                finishes[key].SetFloat("_Cull",0f);
            foreach (var key in new[]{"Cobalt","Garnet","Honey"})
            {
                var glass=finishes[key];
                glass.EnableKeyword("_EMISSION");
                glass.SetColor("_EmissionColor",glass.GetColor("_BaseColor").linear*.48f);
                glass.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
            }
            return finishes;
        }

        static void FitInterior(Transform church)
        {
            var finishes = Finishes();
            var area = church.Find(DressingName);
            var architecture = church.Find(ArchitectureName);
            var dressed = ChurchMaterial("Stone_DressedEdges");
            var masonry = Need<Material>("Assets/Art/Environment/EnvKit/Materials/Env_Stone_OldMasonry.mat");
            foreach (var r in architecture.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name is "Floor nave" or "Floor raised chancel and inner room") r.sharedMaterial = finishes["Paving"];
                else if (r.name is "Pier masonry" or "Pier plinth" || r.name.StartsWith("Floor chancel"))
                    r.sharedMaterial = finishes["Ivory"];
                else if (r.name != "Foundation")
                    r.sharedMaterials = r.sharedMaterials.Select(m => m==dressed ? finishes["Ivory"] :
                        m==masonry ? finishes["Stone"] : m).ToArray();
            }
            foreach (var r in church.Find("Statue").GetComponentsInChildren<MeshRenderer>())
                if (r.name.StartsWith("Statue pedestal")) r.sharedMaterial = finishes["Ivory"];
            // 全身天使由 CarveStatue 自己按包围盒落到柱础上；半身像的旧二次摆正只对胸像生效。
            var bustHolder = church.Find("Statue/Marble bust");
            if (bustHolder != null)
            {
                var bust = bustHolder.GetChild(0);
                bust.localRotation = Quaternion.Euler(-90,180,0);
                bust.localScale = Vector3.one;
                bust.localPosition = Vector3.zero;
                var bustRenderer = bust.GetComponentInChildren<MeshRenderer>();
                bust.localScale = Vector3.one * (.85f / bustRenderer.bounds.size.y);
                var b = bustRenderer.bounds;
                bust.position += bust.parent.position + Vector3.up * .90f - new Vector3(b.center.x,b.min.y,b.center.z);
                PrefabUtility.RecordPrefabInstancePropertyModifications(bust);
            }

            Transform Piece(Transform parent,string name,string model,Vector3 at,Vector3 size,bool solid=false)
            {
                var source = Need<GameObject>(Kit+model+".fbx");
                var original = source.GetComponentsInChildren<MeshRenderer>().Single();
                var mesh = original.GetComponent<MeshFilter>().sharedMesh;
                var bounds = mesh.bounds;
                if (bounds.size.y <= 0 || bounds.size.z <= 0 || bounds.size.x <= 0)
                    throw new InvalidDataException(model);
                var holder = Node(parent,name,at);
                if (model is "ChancelTable" or "NaveBench") holder.localRotation=Quaternion.Euler(0,180,0);
                var child = Node(holder,model,Vector3.zero);
                child.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                child.gameObject.AddComponent<MeshRenderer>().sharedMaterials =
                    original.sharedMaterials.Select(m=>finishes[m.name]).ToArray();
                child.localScale = new Vector3(size.x/bounds.size.x,size.y/bounds.size.y,size.z/bounds.size.z);
                child.localPosition = -Vector3.Scale(new Vector3(bounds.center.x,bounds.min.y,bounds.center.z),child.localScale);
                if (solid)
                {
                    var c=holder.gameObject.AddComponent<BoxCollider>();
                    c.size=size;
                    c.center=Vector3.up*size.y*.5f;
                }
                return holder;
            }

            foreach (var part in area.Cast<Transform>().Where(t=>t.name.StartsWith("Pew_") ||
                t.name.StartsWith("Prayer ") || t.name is "Folded kneeler" or "Chancel ensemble").ToArray()) Delete(part);
            foreach (int side in new[]{-1,1})
                for (int i=0;i<8;i++)
                    Piece(area,"Pew_"+(side<0?"L_":"R_")+(i+1).ToString("00"),"NaveBench",
                        new(side*1.975f,0f,5.65f+i*1.34f),new(2.05f,1.02f,.62f),true);
            Piece(area,"Prayer bench","NaveBench",new(-1.65f,Platform,InnerWallZ + 3.02f),new(1.76f,1.02f,.62f),true);
            AlignInnerRoom(church);
            DressSanctuary(area);
            var group=Node(area,"Chancel ensemble",Vector3.zero);
            foreach (var t in church.Cast<Transform>().Where(t=>t.name.StartsWith("Altar_") || t.name.StartsWith("Candle_")).ToArray())
                Delete(t);
            foreach (var old in church.GetComponentsInChildren<Transform>(true)
                         .Where(t=>t.name is "Cross_H" or "Cross_V").ToArray())
                Delete(old);
            Piece(group,"Carved altar","ChancelTable",new(0,Platform,18.52f),new(2.4f,.97f,.97f),true);
            Piece(group,"Altar cross","ChancelCross",new(0,1.19f,18.87f),new(.40f,.70f,.11f));
            Piece(group,"Stone tracery","ChancelRose",new(0,4.54f,19.86f),new(3.85f,3.85f,.24f));
            Piece(group,"Aisle border","NaveInlay",new(0,.001f,8.955f),new(1.89f,.016f,16.78f));
            ChurchSpot(group,"Rose grazing light",new(-1.85f,7.6f,17.55f),new(0,6.2f,19.95f),"#E5D5BA",5.6f,76,5.4f);
            ChurchSpot(group,"Altar relief light",new(-1.4f,3.4f,16.4f),new(0,1.0f,18.3f),"#FFD4A4",5f,64,6f);
            area.Find("West high-window light").GetComponent<Light>().intensity=21f;
            area.Find("East high-window light").GetComponent<Light>().intensity=19f;
            foreach (var light in area.GetComponentsInChildren<Light>())
                if (light.name.StartsWith("Nave bounced light")) light.intensity=4.2f;

            foreach(var t in area.Cast<Transform>().Where(t=>t.name is "Votive wick" or "Inner votive wax"
                or "Low brass candle foot" or "Chandelier candle pan" or "Chandelier wax").ToArray()) Delete(t);
            var flames=church.GetComponentsInChildren<Group9.MVD.ProceduralFire.ProceduralFireController>(true);
            foreach (var fire in flames)
            {
                string id=fire.name;
                if (!id.StartsWith("Church candle fire ") && id!="Inner votive fire" && id!="Chandelier flame") continue;
                var tip=church.InverseTransformPoint(fire.transform.position);
                bool altar=id.StartsWith("Church candle fire ") && tip.z>18f;
                bool floor=id.StartsWith("Church candle fire ") && !altar;
                float bottom=altar?1.21f:floor?0f:id=="Chandelier flame"?6.5f:Platform;
                float support=altar?.4f:floor?1.12f:id=="Chandelier flame"?.064f:.079f;
                float width=altar?.194f:floor?.28f:.117f;
                var foot=new Vector3(tip.x,bottom,tip.z);
                Piece(group,"Turned brass","ChancelCandlestick",foot,new(width,support,width));
                float diameter=floor?.072f:altar?.061f:.049f;
                var candle=Piece(group,"Beeswax","DippedTaper",foot+Vector3.up*support,
                    new(diameter,tip.y-bottom-support,diameter));
                if (altar||floor)
                    candle.GetChild(0).name=floor?"Candle_Wax":tip.x<0?"Candle_-1":"Candle_1";
                DressWax(candle,tip);
                var wick=fire.transform.Find("Wick");
                if (wick) Delete(wick);
            }
        }

        static Material waxGlow;
        static Material WaxGlow()
        {
            if (waxGlow) return waxGlow;
            string path=Kit+"NaveWaxGlow.mat";
            waxGlow=AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!waxGlow)
            {
                var shader=Need<Shader>("Assets/MVD/Shaders/CandleWaxGlow.shader");
                waxGlow=new Material(shader){name="NaveWaxGlow"};
                AssetDatabase.CreateAsset(waxGlow,path);
            }
            waxGlow.SetColor("_GlowColor",new Color(1f,.59f,.25f,1f));
            waxGlow.SetFloat("_GlowHeight",.32f);
            waxGlow.SetFloat("_GlowStart",.205f);
            waxGlow.SetFloat("_GlowIntensity",.34f);
            EditorUtility.SetDirty(waxGlow);
            return waxGlow;
        }

        /// <summary>每根蜡烛做轻微色差、转动蜡泪朝向，并加一层靠火苗的暖透光壳。</summary>
        static void DressWax(Transform candle, Vector3 tip)
        {
            var model=candle.GetChild(0);
            var renderer=model.GetComponent<MeshRenderer>();
            if (!renderer) return;
            float seed=Mathf.Repeat(tip.x*13.7f+tip.z*7.31f,1f);
            var block=new MaterialPropertyBlock();
            block.SetColor("_BaseColor",Color.Lerp(new Color(.93f,.81f,.63f),new Color(1f,.90f,.72f),seed));
            block.SetFloat("_Smoothness",.28f+.08f*seed);
            renderer.SetPropertyBlock(block);
            model.localRotation=Quaternion.Euler(0f,seed*360f,0f);
            var glow=new GameObject("Wax glow");
            glow.transform.SetParent(candle,false);
            glow.transform.localPosition=model.localPosition;
            glow.transform.localRotation=model.localRotation;
            glow.transform.localScale=model.localScale;
            glow.AddComponent<MeshFilter>().sharedMesh=model.GetComponent<MeshFilter>().sharedMesh;
            var glowRenderer=glow.AddComponent<MeshRenderer>();
            glowRenderer.sharedMaterial=WaxGlow();
            glowRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            glowRenderer.receiveShadows=false;
        }

    }
}
