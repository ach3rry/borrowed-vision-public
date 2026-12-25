using UnityEngine;

namespace Group9.MVD
{
    public interface IInteractable
    {
        string Prompt { get; }
        void Interact();
    }
    public enum InteractionKind { StationMaster, Archivist, ClueA, ClueB, Door, Notice }

    public sealed class WorldInteractable : MonoBehaviour, IInteractable
    {
        public PrototypeGameManager Game;
        public InteractionKind Kind;
        public string Caption;
        [TextArea] public string Content;
        public string Prompt => Caption;
        public void Interact()
        {
            if (Game.Mode != GameplayMode.Explore) return;
            switch (Kind)
            {
                case InteractionKind.StationMaster: Game.BeginDialogue("station_master"); break;
                case InteractionKind.Archivist: Game.BeginDialogue("archivist"); break;
                case InteractionKind.ClueA: Game.CollectClue("clue_a"); break;
                case InteractionKind.ClueB: Game.CollectClue("clue_b"); break;
                case InteractionKind.Door: Game.TryOpenArchiveDoor(); break;
                case InteractionKind.Notice: Game.Notify(Content); break;
            }
        }
    }
}
