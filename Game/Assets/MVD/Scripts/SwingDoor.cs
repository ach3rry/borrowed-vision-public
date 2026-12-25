using UnityEngine;

namespace Group9.MVD
{
    public sealed class SwingDoor : MonoBehaviour
    {
        public ImmersiveExperience Experience;
        public Transform Leaf;
        public BoxCollider LeafCollider;
        public float OpenAngle=-100,Duration=.8f;
        public bool IsOpen {get;private set;}
        public bool Moving=>Mathf.Abs(angle-(IsOpen?OpenAngle:0))>.1f;
        Quaternion basis;
        Bounds closedBounds;
        bool initialized;
        float angle;
        void Cache()
        {
            if(initialized)return;
            basis=transform.localRotation;closedBounds=LeafCollider.bounds;initialized=true;
        }
        public bool SetOpen(bool value,bool immediate=false)
        {
            Cache();
            if(!value&&!immediate&&closedBounds.Intersects(Experience.Game.Player.Body.bounds))
            {Experience.Game.Notify("先退开一点，再轻轻带上门。");return false;}
            IsOpen=value;
            if(immediate){angle=value?OpenAngle:0;transform.localRotation=basis*Quaternion.Euler(0,angle,0);Physics.SyncTransforms();}
            else Experience.Sound.PlayInteraction("door");
            return true;
        }
        void Update()
        {
            Cache();
            angle=Mathf.MoveTowards(angle,IsOpen?OpenAngle:0,Mathf.Abs(OpenAngle)*Time.deltaTime/Duration);
            transform.localRotation=basis*Quaternion.Euler(0,angle,0);
        }
    }
}
