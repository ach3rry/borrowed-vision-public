using UnityEngine;

namespace Group9.MVD
{
    public enum SceneAction { Read,Inspect,BookDoor,ArchiveDoor,Radio,Drawer,MemoryMark }
    public sealed class SceneInteraction : MonoBehaviour,IInteractable
    {
        public ImmersiveExperience Experience;
        public SceneAction Action;
        public EvidenceRecord Evidence;
        public Transform InspectionModel;
        public string Caption;
        public string Prompt=>Caption;
        public void Interact()
        {
            if(Experience.Game.Mode!=GameplayMode.Explore||Experience.Game.Perspectives.Busy)return;
            Experience.Use(this);
        }
    }
}
