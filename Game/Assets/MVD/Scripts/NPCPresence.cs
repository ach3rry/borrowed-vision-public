using UnityEngine;

namespace Group9.MVD
{
    public sealed class NPCPresence : MonoBehaviour
    {
        public PrototypeGameManager Game;
        public Transform Head,LeftArm,RightArm,LeftForearm,RightForearm,WorkPaper;
        public string PersonId;
        public bool Archivist;
        public string Activity {get;private set;}
        Quaternion headBase;
        float glanceUntil,nextGlance,phase;
        void Start(){headBase=Head.localRotation;phase=Archivist?2:0;}
        void Update()
        {
            bool talking=Game.Mode==GameplayMode.Dialogue&&Game.DialogueId==PersonId;
            float distance=Vector3.Distance(Game.Player.transform.position,transform.position);
            if(distance<3.6f&&Time.time>nextGlance){glanceUntil=Time.time+1.2f;nextGlance=Time.time+7;}
            bool glance=talking||Time.time<glanceUntil;
            Quaternion target=headBase*Quaternion.Euler(10,0,0);
            if(glance)
            {
                Vector3 relative=transform.InverseTransformDirection(Game.Player.View.transform.position-Head.position);
                float yaw=Mathf.Clamp(Mathf.Atan2(relative.x,relative.z)*Mathf.Rad2Deg,-40,40);
                float pitch=-Mathf.Clamp(Mathf.Atan2(relative.y,new Vector2(relative.x,relative.z).magnitude)*Mathf.Rad2Deg,-15,15);
                target=headBase*Quaternion.Euler(pitch,yaw,0);
            }
            Head.localRotation=Quaternion.Slerp(Head.localRotation,target,Time.deltaTime*3);
            float work=Mathf.Sin(Time.time*(Archivist?1.2f:.55f)+phase);
            Activity=talking?"conversation":glance?"glance":Archivist?"sorting":"timetable";
            float gesture=talking?Mathf.Sin(Time.time*1.5f)*6:work*(Archivist?9:3);
            LeftArm.localRotation=Quaternion.Slerp(LeftArm.localRotation,Quaternion.Euler(-37+gesture*.25f,0,-8),Time.deltaTime*3);
            RightArm.localRotation=Quaternion.Slerp(RightArm.localRotation,Quaternion.Euler((talking?-28:-43)+gesture,0,8),Time.deltaTime*3);
            LeftForearm.localRotation=Quaternion.Euler(-53,0,0);RightForearm.localRotation=Quaternion.Euler(-45+work*3,0,0);
            WorkPaper.localRotation=Quaternion.Euler(70+work*.8f,0,0);
        }
    }
}
