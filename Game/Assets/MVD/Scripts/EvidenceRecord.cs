using UnityEngine;

namespace Group9.MVD
{
    [CreateAssetMenu(menuName="Borrowed Vision/Evidence")]
    public sealed class EvidenceRecord : ScriptableObject
    {
        public string Id,Title,Source,Place;
        [TextArea(3,8)] public string Body;
        public bool Contradiction;
    }
}
