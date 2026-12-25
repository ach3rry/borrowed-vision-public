using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Group9.MVD
{
    public sealed class ImmersiveVision : MonoBehaviour
    {
        public ImmersiveExperience Experience;
        public VisionProfile[] Profiles;
        public VisionBinding[] Bindings;
        public Shader RevealShader;
        public float Duration=1.05f;
        readonly List<Material> owned=new List<Material>();
        readonly Dictionary<GameObject,Renderer[]> renderers=new Dictionary<GameObject,Renderer[]>();
        readonly Dictionary<Renderer,bool[]> revealSlots=new Dictionary<Renderer,bool[]>();   // 每个 Renderer 的逐槽转换表（#23）
        readonly Dictionary<GameObject,Collider[]> colliders=new Dictionary<GameObject,Collider[]>();
        readonly Dictionary<GameObject,bool[]> colliderWas=new Dictionary<GameObject,bool[]>();   // 原始禁用态，显隐不得误开启（#23）
        MaterialPropertyBlock block;
        Coroutine transition;
        RenderTexture ghost;
        float ghostAlpha;
        bool cached;
        PerspectiveManager Manager=>Experience.Game.Perspectives;
        public VisionProfile Profile(PerspectiveId id)=>Profiles.First(p=>p.Id==id);
        IEnumerable<GameObject> Roots=>new[]{Manager.Bridge,Manager.Alcove,Manager.Seal}.Concat(Bindings.Select(b=>b.Target)).Distinct();
        bool Visible(GameObject root,PerspectiveId id)
        {
            if(root==Manager.Bridge)return id==PerspectiveId.StationMaster;
            if(root==Manager.Alcove)return id==PerspectiveId.Archivist;
            if(root==Manager.Seal)return id!=PerspectiveId.Archivist;
            return Bindings.First(b=>b.Target==root).VisibleIn==id;
        }
        int VisibilityMask(GameObject root)=>(Visible(root,PerspectiveId.Reality)?1:0)|
            (Visible(root,PerspectiveId.StationMaster)?2:0)|(Visible(root,PerspectiveId.Archivist)?4:0);
        static void CheckOwnership<T>(T item,GameObject root,int visibility,
            Dictionary<T,KeyValuePair<GameObject,int>> owners) where T:Component
        {
            if(owners.TryGetValue(item,out var prior))
            {
                if(prior.Value!=visibility)throw new System.InvalidOperationException(
                    $"借眼根可见性冲突：{typeof(T).Name} \"{item.gameObject.name}\" 同时属于根 \"{prior.Key.name}\" 与 \"{root.name}\"，三视角结果必须一致。");
                return;
            }
            owners.Add(item,new KeyValuePair<GameObject,int>(root,visibility));
        }
        void ValidateBindings()
        {
            foreach(var group in Bindings.GroupBy(b=>b.Target))
            {
                var first=group.First();
                foreach(var binding in group.Skip(1))if(binding.VisibleIn!=first.VisibleIn)
                    throw new System.InvalidOperationException(
                        $"借眼重复 Binding 冲突：根 \"{first.Target.name}\" 同时绑定 {first.VisibleIn} 与 {binding.VisibleIn}，结果不得由顺序决定。");
            }
        }
        void Cache()
        {
            if(cached)return;
            if(RevealShader==null||Profiles.Length!=3)throw new System.InvalidOperationException("三种感知配置或显现Shader缺失。");
            ValidateBindings();
            block=new MaterialPropertyBlock();
            var roots=Roots.ToArray();
            var rendererOwners=new Dictionary<Renderer,KeyValuePair<GameObject,int>>();
            var colliderOwners=new Dictionary<Collider,KeyValuePair<GameObject,int>>();
            // 先完整校验所有权，再转换材质：父子根可以共享对象，但三视角可见性必须一致，顺序不得决定结果。
            foreach(var root in roots)
            {
                int visibility=VisibilityMask(root);
                renderers.Add(root,root.GetComponentsInChildren<Renderer>(true));
                var cols=root.GetComponentsInChildren<Collider>(true);
                colliders.Add(root,cols);
                colliderWas.Add(root,cols.Select(c=>c.enabled).ToArray());
                foreach(var r in renderers[root])CheckOwnership(r,root,visibility,rendererOwners);
                foreach(var c in cols)CheckOwnership(c,root,visibility,colliderOwners);
            }
            foreach(var root in roots)foreach(var r in renderers[root])ConvertRenderer(r);
            cached=true;
        }
        static bool CanConvert(Material material)
        {
            if(material==null||material.shader==null||material.shader.name!="Universal Render Pipeline/Lit"||
                !material.HasProperty("_BaseMap"))return false;
            if(material.GetFloat("_Surface")>.5f||material.GetFloat("_AlphaClip")>.5f||
                material.IsKeywordEnabled("_ALPHATEST_ON")||material.GetColor("_BaseColor").a<1f)return false;
            // MemoryReveal 不支持发光；仅“关键字开启且颜色非黑”是实际会丢失的有效 Emission。
            return !material.IsKeywordEnabled("_EMISSION")||material.GetColor("_EmissionColor").maxColorComponent<=0f;
        }
        void ConvertRenderer(Renderer r)
        {
            if(revealSlots.ContainsKey(r))return;   // 同可见性的嵌套根/重复 Binding 只转换一次
            var source=r.sharedMaterials;
            var converted=new bool[source.Length];
            r.GetPropertyBlock(block);
            // Renderer 级 block 与新增逐槽 block 的合并语义不做猜测：已有内容时整只 Renderer 保留。
            if(!block.isEmpty){revealSlots.Add(r,converted);return;}
            var materials=(Material[])source.Clone();
            bool any=false;
            for(int i=0;i<source.Length;i++)
            {
                if(!CanConvert(source[i]))continue;   // null、透明、AlphaClip、发光、自定义 shader 等槽原样保留
                var material=new Material(source[i]){shader=RevealShader};
                owned.Add(material);materials[i]=material;converted[i]=true;any=true;
            }
            if(any)r.sharedMaterials=materials;
            revealSlots.Add(r,converted);
        }
        void Start()=>ApplyInstant(Experience.Game.State.ActivePerspective);
        public void ApplyPhysics(PerspectiveId id)
        {
            Cache();
            var roots=Roots.ToArray();
            for(int i=0;i<roots.Length;i++)
            {
                var root=roots[i];
                root.SetActive(true);
                for(int j=0;j<colliders[root].Length;j++)
                    colliders[root][j].enabled=colliderWas[root][j]&&Visible(root,id);   // 原本禁用的碰撞不得被借眼开启（#23）
            }
        }
        void Appearance(GameObject root,float alpha)
        {
            foreach(var r in renderers[root])
            {
                var slots=revealSlots[r];
                bool dither=false;
                for(int i=0;i<slots.Length;i++)
                {
                    if(!slots[i])continue;   // 未转换槽保留原材质与 PropertyBlock，不写入 _Reveal
                    dither=true;r.GetPropertyBlock(block,i);block.SetFloat("_Reveal",alpha);r.SetPropertyBlock(block,i);
                }
                // 未转换槽只能随 Renderer 整体保留到隐藏端点，无法逐槽消失（明确的低成本回退）。
                r.enabled=dither?alpha>.001f:alpha>.5f;
            }
        }
        void Environment(VisionProfile from,VisionProfile to,float t)
        {
            // 雾经 ZoneFog 单一写手落盘（#23）：视角基准=底、区栈顶=覆写；阳光仍在这里直接调。
            ZoneFog.SetBase(Mathf.Lerp(from.FogDensity,to.FogDensity,t),Color.Lerp(from.FogColor,to.FogColor,t));
            Manager.Sun.color=Color.Lerp(from.SunColor,to.SunColor,t);
        }
        public void ApplyInstant(PerspectiveId id)
        {
            Cache();if(transition!=null){StopCoroutine(transition);transition=null;}
            ApplyPhysics(id);foreach(var root in Roots)Appearance(root,Visible(root,id)?1:0);
            Environment(Profile(id),Profile(id),1);ghostAlpha=0;Manager.FinishTransition();
        }
        public void TransitionTo(PerspectiveId from,PerspectiveId to)
        {
            Cache();transition=StartCoroutine(Animate(from,to));
        }
        IEnumerator Animate(PerspectiveId from,PerspectiveId to)
        {
            try
            {
                Snapshot();Experience.Game.SetMode(GameplayMode.Transition);
                float elapsed=0;
                while(elapsed<Duration)
                {
                    elapsed+=Time.deltaTime;float t=Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/Duration));
                    foreach(var root in Roots)Appearance(root,Mathf.Lerp(Visible(root,from)?1:0,Visible(root,to)?1:0,t));
                    Environment(Profile(from),Profile(to),t);
                    ghostAlpha=Experience.Options.GentleTransitions?0:Mathf.Sin(t*Mathf.PI)*.075f;
                    yield return null;
                }
                // 最终画面对齐只走正常路径：中途抛错时不做兜底提交，原始异常原样上抛不吞（#49 评审②）。
                foreach(var root in Roots)Appearance(root,Visible(root,to)?1:0);
                Environment(Profile(to),Profile(to),1);
            }
            finally
            {
                // 最小解锁独立成 finally：正常完成、异常或协程被中止（StopCoroutine/失活）都保证
                // Busy 释放、Mode 回探索、协程槽清空；不与 Appearance/Environment 同 try，
                // 它们抛错不会拦住解锁。迭代器允许 try-finally 包 yield（#49 评审①②）。
                ghostAlpha=0;transition=null;Manager.FinishTransition();Experience.Game.SetMode(GameplayMode.Explore);
            }
        }
        void OnDisable()
        {
            // StopCoroutine 不执行迭代器 finally：失活中断时由这里完整收尾（Busy、Mode、协程槽、残影）。
            // 仅当确实持有过渡时改 Mode；启动/读档/暂停中的 ApplyInstant 不被误改成 Explore。
            if(transition!=null)
            {
                StopCoroutine(transition);transition=null;ghostAlpha=0;Manager.FinishTransition();
                if(Experience.Game.Mode==GameplayMode.Transition)Experience.Game.SetMode(GameplayMode.Explore);
            }
        }
        void Snapshot()
        {
            if(ghost==null){ghost=new RenderTexture(640,360,24);ghost.Create();}
            var camera=Experience.Game.Player.View;var prior=camera.targetTexture;camera.targetTexture=ghost;
            try{camera.Render();}
            finally{camera.targetTexture=prior;}   // Render 抛异常也不能把主相机留在 ghost RT 里（黑屏）(#13)
        }
        void OnGUI()
        {
            if(ghostAlpha<=0||ghost==null)return;
            var colour=GUI.color;GUI.color=new Color(1,1,1,ghostAlpha);
            GUI.DrawTexture(new Rect(2,0,Screen.width,Screen.height),ghost,ScaleMode.StretchToFill);GUI.color=colour;
        }
        void OnDestroy()
        {
            foreach(var material in owned)Destroy(material);
            if(ghost!=null){ghost.Release();Destroy(ghost);}
        }
    }
}
