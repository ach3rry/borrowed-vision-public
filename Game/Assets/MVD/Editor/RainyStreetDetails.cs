using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD.Editor
{
    public static class RainyStreetDetails
    {
        public static void Paving(Transform root,RainyMaterialLibrary m,int seed)
        {
            var random=new System.Random(seed);
            foreach (Vector2 range in new[] {new Vector2(-95,24),new Vector2(42,64)})
            {
                // 每五米合并一块铺装，石块接缝由实际几何形成，碰撞仍使用原有稳定地面。
                for (float x0=range.x;x0<range.y;x0+=5)
                {
                    float end=Mathf.Min(x0+5,range.y);
                    var model=new RainyModel("Setts_"+x0.ToString("0"),root,Vector3.zero);
                    var stones=model.Part(m.Cobble);stones.MetresPerTile=2;
                    int row=0;
                    for (float z=-4.5f;z<4.49f;z+=.29f,row++)
                    {
                        float x=x0;
                        while (x<end-.04f)
                        {
                            float length=.23f+(float)random.NextDouble()*.19f;
                            float next=Mathf.Min(x+length,end);
                            if (next-x>.035f) stones.Stone(x+.012f,next-.012f,z+.01f,Mathf.Min(z+.28f,4.5f),.006f+(float)random.NextDouble()*.008f,.012f);
                            x=next;
                        }
                    }
                    model.Finish();
                }
                foreach (float side in new[] {-1f,1f})
                {
                    var walk=new RainyModel("Sidewalk_"+range.x+"_"+side,root,Vector3.zero);
                    for (float x=range.x;x<range.y-.01f;x+=.55f)
                        for (int row=0;row<4;row++)
                        {
                            float z0=side>0?4.65f+row*.48f:-6.57f+row*.48f;
                            walk.Part(m.Pavement).Stone(x+.008f,Mathf.Min(x+.54f,range.y),z0+.008f,z0+.47f,.07f,.015f);
                        }
                    walk.Collider("WalkingSurface",new Vector3((range.x+range.y)/2,.012f,side*5.61f),new Vector3(range.y-range.x,.06f,2.08f),8);
                    for (float x=range.x;x<range.y;x+=.8f)
                        walk.Box(m.Stone,new Vector3(x+.4f,.025f,side*4.61f),new Vector3(Mathf.Min(.78f,range.y-x),.11f,.20f));
                    walk.Box(m.Soil,new Vector3((range.x+range.y)/2,-.006f,side*4.43f),new Vector3(range.y-range.x,.015f,.17f));
                    walk.Finish();
                }
            }
            foreach (float x in new[] {-56f,-46f,-34f,-24f,12f,55f})
            {
                var drain=new RainyModel("DrainGrate_"+x,root,new Vector3(x,.018f,4.39f));
                drain.Box(m.Metal,Vector3.zero,new Vector3(.65f,.025f,.32f));
                for (int i=0;i<8;i++) drain.Box(m.Soil,new Vector3(-.27f+i*.077f,.016f,0),new Vector3(.04f,.008f,.24f));
                drain.Finish();
            }
        }
        public static void Lamp(Transform root,RainyMaterialLibrary m,Vector3 p,int index)
        {
            var model=new RainyModel("IronLantern_"+index,root,p);
            var iron=model.Part(m.Metal);
            iron.Lathe(new[] {new Vector2(.23f,0),new Vector2(.23f,.15f),new Vector2(.14f,.22f),new Vector2(.11f,.8f),new Vector2(.065f,1.0f),new Vector2(.05f,4.3f),new Vector2(.12f,4.4f)},Vector3.zero);
            iron.Beam(new Vector3(0,4.35f,0),new Vector3(0,4.8f,0),.035f);
            iron.Lathe(new[] {new Vector2(.12f,4.7f),new Vector2(.30f,4.78f),new Vector2(.20f,4.9f)},Vector3.zero,8);
            iron.Lathe(new[] {new Vector2(.29f,5.62f),new Vector2(.36f,5.67f),new Vector2(.12f,5.95f),new Vector2(.035f,6.08f)},Vector3.zero,8);
            model.Part(m.WarmGlass).Lathe(new[] {new Vector2(.20f,4.9f),new Vector2(.27f,5.58f)},Vector3.zero,4);
            for (int i=0;i<4;i++)
            {
                float a=i*Mathf.PI/2+Mathf.PI/4;
                iron.Beam(new Vector3(Mathf.Cos(a)*.21f,4.87f,Mathf.Sin(a)*.21f),new Vector3(Mathf.Cos(a)*.30f,5.63f,Mathf.Sin(a)*.30f),.018f);
            }
            model.Collider("LampBase",new Vector3(0,.45f,0),new Vector3(.3f,.9f,.3f));
            RainyArchitecture.Light(model.Root,new Vector3(0,5.2f,0),new Color(1,.73f,.42f),3.0f,9,"LanternLight");
            model.Finish();
        }
        public static void Bench(Transform root,RainyMaterialLibrary m,Vector3 p,int index)
        {
            var model=new RainyModel("RainBench_"+index,root,p);
            for (int i=0;i<5;i++) model.Box(m.Wood,new Vector3(0,.46f,-.25f+i*.12f),new Vector3(1.9f,.065f,.09f));
            for (int i=0;i<4;i++) model.Box(m.Wood,new Vector3(0,.69f+i*.12f,-.27f),new Vector3(1.9f,.08f,.06f));
            foreach (float x in new[] {-.7f,.7f})
            {
                model.Part(m.Metal).Beam(new Vector3(x,0,-.25f),new Vector3(x,.75f,-.25f),.032f);
                model.Part(m.Metal).Beam(new Vector3(x,0,.25f),new Vector3(x,.5f,.25f),.032f);
                model.Part(m.Metal).Beam(new Vector3(x,.63f,-.25f),new Vector3(x,.63f,.32f),.026f);
            }
            model.Collider("SeatCollider",new Vector3(0,.45f,0),new Vector3(1.9f,.15f,.6f));
            model.Finish();
        }
        public static void Megastructure(Transform root,RainyMaterialLibrary m)
        {
            var model=new RainyModel("MistAqueduct",root,new Vector3(10,0,45),13);
            var stone=model.Part(m.Stone);
            const float span=16, radius=6.2f, spring=17, top=26, depth=6;
            for (int bay=0;bay<8;bay++)
            {
                float centre=bay*span;
                stone.Box(new Vector3(centre-span/2,8,0),new Vector3(3.6f,36,depth+1));
                stone.Box(new Vector3(centre,top+1.8f,0),new Vector3(span,3.6f,depth));
                for (int i=0;i<24;i++)
                {
                    float a=Mathf.PI-Mathf.PI*i/24,b=Mathf.PI-Mathf.PI*(i+1)/24;
                    float x0=centre+Mathf.Cos(a)*radius,x1=centre+Mathf.Cos(b)*radius;
                    float y0=spring+Mathf.Sin(a)*radius,y1=spring+Mathf.Sin(b)*radius;
                    stone.Quad(new Vector3(x0,y0,-depth/2),new Vector3(x0,top,-depth/2),new Vector3(x1,top,-depth/2),new Vector3(x1,y1,-depth/2));
                    stone.Quad(new Vector3(x1,y1,depth/2),new Vector3(x1,top,depth/2),new Vector3(x0,top,depth/2),new Vector3(x0,y0,depth/2));
                    stone.Quad(new Vector3(x0,y0,-depth/2),new Vector3(x1,y1,-depth/2),new Vector3(x1,y1,depth/2),new Vector3(x0,y0,depth/2));
                }
                foreach (float side in new[] {-1f,1f})
                    stone.Box(new Vector3(centre,top+4.4f,side*(depth/2-.3f)),new Vector3(span,.7f,.45f));
            }
            model.Finish();
            var tower=new RainyModel("ObservatoryRingTower",root,new Vector3(85,0,25));
            var concrete=tower.Part(m.Stone);var metal=tower.Part(m.Metal);
            foreach (float x in new[] {-7f,7f})
            {
                concrete.Box(new Vector3(x,24,0),new Vector3(3.2f,48,5));
                concrete.Box(new Vector3(x,14,9),new Vector3(2.5f,28,4));
                metal.Beam(new Vector3(x,3,9),new Vector3(x,42,0),.45f);
            }
            concrete.Box(new Vector3(0,28,0),new Vector3(34,7,13));
            concrete.Box(new Vector3(0,32,0),new Vector3(36,.9f,15));
            tower.Part(m.Glass).Box(new Vector3(0,28,-6.6f),new Vector3(25,1.2f,.2f));
            for (int i=0;i<64;i++)
            {
                float a=i*Mathf.PI*2/64,b=(i+1)*Mathf.PI*2/64;
                metal.Beam(new Vector3(Mathf.Cos(a)*16,43,Mathf.Sin(a)*16),new Vector3(Mathf.Cos(b)*16,43,Mathf.Sin(b)*16),.42f);
            }
            for (int i=0;i<12;i++)
            {
                float a=i*Mathf.PI*2/12;
                metal.Beam(new Vector3(Mathf.Cos(a)*5,29,Mathf.Sin(a)*5),new Vector3(Mathf.Cos(a)*16,43,Mathf.Sin(a)*16),.22f);
            }
            concrete.Box(new Vector3(0,44,0),new Vector3(5,16,5));
            metal.Beam(new Vector3(0,52,0),new Vector3(0,61,0),.12f);
            tower.Finish();
        }
    }
}
