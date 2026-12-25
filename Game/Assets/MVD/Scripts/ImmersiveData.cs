using System;
using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    [Serializable] public sealed class ImmersiveProgress
    {
        public List<string> Evidence=new List<string>();
        public List<string> People=new List<string>();
        public List<string> Places=new List<string>();
        public bool BookDoorOpen,RadioOn,RadioSuppressed,DrawerOpen;
    }
    [Serializable] public sealed class ImmersiveOptions
    {
        public float Sensitivity=.1f,Fov=70,Environment=.8f,Voice=.85f,Interaction=.8f,Music=.5f;
        public int SubtitleSize=20,Width=1920,Height=1080,Quality=1;   // 工程只有 Mobile(0)/PC(1) 两档：旧默认 2 越界，存档会被 ValidateOptions 拒收（#15）
        public bool GentleTransitions,HeadBob;
    }
    [Serializable] public sealed class ImmersiveSave
    {
        public int Version=1;
        public string Scene;
        public PrototypeState Core;
        public ImmersiveProgress Progress;
        public ImmersiveOptions Options;
        /// <summary>α0.1 新版谜题状态；旧档没有该字段，读档时按 null 兼容（#71）。</summary>
        public AlphaPuzzleState Alpha;
        public Vector3 Position;
        public float Yaw,Pitch;
    }
}
