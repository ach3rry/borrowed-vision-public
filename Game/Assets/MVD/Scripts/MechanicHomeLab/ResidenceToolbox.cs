using System;
using UnityEngine;

namespace Group9.MVD
{
    public sealed class ResidenceToolbox : MonoBehaviour
    {
        const string OpenEvent = "residence.toolbox.open";
        AlphaMainlineFlow flow;
        ItemDocumentData document;
        Transform box, lid;
        InteractRelay lidControl;
        BoxCollider pickup;
        Quaternion openPose, closedPose;
        bool open, collected;
        float blend;
        AlphaPuzzleState session;

        internal static void Attach(RepairmanResidence home, AlphaMainlineFlow flow)
        {
            var parts = home.GetComponentsInChildren<Transform>(true);
            var lid = Array.Find(parts, part => part.name == "metal_toolbox_lid");
            var originalPickup = home.GetComponentInChildren<LabPickup>(true);
            var document = Resources.Load<ItemDocumentData>("Puzzles/Doc_Toolbox");
            if (!lid || !originalPickup || !document)
                throw new InvalidOperationException("正式住宅缺少维修工具箱、注油壶或道具资料。");

            // 独立样板里的注油壶保留原交互；正式住宅只领取整箱维修工具。
            foreach (var hit in originalPickup.GetComponentsInChildren<Collider>(true)) hit.enabled = false;
            var interaction = home.gameObject.AddComponent<ResidenceToolbox>();
            interaction.flow = flow;
            interaction.document = document;
            interaction.box = lid.parent;
            interaction.lid = lid;
            interaction.openPose = lid.localRotation;
            interaction.closedPose = Quaternion.Euler(-90f, 0f, 0f);

            var mesh = lid.GetComponent<MeshFilter>().sharedMesh.bounds;
            var lidControl = new GameObject("Toolbox lid interaction").AddComponent<InteractRelay>();
            lidControl.transform.SetParent(lid, false);
            lidControl.OnUse.AddListener(interaction.ToggleLid);
            interaction.lidControl = lidControl;
            var lidHit = lidControl.gameObject.AddComponent<BoxCollider>();
            lidHit.center = mesh.center;
            // 模型节点带导入比例，按世界尺寸给箱盖四周各留 12 毫米。
            var scale = lid.lossyScale;
            lidHit.size = mesh.size + new Vector3(.024f / Mathf.Abs(scale.x),
                .024f / Mathf.Abs(scale.y), .024f / Mathf.Abs(scale.z));

            var tray = interaction.box.Find("metal_toolbox_tray");
            var traySurface = tray.GetComponent<Renderer>().bounds;
            var trayTop = traySurface.center + home.transform.up * (traySurface.extents.y - .033f);
            PutTool("combination_wrench", .16f, .003f);
            PutTool("flathead_screwdriver", .14f, .051f);
            var trigger = new GameObject("Toolbox pickup").AddComponent<InteractRelay>();
            trigger.transform.SetParent(interaction.box, false);
            trigger.transform.position = tray.GetComponent<Renderer>().bounds.center + home.transform.up * .045f;
            trigger.PromptText = "拾起维修工具";
            trigger.OnUse.AddListener(interaction.Collect);
            interaction.pickup = trigger.gameObject.AddComponent<BoxCollider>();
            interaction.pickup.size = new Vector3(.30f, .105f, .19f);

            var tutorial = home.gameObject.AddComponent<ResidenceTutorial>();
            tutorial.Initialize(home, flow, document.Id);
            interaction.Refresh();

            void PutTool(string name, float length, float offset)
            {
                var model = Array.Find(parts, part => part.name == name && part.GetComponent<MeshFilter>());
                if (!model) throw new InvalidOperationException("维修工具箱缺少现有工具模型：" + name);
                var copy = new GameObject(name + " in toolbox").transform;
                copy.SetParent(interaction.box, false);
                copy.localRotation = Quaternion.Inverse(home.transform.rotation) * model.rotation;
                var filter = copy.gameObject.AddComponent<MeshFilter>();
                filter.sharedMesh = model.GetComponent<MeshFilter>().sharedMesh;
                var renderer = copy.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = model.GetComponent<MeshRenderer>().sharedMaterials;
                var size = renderer.localBounds.size;
                var localSize = copy.localRotation * size;
                if (Mathf.Abs(localSize.z) > Mathf.Abs(localSize.x))
                    copy.localRotation = Quaternion.Euler(0f, 90f, 0f) * copy.localRotation;
                var bounds = renderer.bounds;
                copy.localScale *= length / Mathf.Max(bounds.size.x, bounds.size.z);
                bounds = renderer.bounds;
                var at = trayTop + interaction.box.forward * offset + home.transform.up * .003f;
                var bottom = bounds.center - home.transform.up * bounds.extents.y;
                copy.position += at - bottom;
            }
        }

        bool CanUse => flow.Game.Mode == GameplayMode.Explore && !flow.Input.InOverlay
            && !AlphaInputCoordinator.InputConsumedThisFrame && !collected && session != null;

        void Refresh()
        {
            session = AlphaPuzzleRuntime.Current;
            collected = session != null && session.HasRead(document.Id);
            open = session != null && session.HasEvent(OpenEvent);
            lidControl.PromptText = open ? "关闭工具箱" : "打开工具箱";
            blend = open ? 1f : 0f;
            ApplyPose();
            pickup.gameObject.SetActive(!collected);
            lidControl.gameObject.SetActive(!collected);
            foreach (Transform child in box)
                if (child.name.EndsWith(" in toolbox", StringComparison.Ordinal))
                    child.gameObject.SetActive(!collected);
        }

        void ApplyPose()
        {
            lid.localRotation = Quaternion.Slerp(closedPose, openPose, Mathf.SmoothStep(0f, 1f, blend));
            pickup.enabled = open && blend >= 1f;
        }

        void Update()
        {
            if (session != AlphaPuzzleRuntime.Current) Refresh();
            float target = open ? 1f : 0f;
            if (blend == target) return;
            blend = Mathf.MoveTowards(blend, target, Time.deltaTime / .46f);
            ApplyPose();
        }

        void ToggleLid()
        {
            if (!CanUse) return;
            open = !open;
            lidControl.PromptText = open ? "关闭工具箱" : "打开工具箱";
            if (!open) pickup.enabled = false;
            if (AlphaObserverMode.BlocksSave) return;
            if (open) session.AddEvent(OpenEvent);
            else session.Events.Remove(OpenEvent);
            if (!flow.Save()) flow.Game.Notify("工具箱状态未能自动保存。");
        }

        void Collect()
        {
            if (!CanUse || !pickup.enabled) return;
            if (AlphaObserverMode.BlocksSave)
            {
                flow.Game.Notify("自由漫游中不会拾取正式道具。");
                return;
            }
            flow.Inventory.Record(document);
            session.AddRead(document.Id);
            session.AddOwnedDocument(document.Id);
            session.Events.Remove(OpenEvent);
            Refresh();
            if (!flow.Save()) flow.Game.Notify("道具已获得，但自动保存失败。");
        }
    }
}
