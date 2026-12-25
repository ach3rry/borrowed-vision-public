using System;
using UnityEngine;

namespace Group9.MVD
{
    public sealed class ResidenceFixture : MonoBehaviour, IInteractable
    {
        public string OpenPrompt = "打开";
        public string ClosePrompt = "合上";
        public Transform Moving;
        public Vector3 LocalOffset;
        public float Yaw;
        public Light Lamp;
        public bool Open { get; private set; }
        public string Prompt => Open ? ClosePrompt : OpenPrompt;
        public event Action<bool> Changed;

        Vector3 closedPosition;
        Quaternion closedRotation;
        float movement;
        FirstPersonController player;
        Collider[] movingColliders;
        readonly Collider[] overlap = new Collider[24];

        void Awake()
        {
            if (Moving) Moving.GetLocalPositionAndRotation(out closedPosition, out closedRotation);
            Open = Lamp && Lamp.enabled;
            if (Moving) movingColliders = Moving.GetComponentsInChildren<Collider>();
            player = FindAnyObjectByType<FirstPersonController>();
        }

        public void Interact()
        {
            bool next = !Open;
            float target = next ? 1f : 0f;
            if (BlockedAlong(movement, target))
            {
                player.Game?.Notify("先退开一点。");
                return;
            }
            Open = next;
            if (Lamp) Lamp.enabled = Open;
            Changed?.Invoke(Open);
        }

        public void Restore(bool open)
        {
            Open = open;
            if (Lamp) Lamp.enabled = open;
            movement = open ? 1f : 0f;
            if (Moving) Place(movement);
        }

        void Update()
        {
            if (!Moving) return;
            float target = Open ? 1 : 0;
            if (target == movement) return;
            float next = Mathf.MoveTowards(movement, target, Time.deltaTime * 3.75f);
            if (BlockedAlong(movement, next)) return;
            movement = next;
            Place(movement);
        }

        void Place(float amount)
        {
            Pose(amount, out var position, out var rotation);
            Moving.SetLocalPositionAndRotation(position, rotation);
        }

        void Pose(float amount, out Vector3 position, out Quaternion rotation)
        {
            float blend = Mathf.SmoothStep(0, 1, amount);
            position = closedPosition + LocalOffset * blend;
            rotation = closedRotation * Quaternion.AngleAxis(Yaw * blend, Vector3.up);
        }

        bool BlockedAlong(float from, float to)
        {
            if (!Moving || !player || !player.Body || !player.Body.enabled || movingColliders.Length == 0) return false;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(to - from) * 24f));
            var parent = Moving.parent;
            var currentInverse = Moving.worldToLocalMatrix;
            for (int step = 1; step <= steps; step++)
            {
                Pose(Mathf.Lerp(from, to, (float)step / steps), out var position, out var rotation);
                var future = (parent ? parent.localToWorldMatrix : Matrix4x4.identity) *
                             Matrix4x4.TRS(position, rotation, Moving.localScale);
                foreach (var part in movingColliders)
                {
                    if (!part.enabled || part.isTrigger) continue;
                    Bounds local;
                    if (part is BoxCollider box) local = new Bounds(box.center, box.size);
                    else if (part is MeshCollider mesh && mesh.sharedMesh) local = mesh.sharedMesh.bounds;
                    else continue;
                    var shape = future * currentInverse * part.transform.localToWorldMatrix;
                    Vector3 extents = Vector3.Scale(local.extents, shape.lossyScale);
                    extents = Vector3.Max(extents - Vector3.one * .008f, Vector3.one * .003f);
                    int hits = Physics.OverlapBoxNonAlloc(shape.MultiplyPoint3x4(local.center), extents, overlap,
                        shape.rotation, 1 << player.gameObject.layer, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < hits; i++)
                        if (overlap[i] == player.Body) return true;
                }
            }
            return false;
        }
    }
}
