using System;
using UnityEngine;

namespace Group9.MVD
{
    public sealed class HumanoidNpcBehaviour : MonoBehaviour
    {
        public PrototypeGameManager Game;
        public Animator Animator;
        public Transform Root;
        public Transform Timetable;
        public string PersonId="station_master";
        public string Activity {get;private set;}
        public float LookWeight {get;private set;}
        public bool Walking {get;private set;}
        public bool LastWalkBlocked {get;private set;}
        Transform leftHand,rightHand,head;
        Vector3 origin,target;
        float nextGlance,glanceUntil,lineAt,workReturnAt,workFocusUntil;
        Quaternion homeRotation;
        int lastLine=-1;
        string currentState;
        bool wasTalking;

        void Start()
        {
            if(Game==null||Animator==null||Root==null||Timetable==null||Animator.avatar==null||!Animator.avatar.isValid||!Animator.avatar.isHuman)
                throw new InvalidOperationException("老站长需要完整且有效的 Humanoid 模型与 Animator。");
            leftHand=Animator.GetBoneTransform(HumanBodyBones.LeftHand);
            rightHand=Animator.GetBoneTransform(HumanBodyBones.RightHand);head=Animator.GetBoneTransform(HumanBodyBones.Head);
            if(leftHand==null||rightHand==null||head==null)throw new InvalidOperationException("人物缺少手掌或头部骨骼。");
            foreach(string state in new[]{"Idle","LookAround","TalkGesture","Walk","CheckTimetable"})
                if(!Animator.HasState(0,UnityEngine.Animator.StringToHash("Base Layer."+state)))throw new InvalidOperationException("Animator 缺少动作："+state);
            Animator.applyRootMotion=false;origin=Root.position;homeRotation=Animator.transform.rotation;Timetable.gameObject.SetActive(false);
        }
        public void WalkTo(Vector3 destination)
        {
            if(Vector3.Distance(new Vector3(destination.x,origin.y,destination.z),origin)>2)
                throw new ArgumentOutOfRangeException(nameof(destination),"站长只在站亭附近移动。");
            if(!Physics.Raycast(destination+Vector3.up,Vector3.down,out var ground,2,1<<8,QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("目的地没有可行走地面。");
            target=new Vector3(destination.x,ground.point.y,destination.z);Walking=true;LastWalkBlocked=false;
        }
        void Update()
        {
            bool talking=Game.Mode==GameplayMode.Dialogue&&Game.DialogueId==PersonId;
            float distance=Vector3.Distance(Game.Player.transform.position,Root.position);
            if(distance<3.7f&&Time.time>nextGlance){glanceUntil=Time.time+1.3f;nextGlance=Time.time+7.5f;}
            if(talking)
            {
                Walking=false;
                int line=Game.Experience==null?0:Game.Experience.DialogueStep;
                if(!wasTalking||line!=lastLine){lineAt=Time.time;lastLine=line;}
                Play(Time.time-lineAt<2.6f?"TalkGesture":"Idle");Activity="conversation";
            }
            else
            {
                if(wasTalking){workReturnAt=Time.time+.8f;workFocusUntil=Time.time+6.8f;}
                if(Walking){Move();Play(Walking?"Walk":"Idle");Activity=Walking?"walking":"idle";}
                else if(Time.time<workReturnAt){Play("Idle");Activity="idle";}
                else
                {
                    float phase=Mathf.Repeat(Time.time,23);
                    string state=Time.time<workFocusUntil||phase<13?"CheckTimetable":phase<18?"Idle":"LookAround";
                    Play(state);Activity=state=="CheckTimetable"?"timetable":state=="LookAround"?"look_around":"idle";
                }
            }
            wasTalking=talking;
            if(!Walking)Animator.transform.rotation=Quaternion.Slerp(Animator.transform.rotation,homeRotation,Time.deltaTime*1.5f);
            float wanted=talking?.65f:Time.time<glanceUntil?.45f:0;
            LookWeight=Mathf.MoveTowards(LookWeight,wanted,Time.deltaTime*1.2f);
        }
        void Play(string name)
        {
            if(name==currentState)return;
            Animator.CrossFadeInFixedTime("Base Layer."+name,.25f,0);currentState=name;
        }
        void Move()
        {
            Vector3 delta=target-Root.position;delta.y=0;
            if(delta.magnitude<.04f){Walking=false;workReturnAt=Time.time+.6f;workFocusUntil=Time.time+6.6f;return;}
            Vector3 direction=delta.normalized;float step=Mathf.Min(delta.magnitude,Time.deltaTime*.75f);
            var hits=Physics.CapsuleCastAll(Root.position+Vector3.up*.34f,Root.position+Vector3.up*1.40f,.28f,direction,step+.03f,1<<9,QueryTriggerInteraction.Ignore);
            foreach(var hit in hits)
                if(!hit.collider.transform.IsChildOf(Root))
                {Walking=false;LastWalkBlocked=true;return;}
            Vector3 next=Root.position+direction*step;
            if(!Physics.Raycast(next+Vector3.up,Vector3.down,out var floor,2,1<<8,QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("站长的行走路径失去地面。");
            next.y=floor.point.y;Root.position=next;
            Animator.transform.rotation=Quaternion.Slerp(Animator.transform.rotation,Quaternion.LookRotation(direction),Time.deltaTime*3);
        }
        void OnAnimatorIK(int layer)
        {
            if(head==null)return;
            Animator.SetLookAtWeight(LookWeight,.06f,.6f,0,.65f);
            Animator.SetLookAtPosition(Game.Player.View.transform.position);
            GroundFoot(AvatarIKGoal.LeftFoot,HumanBodyBones.LeftFoot,Animator.leftFeetBottomHeight);
            GroundFoot(AvatarIKGoal.RightFoot,HumanBodyBones.RightFoot,Animator.rightFeetBottomHeight);
        }
        void GroundFoot(AvatarIKGoal goal,HumanBodyBones bone,float soleOffset)
        {
            Vector3 foot=Animator.GetBoneTransform(bone).position;
            if(!Physics.Raycast(foot+Vector3.up*.35f,Vector3.down,out var hit,.8f,1<<8,QueryTriggerInteraction.Ignore))return;
            Vector3 pose=Animator.GetIKPosition(goal);
            float minimum=hit.point.y+soleOffset;
            if(pose.y>=minimum)return;
            pose.y=minimum;Animator.SetIKPositionWeight(goal,1);Animator.SetIKPosition(goal,pose);
        }
        void LateUpdate()
        {
            if(leftHand==null)return;
            bool reading=Activity=="timetable"&&Vector3.Distance(leftHand.position,rightHand.position)<.62f
                &&(leftHand.position.y+rightHand.position.y)*.5f>Root.position.y+1.1f;
            Timetable.gameObject.SetActive(reading);
            if(reading)
            {
                Timetable.position=(leftHand.position+rightHand.position)*.5f+Vector3.up*.025f;
                Timetable.rotation=Quaternion.LookRotation(-Animator.transform.forward+Vector3.up*.6f,Vector3.up);
            }
        }
    }
}
