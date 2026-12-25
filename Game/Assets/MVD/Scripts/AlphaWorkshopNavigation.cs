using UnityEngine;
using UnityEngine.SceneManagement;

namespace Group9.MVD
{
    public static class AlphaWorkshopNavigation
    {
        public const string Phone = "RotaryPhoneWorkshop";
        public const string Panel = "GridLineWorkshop";
        public const string Piano = "PianoBassPractice";

        public static bool Available => Debug.isDebugBuild && Application.CanStreamedLevelBeLoaded(Phone)
            && Application.CanStreamedLevelBeLoaded(Panel) && Application.CanStreamedLevelBeLoaded(Piano);

        public static void OpenPhone() => SceneManager.LoadScene(Phone);

        public static void Attach(Transform parent)
        {
            if (!Available) return;
            var current = SceneManager.GetActiveScene().name;
            AddButton(parent, "Title", "标题", 64, current);
            AddButton(parent, Phone, "电话", 169, current);
            AddButton(parent, Panel, "连线", 274, current);
            AddButton(parent, Piano, "钢琴", 379, current);
        }

        static void AddButton(Transform parent, string scene, string label, float x, string current)
        {
            var button = BVUi.Btn(parent, "Workshop_" + scene, null, null, label, 20,
                BVUi.Hex("#DED7C7"), BVUi.Hex("#343937"));
            BVUi.Place((RectTransform)button.transform, new Vector2(0, 1),
                new Vector2(96, 38), new Vector2(x, -30));
            button.interactable = scene != current;
            button.onClick.AddListener(() => SceneManager.LoadScene(scene));
        }
    }
}
