using System;
using UnityEngine;

namespace Group9.MVD
{
    static class RepairmanPhoneClues
    {
        public static void Attach(RepairmanResidence home, RotaryPhone phone, RotaryPhoneClue[] clues)
        {
            if (clues.Length != 4) throw new InvalidOperationException("维修师住所需要四个电话谜题交互。");
            var basis = home.transform;
            var parts = basis.GetComponentsInChildren<Transform>(true);
            Transform Find(string name) => Array.Find(parts, part => part.name == name) ??
                throw new InvalidOperationException("电话线索缺少场景物件 " + name);
            var anchor = Find("Anchor_Phone");
            var wall = Find("Anchor_Clue_Scorpio");
            var pane = Find("WW1_LowerGlass").GetComponent<Renderer>();
            var flat = Quaternion.Euler(90,0,0);
            Bind(clues[0], basis, anchor.position + basis.TransformVector(.265f,-.0001f,-.02f),
                basis.rotation * flat, "Aries", "查看桌面", .25f,.112f);
            Bind(clues[1], wall, wall.position, wall.rotation, "Scorpio", "查看墙面", .82f,.30f);
            Bind(clues[2], pane.transform, pane.bounds.center + basis.TransformVector(.003f,.045f,.34f),
                basis.rotation * Quaternion.Euler(0,-90,0), "Libra", "查看窗玻璃", .46f,.18f);
            var phoneAt = phone.transform;
            var directory = clues[3];
            phoneAt.SetPositionAndRotation(anchor.position, anchor.rotation);
            var jack = Array.Find(phoneAt.GetComponentsInChildren<Transform>(true), part => part.name == "WallLineEnd");
            phone.Handset.ConnectWallLine(jack, Find("Anchor_WallSocket").position);

            DressDirectory(directory);
            directory.ResidenceDirectory = true;
            directory.Chart = BVUi.FigmaSprite("Read/Phonebook");
            directory.Pages = Array.Empty<Sprite>();
            directory.Inscription = string.Empty;
            foreach (var part in directory.GetComponentsInChildren<Transform>(true))
                if (part.name == "AquariusChart" || part.name == "RegisterRules" || part.name == "RegisterDirectory")
                    part.gameObject.SetActive(false);
            directory.WorldPages = Array.Empty<GameObject>();
            var cover = new GameObject("Aquarius inscription reader").AddComponent<RotaryPhoneClue>();
            cover.transform.SetParent(basis,false);
            cover.Id = "workshop.aquarius";
            Register(cover,directory.Hinge.Find("Pressed cover"),"查看封面",.195f,.074f,true);
            cover.Directory = directory;
            directory.ExtraClue = cover;
        }

        static void DressDirectory(RotaryPhoneClue directory)
        {
            var parts = directory.GetComponentsInChildren<MeshRenderer>(true);
            var finish = new MaterialPropertyBlock();
            foreach (var part in parts)
            {
                Color color;
                if (part.name == "GEO-DirectoryClothSpine") color = BVUi.Hex("#303B32");
                else if (part.name.StartsWith("GEO-DirectoryPageSignature", StringComparison.Ordinal))
                    color = BVUi.Hex("#9D8766");
                else continue;
                part.GetPropertyBlock(finish);
                finish.SetColor("_BaseColor", color);
                finish.SetFloat("_Smoothness", .16f);
                finish.SetFloat("_Metallic", 0f);
                if (part.name.StartsWith("GEO-DirectoryPageSignature", StringComparison.Ordinal))
                    finish.SetFloat("_BumpScale", .25f);
                part.SetPropertyBlock(finish);
            }
        }

        static void Bind(RotaryPhoneClue clue, Transform surface, Vector3 at, Quaternion orientation,
            string art, string caption, float scanWidth, float scanHeight)
        {
            foreach (var renderer in clue.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            foreach (var collider in clue.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            clue.Hinge = null;
            clue.Chart = null;
            var model = Resources.Load<GameObject>("Communications/"+art);
            if (!model) throw new InvalidOperationException("缺少刻印模型 "+art);
            var part = UnityEngine.Object.Instantiate(model,at,orientation).transform;
            part.SetParent(surface,true);
            Register(clue,part,caption,scanWidth,scanHeight,false,art == "Libra" ? .21f : .009f);
        }

        static void Register(RotaryPhoneClue clue, Transform part, string caption, float scanWidth, float scanHeight, bool cover, float offset = .003f)
        {
            clue.Caption = caption;
            clue.Inscription = string.Empty;
            clue.Pages = Array.Empty<Sprite>();
            clue.WorldPages = Array.Empty<GameObject>();
            clue.EngravingAnchor = part.Find("EngravingAnchor");
            clue.InspectionView = clue.EngravingAnchor.Find("InspectionView");
            var target = new GameObject(caption).AddComponent<InteractRelay>();
            target.transform.SetParent(clue.EngravingAnchor, false);
            target.transform.localPosition = Vector3.back * offset;
            target.gameObject.AddComponent<BoxCollider>().size = new Vector3(scanWidth, scanHeight, cover ? .006f : .016f);
            target.PromptText = caption;
            target.OnUse.AddListener(clue.Interact);
        }

    }
}
