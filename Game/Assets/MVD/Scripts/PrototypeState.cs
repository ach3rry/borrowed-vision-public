using System;

namespace Group9.MVD
{
    public enum PerspectiveId { Reality, StationMaster, Archivist }
    public enum GameplayMode { Explore, Dialogue, Journal, Pause, Complete, Inspect, Read, VisionSelect, Transition, Settings, Photo }

    [Serializable]
    public sealed class PrototypeState
    {
        public PerspectiveId ActivePerspective;
        public bool UnlockedStationMaster, UnlockedArchivist;
        public bool ClueACollected, ClueBCollected, ArchiveDoorOpen, DemoCompleted;
        public bool EastCheckpoint;
        public bool Unlocked(PerspectiveId id) => id == PerspectiveId.Reality ||
            (id == PerspectiveId.StationMaster ? UnlockedStationMaster : UnlockedArchivist);
    }
}
