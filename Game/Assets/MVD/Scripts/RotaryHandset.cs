using UnityEngine;

namespace Group9.MVD
{
    public sealed class RotaryHandset : MonoBehaviour
    {
        public Transform Handset, Cradle, DeskRest, BasePort, ReceiverPort;
        public MeshFilter Cord;
        [Min(0)] public float MoveTime = .28f;
        public bool Lifted { get; private set; }
        public bool Settled => movement >= 1;

        const int Segments = 60, Sides = 10;
        const float Radius = .0028f;
        readonly Vector3[] vertices = new Vector3[(Segments + 1) * Sides];
        readonly Vector3[] normals = new Vector3[(Segments + 1) * Sides];
        readonly Vector3[] spine = new Vector3[Segments + 1];
        Mesh mesh;
        Vector3 fromPosition;
        Quaternion fromRotation;
        float movement = 1;
        LineRenderer wallLead;
        Transform wallJack;
        Vector3 wallTip, lastJack;

        public void ConnectWallLine(Transform jack, Vector3 tip)
        {
            if (!jack) throw new System.ArgumentNullException(nameof(jack));
            wallJack = jack;
            wallTip = tip;
            wallLead = new GameObject("Wall line to telephone jack").AddComponent<LineRenderer>();
            wallLead.transform.SetParent(transform, false);
            wallLead.sharedMaterial = Cord.GetComponent<MeshRenderer>().sharedMaterial;
            wallLead.widthMultiplier = .005f;
            wallLead.numCapVertices = 3;
            wallLead.positionCount = 33;
            UpdateWallLine();
        }

        void Awake()
        {
            mesh = new Mesh { name = "Receiver cord" };
            mesh.MarkDynamic();
            var triangles = new int[Segments * Sides * 6];
            var uv = new Vector2[vertices.Length];
            int index = 0;
            for (int ring = 0; ring <= Segments; ring++)
            for (int side = 0; side < Sides; side++)
            {
                int a = ring * Sides + side;
                int b = ring * Sides + (side + 1) % Sides;
                uv[a] = new Vector2((float)side / Sides, ring * .55f);
                if (ring == Segments) continue;
                triangles[index++] = a;
                triangles[index++] = b;
                triangles[index++] = a + Sides;
                triangles[index++] = b;
                triangles[index++] = b + Sides;
                triangles[index++] = a + Sides;
            }
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            Cord.sharedMesh = mesh;
            UpdateCord();
        }

        public void SetLifted(bool value, bool immediate)
        {
            Lifted = value;
            fromPosition = transform.InverseTransformPoint(Handset.position);
            fromRotation = Quaternion.Inverse(transform.rotation) * Handset.rotation;
            movement = immediate ? 1 : 0;
            ApplyPose();
        }

        void LateUpdate()
        {
            if (wallJack && lastJack != wallJack.position) UpdateWallLine();
            if (Settled) return;
            movement = Mathf.Min(1, movement + Time.unscaledDeltaTime / Mathf.Max(.01f, MoveTime));
            ApplyPose();
        }

        void UpdateWallLine()
        {
            lastJack = wallJack.position;
            Vector3 start = wallTip + transform.forward * .21f - transform.up*.29f;
            Vector3 end = lastJack - transform.forward * .09f + transform.right*.24f - transform.up*.075f;
            for (int i = 0; i < wallLead.positionCount; i++)
            {
                float t = i / (float)(wallLead.positionCount - 1), s = 1 - t;
                var point = wallTip * (s*s*s) + start * (3*s*s*t) + end * (3*s*t*t) + lastJack * (t*t*t);
                point.y = Mathf.Max(transform.position.y + .003f, point.y);
                wallLead.SetPosition(i, point);
            }
        }

        void ApplyPose()
        {
            Transform target = Lifted ? DeskRest : Cradle;
            float t = Mathf.SmoothStep(0, 1, movement);
            Vector3 position = Vector3.Lerp(fromPosition, transform.InverseTransformPoint(target.position), t);
            if (movement < 1) position.y += .128f * Mathf.Sin(t * Mathf.PI);
            Handset.SetPositionAndRotation(transform.TransformPoint(position),
                transform.rotation * Quaternion.Slerp(fromRotation, Quaternion.Inverse(transform.rotation) * target.rotation, t));
            if (mesh) UpdateCord();
        }

        void UpdateCord()
        {
            var space = Cord.transform;
            Vector3 a = space.InverseTransformPoint(BasePort.position);
            Vector3 d = space.InverseTransformPoint(ReceiverPort.position);
            float pull = Mathf.Clamp01((Vector3.Distance(a, d) - .075f) / .30f);
            // 出线先离开机身，余线贴着桌面绕到听筒后方再上行。提起听筒时收紧余量。
            // 余线走机身与听筒之间的缝：从听筒外侧绕的话，会从搁在桌上的听筒杯子底下穿过。
            float sideSign = Mathf.Sign(a.x);
            Vector3 b = a + new Vector3(sideSign * (.020f + .010f * (1 - pull)), -.028f, -.070f - .020f * pull);
            Vector3 c = d + new Vector3(sideSign * .012f, -.085f, -.070f - .015f * pull);
            for (int ring = 0; ring <= Segments; ring++)
            {
                float t = (float)ring / Segments;
                float s = 1 - t;
                Vector3 point = a * (s * s * s) + b * (3 * s * s * t) + c * (3 * s * t * t) + d * (t * t * t);
                point.y = Mathf.Max(point.y, Radius + .001f);
                spine[ring] = point;
            }
            for (int ring = 0; ring <= Segments; ring++)
            {
                Vector3 tangent = spine[Mathf.Min(ring + 1, Segments)] - spine[Mathf.Max(ring - 1, 0)];
                Vector3 axis = Vector3.Cross(tangent.normalized, Vector3.forward).normalized;
                if (axis.sqrMagnitude < .01f) axis = Vector3.Cross(tangent.normalized, Vector3.up).normalized;
                for (int side = 0; side < Sides; side++)
                {
                    int index = ring * Sides + side;
                    Vector3 normal = Quaternion.AngleAxis(side * 360f / Sides, tangent) * axis;
                    normals[index] = normal;
                    vertices[index] = spine[ring] + normal * Radius;
                }
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
        }
    }
}
