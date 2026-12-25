using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    public sealed class ItemInspection : MonoBehaviour
    {
        public ImmersiveExperience Experience;
        public bool Active=>copy!=null;
        public EvidenceRecord Record {get;private set;}
        public Transform Display=>copy==null?null:copy.transform;
        GameObject copy,original;
        Quaternion cameraRotation;
        float zoom=.7f;
        public void Begin(SceneInteraction item)
        {
            if(Active)throw new System.InvalidOperationException("已有物品正在检查。");
            var camera=Experience.Game.Player.View;
            cameraRotation=camera.transform.rotation;Record=item.Evidence;
            if(item.InspectionModel==null)throw new System.InvalidOperationException("可检查物品缺少独立模型。");
            original=item.InspectionModel.gameObject;
            copy=Instantiate(original,camera.transform,false);copy.name="Held_"+Record.Id;
            foreach(var collider in copy.GetComponentsInChildren<Collider>())collider.enabled=false;
            foreach(var interaction in copy.GetComponentsInChildren<SceneInteraction>())Destroy(interaction);
            foreach(var t in copy.GetComponentsInChildren<Transform>())t.gameObject.layer=2;
            copy.transform.localRotation=Quaternion.Euler(8,-12,0);copy.transform.localScale=Vector3.one;
            zoom=.7f;copy.transform.localPosition=new Vector3(-.12f,-.02f,zoom);
            original.SetActive(false);
            Experience.Game.SetMode(GameplayMode.Inspect);
            Experience.Sound.PlayInteraction("page");
        }
        public void Rotate(Vector2 delta)
        {
            if(!Active)return;
            copy.transform.Rotate(Vector3.up,-delta.x*.45f,Space.World);
            copy.transform.Rotate(Experience.Game.Player.View.transform.right,delta.y*.45f,Space.World);
        }
        public void Zoom(float amount)
        {
            if(!Active)return;zoom=Mathf.Clamp(zoom-amount,.4f,1.1f);
            copy.transform.localPosition=new Vector3(-.12f,-.02f,zoom);
        }
        void Update()
        {
            if(!Active||Experience.Game.Mode!=GameplayMode.Inspect)return;
            var mouse=Mouse.current;if(mouse==null)return;
            var hud=Experience.GetComponent<ImmersiveHUD>();
            if(hud.PointerOverInspectionCard(mouse.position.ReadValue()))return;
            if(mouse.leftButton.isPressed)Rotate(mouse.delta.ReadValue());
            Zoom(mouse.scroll.ReadValue().y*.001f);
        }
        public void End()
        {
            if(!Active)return;
            var record=Record;Destroy(copy);copy=null;original.SetActive(true);original=null;
            Experience.Game.Player.View.transform.rotation=cameraRotation;
            Experience.AddEvidence(record);
            Experience.Game.SetMode(GameplayMode.Explore);
            Experience.Sound.PlayInteraction("page");
            if(record.Id=="archive_final")Experience.Game.Complete();
        }
        public void CancelForLoad()
        {
            if(copy!=null)Destroy(copy);copy=null;
            if(original!=null)original.SetActive(true);original=null;Record=null;
        }
    }
}
