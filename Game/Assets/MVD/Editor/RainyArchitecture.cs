using System;
using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD.Editor
{
    [Serializable] public sealed class RainyBuildingData
    {
        public string id, style, roof;
        public float x, z, width, depth, height, yaw;
    }
    public sealed class RainyArchitecture
    {
        readonly RainyMaterialLibrary m;
        readonly System.Random random;
        readonly Material[] bookColours;
        readonly string meshFolder;
        readonly bool interactiveDoor;
        public RainyArchitecture(RainyMaterialLibrary materials, int seed,string folder=null,bool doorInteraction=false,string bookMaterialFolder=null)
        {
            meshFolder=folder;interactiveDoor=doorInteraction;
            m = materials; random = new System.Random(seed);
            bookColours = new Material[5];
            string[] colours = { "51483F", "756B54", "4F625B", "675455", "A29373" };
            for (int i = 0; i < colours.Length; i++)
            {
                string path = (bookMaterialFolder??RainyMaterialLibrary.Root + "Materials/") + "BookCloth_" + i + ".mat";
                var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(m.Paper); UnityEditor.AssetDatabase.CreateAsset(mat,path); }
                ColorUtility.TryParseHtmlString("#" + colours[i],out var colour); mat.SetColor("_BaseColor",colour);
                UnityEditor.EditorUtility.SetDirty(mat); bookColours[i] = mat;
            }
        }

        public Transform Build(RainyBuildingData b, Transform parent)
        {
            var model = new RainyModel("StreetHouse_" + b.id, parent, new Vector3(b.x,0,b.z), b.yaw,meshFolder);
            float w = b.width, d = b.depth, h = b.height, front = -d / 2;
            bool shop = b.style == "bookshop";
            Material wall = b.style == "inn" || b.style == "corner" ? m.Stone : m.Plaster;
            model.Box(m.Pavement, new Vector3(0,-.02f,0), new Vector3(w,.12f,d),true,8);
            model.Box(wall,new Vector3(0,h/2,d/2),new Vector3(w,h,.35f),true);
            foreach (float x in new[] {-w/2,w/2}) model.Box(wall,new Vector3(x,h/2,0),new Vector3(.35f,h,d),true);
            model.Box(m.Wood,new Vector3(0,3.5f,0),new Vector3(w,.2f,d),true);
            model.Box(m.Stone,new Vector3(0,h,0),new Vector3(w+.25f,.2f,d+.25f),true);
            float upper = (h - 3.5f) / 2;
            if (shop)
            {
                FacadeRow(model,wall,w,front,0,3.5f,new[] { new Opening(-2.65f,1.2f,0,2.7f),new Opening(.65f,4.5f,.48f,3.05f) });
                Window(model,new Vector3(.65f,1.76f,front-.07f),4.5f,2.57f,true,false);
                Door(model,new Vector3(-2.65f,0,front),1.2f,2.7f,true);
                BookshopInterior(model,front,w);
                Awning(model,w,front);
            }
            else
            {
                float door = b.style == "inn" ? 1.65f : 1.15f;
                FacadeRow(model,wall,w,front,0,3.5f,new[] { new Opening(-w*.3f,1.8f,.65f,2.9f),new Opening(0,door,0,2.7f),new Opening(w*.3f,1.8f,.65f,2.9f) });
                foreach (float x in new[] {-w*.3f,w*.3f}) Window(model,new Vector3(x,1.78f,front-.06f),1.8f,2.25f,b.style=="inn",false);
                Door(model,new Vector3(0,0,front),door,2.7f,false);
                if (b.style == "inn") ArchSurround(model,new Vector3(0,2.7f,front-.15f),1.08f,.25f);
                ShallowRoom(model,front,w,b.style);
            }
            for (int floor = 0; floor < 2; floor++)
            {
                float low = 3.5f + floor * upper, top = low + upper;
                float windowHeight = b.style == "townhouse" ? 1.95f : b.style == "inn" ? 1.5f : 1.75f;
                float windowWidth = b.style == "townhouse" ? 1.05f : b.style == "inn" ? 1.45f : 1.25f;
                var holes = new[] { new Opening(-w*.3f,windowWidth,low+.65f,low+.65f+windowHeight),new Opening(0,windowWidth,low+.65f,low+.65f+windowHeight),new Opening(w*.3f,windowWidth,low+.65f,low+.65f+windowHeight) };
                FacadeRow(model,wall,w,front,low,top,holes);
                foreach (var hole in holes)
                {
                    var p = new Vector3(hole.X,(hole.Bottom+hole.Top)/2,front-.05f);
                    Window(model,p,hole.Width,hole.Top-hole.Bottom,(floor==0 && hole.X==0 && b.style=="residence"),b.style=="townhouse");
                    // 窗后暗部与窗帘在真实开口后方，避免玻璃后露天。
                    model.Box(m.Wood,p+new Vector3(0,0,.85f),new Vector3(hole.Width+.3f,hole.Top-hole.Bottom+.3f,.12f));
                    if (floor==0 && b.style=="townhouse") Balcony(model,p+new Vector3(0,-.85f,-.45f),1.55f);
                }
                Cornice(model,w,front,low,.12f);
            }
            Cornice(model,w,front,h-.08f,.3f);
            // 非入口区的墙裙分段，不跨过门洞。
            float doorX=shop?-2.65f:0, doorHalf=shop?.6f:.9f;
            float leftEnd=doorX-doorHalf,rightStart=doorX+doorHalf;
            model.Box(m.Stone,new Vector3((-w/2+leftEnd)/2,.24f,front-.05f),new Vector3(leftEnd+w/2,.48f,.32f));
            model.Box(m.Stone,new Vector3((rightStart+w/2)/2,.24f,front-.05f),new Vector3(w/2-rightStart,.48f,.32f));
            Roof(model,b,w,d,h);
            foreach (float x in new[] {-w/2+.2f,w/2-.2f})
            {
                model.Part(m.Metal).Beam(new Vector3(x,.2f,front-.25f),new Vector3(x,h-.05f,front-.25f),.055f);
                for (int i = 1; i < h; i+=2) model.Part(m.Metal).Beam(new Vector3(x,i,front-.25f),new Vector3(x,i,front+.08f),.025f);
            }
            // 临街端墙也有窗套，转角时不暴露一整面无尺度的大墙。
            for (int floor=0;floor<3;floor++)
                foreach (float z in new[] {-d*.25f,d*.15f})
                {
                    var metal = model.Part(m.Metal);
                    metal.Box(new Vector3(-w/2-.04f,1.8f+floor*3,z),new Vector3(.08f,1.5f,1.1f));
                    model.Part(m.Glass).Box(new Vector3(-w/2-.09f,1.8f+floor*3,z),new Vector3(.035f,1.35f,.95f));
                    model.Part(m.Stone).Box(new Vector3(-w/2-.14f,.98f+floor*3,z),new Vector3(.4f,.14f,1.4f));
                }
            model.Finish();
            return model.Root;
        }
        readonly struct Opening
        {
            public readonly float X,Width,Bottom,Top;
            public Opening(float x,float width,float bottom,float top) { X=x;Width=width;Bottom=bottom;Top=top; }
        }
        static void FacadeRow(RainyModel model,Material mat,float width,float z,float low,float high,Opening[] holes)
        {
            float cursor=-width/2;
            foreach (var hole in holes)
            {
                float left=hole.X-hole.Width/2,right=hole.X+hole.Width/2;
                if (left>cursor) model.Box(mat,new Vector3((cursor+left)/2,(low+high)/2,z),new Vector3(left-cursor,high-low,.35f),true);
                if (hole.Bottom>low) model.Box(mat,new Vector3(hole.X,(low+hole.Bottom)/2,z),new Vector3(hole.Width,hole.Bottom-low,.35f),true);
                if (hole.Top<high) model.Box(mat,new Vector3(hole.X,(high+hole.Top)/2,z),new Vector3(hole.Width,high-hole.Top,.35f),true);
                cursor=right;
            }
            if (cursor<width/2) model.Box(mat,new Vector3((cursor+width/2)/2,(low+high)/2,z),new Vector3(width/2-cursor,high-low,.35f),true);
        }
        void Window(RainyModel model,Vector3 p,float width,float height,bool warm,bool shutters)
        {
            model.Box(warm?m.WarmGlass:m.Glass,p+new Vector3(0,0,.045f),new Vector3(width-.06f,height-.06f,.025f),true);
            foreach (float x in new[] {-width/2,width/2})
            {
                model.Box(m.Wood,p+new Vector3(x,0,-.10f),new Vector3(.075f,height+.1f,.17f));
                model.Box(m.Stone,p+new Vector3(x+Mathf.Sign(x)*.09f,0,.015f),new Vector3(.12f,height+.28f,.28f));
            }
            foreach (float y in new[] {-height/2,height/2}) model.Box(m.Wood,p+new Vector3(0,y,-.1f),new Vector3(width,.08f,.17f));
            model.Box(m.Wood,p+new Vector3(0,0,-.09f),new Vector3(.045f,height,.12f));
            model.Box(m.Wood,p+new Vector3(0,height*.2f,-.09f),new Vector3(width,.045f,.12f));
            model.Box(m.Stone,p+new Vector3(0,-height/2-.1f,-.16f),new Vector3(width+.4f,.18f,.48f));
            model.Box(m.Stone,p+new Vector3(0,height/2+.12f,-.04f),new Vector3(width+.35f,.16f,.32f));
            if (!shutters) return;
            foreach (float side in new[] {-1f,1f})
            {
                float x=side*(width/2+.39f);
                model.Box(m.Wood,p+new Vector3(x,0,-.07f),new Vector3(.48f,height,.09f));
                for (float y=-height/2+.1f;y<height/2;y+=.13f)
                    model.Box(m.Metal,p+new Vector3(x,y,-.125f),new Vector3(.42f,.035f,.045f));
            }
        }
        void Door(RainyModel model,Vector3 p,float width,float height,bool open)
        {
            foreach (float x in new[] {-width/2-.07f,width/2+.07f}) model.Box(m.Stone,p+new Vector3(x,height/2,-.12f),new Vector3(.14f,height+.1f,.45f));
            model.Box(m.Stone,p+new Vector3(0,height+.08f,-.13f),new Vector3(width+.4f,.18f,.5f));
            if (open)
            {
                if(interactiveDoor)return;
                model.Box(m.Wood,p+new Vector3(-width/2+.05f,height/2,.48f),new Vector3(.1f,height,.95f),true);
                return;
            }
            model.Box(m.Wood,p+new Vector3(0,height/2,.035f),new Vector3(width-.1f,height,.12f),true);
            model.Box(m.Glass,p+new Vector3(0,height*.67f,-.035f),new Vector3(width-.34f,height*.38f,.03f));
            model.Part(m.Metal).Beam(p+new Vector3(width*.3f,.95f,-.12f),p+new Vector3(width*.3f,1.15f,-.12f),.02f);
        }
        void Cornice(RainyModel model,float w,float z,float y,float depth)
        {
            model.Box(m.Stone,new Vector3(0,y,z-.08f),new Vector3(w+.15f,.12f,.32f));
            model.Box(m.Stone,new Vector3(0,y+.12f,z-depth),new Vector3(w+.4f,.12f,.28f+depth));
        }
        void Balcony(RainyModel model,Vector3 p,float width)
        {
            model.Box(m.Stone,p+new Vector3(0,-.05f,0),new Vector3(width,.12f,.65f));
            var iron=model.Part(m.Metal);
            iron.Beam(p+new Vector3(-width/2,.9f,-.25f),p+new Vector3(width/2,.9f,-.25f),.025f);
            for (float x=-width/2;x<=width/2;x+=.16f) iron.Beam(p+new Vector3(x,0,-.25f),p+new Vector3(x,.9f,-.25f),.012f);
        }
        void ArchSurround(RainyModel model,Vector3 p,float radius,float thickness)
        {
            for (int i=0;i<12;i++)
            {
                float a=i*Mathf.PI/12,b=(i+1)*Mathf.PI/12;
                Vector3 q0=p+new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,-.1f);
                Vector3 q1=p+new Vector3(Mathf.Cos(b)*radius,Mathf.Sin(b)*radius,-.1f);
                Vector3 q2=p+new Vector3(Mathf.Cos(b)*(radius+thickness),Mathf.Sin(b)*(radius+thickness),-.1f);
                Vector3 q3=p+new Vector3(Mathf.Cos(a)*(radius+thickness),Mathf.Sin(a)*(radius+thickness),-.1f);
                model.Part(m.Stone).Quad(q0,q1,q2,q3);
            }
        }
        void Roof(RainyModel model,RainyBuildingData b,float w,float d,float h)
        {
            float x=w/2+.35f,z=d/2+.35f;
            var roof=model.Part(m.Roof);
            if (b.roof=="parapet")
            {
                model.Box(m.Roof,new Vector3(0,h+.15f,0),new Vector3(w,.1f,d));
                model.Box(m.Stone,new Vector3(0,h+.5f,-z+.2f),new Vector3(w+.4f,.6f,.3f));
            }
            else if (b.roof=="gable")
            {
                roof.Quad(new Vector3(-x,h,-z),new Vector3(-x,h,z),new Vector3(0,h+2.8f,z),new Vector3(0,h+2.8f,-z));
                roof.Quad(new Vector3(0,h+2.8f,-z),new Vector3(0,h+2.8f,z),new Vector3(x,h,z),new Vector3(x,h,-z));
                model.Part(m.Plaster).Triangle(new Vector3(-x,h,-z),new Vector3(0,h+2.8f,-z),new Vector3(x,h,-z));
                model.Part(m.Plaster).Triangle(new Vector3(x,h,z),new Vector3(0,h+2.8f,z),new Vector3(-x,h,z));
                model.Part(m.Metal).Beam(new Vector3(0,h+2.84f,-z),new Vector3(0,h+2.84f,z),.06f);
            }
            else
            {
                float inner=b.roof=="mansard"?.65f:0;
                float y1=h+(b.roof=="mansard"?1.65f:2.0f);
                float inset=b.roof=="mansard"?.85f:x;
                Vector3 a=new Vector3(-x,h,-z),bb=new Vector3(x,h,-z),c=new Vector3(x,h,z),dd=new Vector3(-x,h,z);
                Vector3 e=new Vector3(-x+inset,y1,-z+1.0f),f=new Vector3(x-inset,y1,-z+1),g=new Vector3(x-inset,y1,z-1),j=new Vector3(-x+inset,y1,z-1);
                roof.Quad(a,e,f,bb);roof.Quad(bb,f,g,c);roof.Quad(c,g,j,dd);roof.Quad(dd,j,e,a);
                if (inner>0)
                {
                    roof.Quad(e,j,new Vector3(0,y1+.75f,z-1),new Vector3(0,y1+.75f,-z+1));
                    roof.Quad(new Vector3(0,y1+.75f,-z+1),new Vector3(0,y1+.75f,z-1),g,f);
                    for (int i=-1;i<=1;i++) Dormer(model,new Vector3(i*w*.29f,h+.75f,-z+.5f));
                }
            }
            model.Box(m.Stone,new Vector3(-w*.3f,h+1.8f,1),new Vector3(.7f,2.7f,.9f));
            model.Box(m.Stone,new Vector3(-w*.3f,h+3.2f,1),new Vector3(.95f,.18f,1.1f));
            model.Part(m.Metal).Lathe(new[] {new Vector2(.12f,0),new Vector2(.12f,.45f),new Vector2(.18f,.48f)},new Vector3(-w*.3f,h+3.3f,1));
        }
        void Dormer(RainyModel model,Vector3 p)
        {
            model.Box(m.Plaster,p,new Vector3(1.15f,1.05f,.65f));
            Window(model,p+new Vector3(0,0,-.37f),.68f,.75f,false,false);
            model.Part(m.Roof).Quad(p+new Vector3(-.75f,.5f,-.65f),p+new Vector3(-.75f,.5f,.5f),p+new Vector3(0,.95f,.5f),p+new Vector3(0,.95f,-.65f));
            model.Part(m.Roof).Quad(p+new Vector3(0,.95f,-.65f),p+new Vector3(0,.95f,.5f),p+new Vector3(.75f,.5f,.5f),p+new Vector3(.75f,.5f,-.65f));
        }
        void Awning(RainyModel model,float width,float front)
        {
            float half=width/2-.12f;
            int segments=24;
            for (int i=0;i<segments;i++)
            {
                float x0=-half+2*half*i/segments,x1=-half+2*half*(i+1)/segments;
                float fold0=Mathf.Sin(i*Mathf.PI*.75f)*.025f,fold1=Mathf.Sin((i+1)*Mathf.PI*.75f)*.025f;
                model.Part(m.Awning).Quad(new Vector3(x0,3.25f+fold0,front-.12f),new Vector3(x0,2.95f+fold0,front-2.05f),new Vector3(x1,2.95f+fold1,front-2.05f),new Vector3(x1,3.25f+fold1,front-.12f));
                float bottom0=2.68f-Mathf.Abs(Mathf.Sin(i*Mathf.PI/3))*.05f,bottom1=2.68f-Mathf.Abs(Mathf.Sin((i+1)*Mathf.PI/3))*.05f;
                model.Part(m.Awning).Quad(new Vector3(x0,bottom0,front-2.05f),new Vector3(x0,2.97f+fold0,front-2.05f),new Vector3(x1,2.97f+fold1,front-2.05f),new Vector3(x1,bottom1,front-2.05f));
            }
            model.Collider("RainShelter",new Vector3(0,3.1f,front-1.0f),new Vector3(width,.18f,2.2f));
            foreach (float x in new[] {-half+.1f,half-.1f}) model.Part(m.Metal).Beam(new Vector3(x,2.75f,front),new Vector3(x,2.93f,front-2),.025f);
            // 书本图形吊牌由实体铁艺支架承载，不显示地点功能名称。
            var iron=model.Part(m.Metal);
            float sx=half-.25f;
            iron.Beam(new Vector3(sx,3.75f,front-.1f),new Vector3(sx,3.75f,front-1.35f),.025f);
            foreach (float z in new[] {front-.65f,front-1.2f}) iron.Beam(new Vector3(sx,3.75f,z),new Vector3(sx,3.25f,z),.012f);
            model.Box(m.Wood,new Vector3(sx,3.25f,front-.92f),new Vector3(.08f,.65f,.9f));
            var brass=model.Part(m.Stone);
            brass.Box(new Vector3(sx+.055f,3.25f,front-.92f),new Vector3(.025f,.35f,.5f));
            iron.Beam(new Vector3(sx+.08f,3.05f,front-.92f),new Vector3(sx+.08f,3.45f,front-.92f),.015f);
        }
        void BookshopInterior(RainyModel model,float front,float width)
        {
            model.Box(m.Wood,new Vector3(0,1.7f,front+4.0f),new Vector3(width,3.4f,.2f),true);
            model.Box(m.Wood,new Vector3(0,.055f,front+2),new Vector3(width,.1f,4),true,8);
            foreach (float x in new[] {-2.0f,.3f,2.6f}) Bookcase(model,new Vector3(x,0,front+3.7f),1.9f,2.9f);
            Bookcase(model,new Vector3(width/2+.45f,0,front-1.1f),.85f,1.35f);
            Bookcase(model,new Vector3(width/2-.6f,0,front-.9f),.85f,1.15f);
            model.Box(m.Wood,new Vector3(.65f,.56f,front+.4f),new Vector3(4.2f,.15f,.7f));
            foreach (float x in new[] {-1f,2.1f})
            {
                var p=new Vector3(x,.65f,front+.5f);
                model.Part(m.Metal).Lathe(new[] {new Vector2(.18f,0),new Vector2(.13f,.05f),new Vector2(.035f,.08f),new Vector2(.025f,.6f)},p);
                model.Part(m.Paper).Lathe(new[] {new Vector2(.30f,.56f),new Vector2(.17f,.98f),new Vector2(.15f,1.01f)},p,24);
                Light(model.Root,p+new Vector3(0,.65f,0),new Color(1,.72f,.43f),2.5f,3.8f,"WindowTableLamp");
            }
            Light(model.Root,new Vector3(0,2.6f,front+2),new Color(1,.76f,.5f),3.5f,6,"BookshopCeilingLight");
        }
        void ShallowRoom(RainyModel model,float front,float width,string style)
        {
            model.Box(m.Wood,new Vector3(0,1.6f,front+1.1f),new Vector3(width,3.2f,.12f));
            if (style=="inn")
            {
                model.Box(m.Wood,new Vector3(width*.3f,.55f,front+.55f),new Vector3(1.5f,1.1f,.4f));
                Light(model.Root,new Vector3(width*.3f,2.6f,front+.5f),new Color(1,.73f,.46f),1.6f,4,"HallLamp");
            }
            if (style=="photo")
                foreach (float x in new[] {-width*.3f,width*.3f})
                {
                    model.Box(m.Paper,new Vector3(x,1.65f,front+.3f),new Vector3(.9f,1.1f,.04f));
                    model.Box(m.Metal,new Vector3(x,.9f,front+.22f),new Vector3(.4f,.25f,.25f));
                    model.Part(m.Metal).Beam(new Vector3(x,.9f,front+.15f),new Vector3(x,.9f,front-.06f),.1f);
                }
        }
        void Bookcase(RainyModel model,Vector3 p,float width,float height)
        {
            model.Box(m.Wood,p+new Vector3(0,height/2,.15f),new Vector3(width,height,.09f));
            foreach (float x in new[] {-width/2,width/2}) model.Box(m.Wood,p+new Vector3(x,height/2,0),new Vector3(.07f,height,.4f));
            for (float y=.08f;y<height;y+=.46f)
            {
                model.Box(m.Wood,p+new Vector3(0,y,0),new Vector3(width,.07f,.42f));
                float x=-width/2+.1f;
                while (x<width/2-.08f)
                {
                    float bookWidth=.04f+(float)random.NextDouble()*.065f,bookHeight=.24f+(float)random.NextDouble()*.12f;
                    model.Box(bookColours[random.Next(bookColours.Length)],p+new Vector3(x+bookWidth/2,y+.04f+bookHeight/2,-.04f),new Vector3(bookWidth,bookHeight,.22f));
                    x+=bookWidth+.012f;
                }
            }
        }
        public static void Light(Transform parent,Vector3 local,Color colour,float intensity,float range,string id)
        {
            var go=new GameObject(id);go.transform.SetParent(parent,false);go.transform.localPosition=local;
            var light=go.AddComponent<Light>();light.type=LightType.Point;light.color=colour;light.intensity=intensity;light.range=range;light.shadows=LightShadows.None;
        }
    }
}
