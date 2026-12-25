using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 地下酒馆的环境声（S09.ES01/02/03/04）：房间底噪循环、滴水点声源、木地板偶发吱响、开门吱呀。
    /// 只负责场景里的声源与随机事件；分组、混音、遮挡交给现有 SpatialSoundscape / AudioMixer。
    /// </summary>
    public sealed class TavernAmbience : MonoBehaviour
    {
        [Header("片段（S09.ES01/02/03/04）")]
        public AudioClip RoomTone;
        public AudioClip Drip;
        public AudioClip FloorCreak;
        public AudioClip DoorCreak;

        [Header("音量（相对）")]
        [Range(0f, 1f)] public float ToneVolume = .42f;
        [Range(0f, 1f)] public float DripVolume = .55f;
        [Range(0f, 1f)] public float CreakVolume = .30f;

        [Header("滴水位置（2–3 处管道/潮湿角落）")]
        public Vector3[] DripPoints = new Vector3[0];

        [Header("随机间隔（秒）")]
        public Vector2 DripEvery = new Vector2(4f, 11f);
        public Vector2 CreakEvery = new Vector2(26f, 62f);

        AudioSource tone;
        readonly List<AudioSource> drips = new();
        AudioSource creaks;
        float nextDrip, nextCreak;
        int hookedDoors;
        readonly List<SwingDoor> polled = new();
        readonly List<bool> polledOpen = new();

        public bool TonePlaying => tone != null && tone.isPlaying;
        public int HookedDoors => hookedDoors;
        public AudioSource Tone => tone;

        void Awake()
        {
            tone = NewSource("Room tone", false);
            tone.loop = true;
            tone.clip = RoomTone;
            tone.volume = ToneVolume;
            creaks = NewSource("Floor creak", false);
            for (int i = 0; i < Mathf.Max(1, DripPoints.Length); i++)
            {
                var source = NewSource("Drip " + i, true);
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 1.2f;
                source.maxDistance = 9f;
                // 本地坐标：整个酒馆模块平移/旋转（T1013）时声源跟着走。
                source.transform.localPosition = DripPoints.Length > 0 ? DripPoints[i] : Vector3.zero;
                drips.Add(source);
            }
            nextDrip = Time.time + Random.Range(DripEvery.x, DripEvery.y);
            nextCreak = Time.time + Random.Range(CreakEvery.x, CreakEvery.y);
        }

        void Start()
        {
            if (RoomTone && ToneVolume > 0f) tone.Play();
            // 三种门各自的通知方式不同：HouseDoor/TavernDoor 有事件，SwingDoor 只有 IsOpen，轮询兜底。
            foreach (var door in FindObjectsByType<TavernDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                door.OnOpenChanged.AddListener(open => { if (open) PlayDoorAt(door.transform.position); });
                hookedDoors++;
            }
            foreach (var door in FindObjectsByType<SwingDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                polled.Add(door);
                polledOpen.Add(door.IsOpen);
                hookedDoors++;
            }
        }

        void Update()
        {
            if (Drip && DripVolume > 0f && Time.time >= nextDrip)
            {
                nextDrip = Time.time + Random.Range(DripEvery.x, DripEvery.y);
                var source = drips[Random.Range(0, drips.Count)];
                source.pitch = Random.Range(.92f, 1.08f);
                source.PlayOneShot(Drip, DripVolume);
            }
            for (int i = 0; i < polled.Count; i++)
            {
                bool open = polled[i] && polled[i].IsOpen;
                if (open && !polledOpen[i]) PlayDoorAt(polled[i].transform.position);
                polledOpen[i] = open;
            }
            if (FloorCreak && CreakVolume > 0f && Time.time >= nextCreak)
            {
                nextCreak = Time.time + Random.Range(CreakEvery.x, CreakEvery.y);
                creaks.pitch = Random.Range(.94f, 1.05f);
                creaks.PlayOneShot(FloorCreak, CreakVolume);
            }
        }

        void PlayDoorAt(Vector3 position)
        {
            if (!DoorCreak) return;
            var source = NewSource("Door creak", true);
            source.spatialBlend = 1f;
            source.minDistance = 1.5f;
            source.maxDistance = 12f;
            source.transform.position = position + Vector3.up;
            // 12-19 用户：一直有吱呀声。S09.ES04 原片长 23.8 秒，旧代码每扇 HouseDoor 打开都整段播，
            // 在屋里/换日反复叠成持续吱呀。现在只给酒馆门用，且只取开头约 1.1 秒、音量降到 0.22。
            source.clip = DoorCreak;
            source.volume = .22f;
            source.Play();
            Destroy(source.gameObject, 1.3f);
        }

        AudioSource NewSource(string name, bool child)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }
    }
}
