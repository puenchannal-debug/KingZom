using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CastleDefense
{
    /// ชนิดเสียงในเกม (หนึ่งชนิดมีได้หลายไฟล์ -> สุ่มเล่น)
    public enum Sfx
    {
        Slash, ArrowShoot, Explode, ZombieDie, ZombieGroan, SoldierDie,
        DoorHit, DoorOpen, DoorRepair, Buy, UiClick, Skill, Bell, WaveStart, Win, Lose
    }

    /// ระบบเสียงกลาง: สร้างตัวเองอัตโนมัติ ไม่ต้องวางในซีน
    /// - SfxManager.Play(Sfx.Slash) -> สุ่มไฟล์ slash_1 / slash_2 / slash_3 มาเล่น
    /// - BGM: หน้าเลือกด่าน = bgm_menu (BGM5) / ระหว่างเล่น = bgm_game (BGM 1) ดังแค่ musicVolume (0.25)
    /// - เสียงที่ยาวเกิน (กระดิ่ง / สกิล / wave ใหม่) เล่นแค่ช่วงต้นแล้วค่อยๆ เบาลงจนหาย
    /// ไฟล์เสียงอยู่ที่ Assets/Resources/CastleDefense/Audio/
    public class SfxManager : MonoBehaviour
    {
        public static SfxManager Instance { get; private set; }

        [Range(0f, 1f)] public float sfxVolume = 1f;
        [Range(0f, 1f)] public float musicVolume = 0.25f;
        [Tooltip("เสียงคำรามของซอมบี้ สุ่มทุกๆ กี่วินาที (ต่ำสุด-สูงสุด)")]
        public Vector2 groanInterval = new Vector2(4f, 8f);

        const string Dir = "CastleDefense/Audio/";
        const int Voices = 24;

        class Def
        {
            public string[] files; public float volume; public float minGap; public float maxLen;
            public AudioClip[] clips; public float lastTime = -99f; public int lastIndex = -1;
            public Def(float volume, float minGap, float maxLen, params string[] files)
            { this.volume = volume; this.minGap = minGap; this.maxLen = maxLen; this.files = files; }
        }

        // ระดับเสียง / ห่างกันอย่างน้อยกี่วินาที (กันดังรัว) / เล่นยาวสุดกี่วินาที (0 = เต็มไฟล์)
        readonly Dictionary<Sfx, Def> defs = new Dictionary<Sfx, Def>
        {
            { Sfx.Slash,       new Def(0.55f, 0.07f, 0f,   "slash_1", "slash_2", "slash_3") },
            { Sfx.ArrowShoot,  new Def(0.45f, 0.06f, 0f,   "arrow_shoot") },
            { Sfx.Explode,     new Def(0.9f,  0.08f, 0f,   "explode_1", "explode_2") },
            { Sfx.ZombieDie,   new Def(0.6f,  0.06f, 0f,   "zombie_die") },
            { Sfx.ZombieGroan, new Def(0.45f, 1f,    0f,   "zombie_groan") },
            { Sfx.SoldierDie,  new Def(0.8f,  0.15f, 0f,   "soldier_die") },
            { Sfx.DoorHit,     new Def(0.6f,  0.7f,  0f,   "door_hit") },
            { Sfx.DoorOpen,    new Def(0.8f,  0.1f,  0f,   "door_open_1", "door_open_2") },
            { Sfx.DoorRepair,  new Def(0.9f,  0.1f,  0f,   "door_repair_2") }, // ใช้ซ่อมประตู 2 เสียงเดียว
            { Sfx.Buy,         new Def(0.8f,  0.05f, 0f,   "buy_1") }, // ใช้ซื้ออันแรกเสียงเดียว
            { Sfx.UiClick,     new Def(0.7f,  0.05f, 0f,   "ui_2") }, // ใช้ UI2 เสียงเดียว
            { Sfx.Skill,       new Def(0.9f,  0.1f,  2.5f, "skill") },
            { Sfx.Bell,        new Def(0.9f,  0.1f,  2.5f, "bell") },
            { Sfx.WaveStart,   new Def(0.9f,  0.5f,  2.5f, "wave_start") },
            { Sfx.Win,         new Def(1f,    1f,    0f,   "win_3") }, // ใช้ชนะ 3 เสียงเดียว
            { Sfx.Lose,        new Def(1f,    1f,    0f,   "lose_1") }, // ใช้แพ้อันแรกเสียงเดียว
        };

        // เสียงที่เกิดจากการกดปุ่มแล้ว -> เฟรมนั้นไม่ต้องเล่นเสียงคลิก UI ซ้อน
        static readonly HashSet<Sfx> ActionSounds = new HashSet<Sfx>
        { Sfx.Buy, Sfx.DoorOpen, Sfx.DoorRepair, Sfx.Skill, Sfx.Bell };

        AudioSource[] pool;
        float[] startedAt;
        AudioSource music;
        AudioClip menuClip, gameClip;
        float musicFade;
        float nextGroan;
        int lastActionFrame = -1;
        readonly List<RaycastResult> hits = new List<RaycastResult>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("SfxManager");
            DontDestroyOnLoad(go);
            go.AddComponent<SfxManager>();
        }

        /// เล่นเสียง (สุ่มไฟล์ถ้ามีหลายไฟล์) — เรียกได้จากทุกที่ ไม่มี SfxManager ก็ไม่พัง
        public static void Play(Sfx s, float volumeScale = 1f)
        {
            if (Instance != null) Instance.PlayInternal(s, volumeScale);
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            foreach (var d in defs.Values)
            {
                var list = new List<AudioClip>();
                foreach (var f in d.files)
                {
                    var c = Resources.Load<AudioClip>(Dir + f);
                    if (c != null) list.Add(c); else Debug.LogWarning("SfxManager: ไม่เจอไฟล์เสียง " + Dir + f);
                }
                d.clips = list.ToArray();
            }

            pool = new AudioSource[Voices];
            startedAt = new float[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var a = gameObject.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 0f; // เกมมุมบน: เสียง 2D ดังเท่ากันทั้งจอ
                pool[i] = a;
            }

            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.spatialBlend = 0f;
            music.priority = 0;
            menuClip = Resources.Load<AudioClip>(Dir + "bgm_menu");
            gameClip = Resources.Load<AudioClip>(Dir + "bgm_game");
            nextGroan = Time.unscaledTime + Random.Range(groanInterval.x, groanInterval.y);
        }

        void PlayInternal(Sfx s, float volumeScale)
        {
            if (!defs.TryGetValue(s, out var d) || d.clips == null || d.clips.Length == 0) return;
            float now = Time.unscaledTime;
            if (now - d.lastTime < d.minGap) return;
            d.lastTime = now;
            if (ActionSounds.Contains(s)) lastActionFrame = Time.frameCount;

            // สุ่มไฟล์ (ถ้ามีหลายไฟล์ จะไม่ซ้ำไฟล์เดิมติดกัน)
            int idx = Random.Range(0, d.clips.Length);
            if (d.clips.Length > 1 && idx == d.lastIndex) idx = (idx + 1 + Random.Range(0, d.clips.Length - 1)) % d.clips.Length;
            d.lastIndex = idx;

            var src = FreeVoice();
            src.Stop();
            src.clip = d.clips[idx];
            src.volume = d.volume * volumeScale * sfxVolume;
            src.pitch = Random.Range(0.95f, 1.05f); // เพี้ยนนิดๆ ฟังไม่ซ้ำ
            src.Play();
            if (d.maxLen > 0f && src.clip.length > d.maxLen) StartCoroutine(FadeOut(src, src.clip, d.maxLen, 0.6f));
        }

        AudioSource FreeVoice()
        {
            int oldest = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                if (!pool[i].isPlaying) { startedAt[i] = Time.unscaledTime; return pool[i]; }
                if (startedAt[i] < startedAt[oldest]) oldest = i;
            }
            startedAt[oldest] = Time.unscaledTime; // เต็มทุกช่อง -> ตัดเสียงที่เล่นนานสุดทิ้ง
            return pool[oldest];
        }

        /// เล่นถึงวินาทีที่ keep แล้วค่อยๆ เบาลงภายใน fade วินาที
        IEnumerator FadeOut(AudioSource src, AudioClip clip, float keep, float fade)
        {
            float start = src.volume;
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < keep - fade)
            {
                if (src.clip != clip || !src.isPlaying) yield break;
                yield return null;
            }
            float f0 = Time.unscaledTime;
            while (Time.unscaledTime - f0 < fade)
            {
                if (src.clip != clip || !src.isPlaying) yield break;
                src.volume = start * (1f - (Time.unscaledTime - f0) / fade);
                yield return null;
            }
            if (src.clip == clip) src.Stop();
        }

        void Update()
        {
            UpdateMusic();

            // เสียงคำรามซอมบี้เป็นระยะ ตอนมีซอมบี้อยู่ในสนามและเกมไม่หยุด
            if (Time.unscaledTime >= nextGroan)
            {
                nextGroan = Time.unscaledTime + Random.Range(groanInterval.x, groanInterval.y);
                if (!GameSpeed.IsPaused && Zombie.All.Count > 0) Play(Sfx.ZombieGroan);
            }
        }

        static bool InMenu => LoadoutScreen.Instance != null && !LoadoutScreen.Instance.IsConfirmed;

        void UpdateMusic()
        {
            var want = InMenu ? menuClip : gameClip;
            float dt = Time.unscaledDeltaTime;
            if (want == null) { musicFade = Mathf.Max(0f, musicFade - dt * 2f); }
            else if (music.clip != want)
            {
                // ค่อยๆ เบาเพลงเก่าลงก่อน แล้วค่อยเปลี่ยนเพลง
                musicFade -= dt * 2f;
                if (musicFade <= 0f || !music.isPlaying)
                {
                    musicFade = 0f;
                    music.clip = want;
                    music.Play();
                }
            }
            else musicFade = Mathf.Min(1f, musicFade + dt * 1f);
            music.volume = musicVolume * musicFade;
        }

        // เสียงคลิกปุ่ม UI: ปล่อยเมาส์บนปุ่มที่กดได้ และเฟรมนั้นยังไม่มีเสียงอื่นจากปุ่ม (เช่น ซื้อ)
        void LateUpdate()
        {
            var m = Mouse.current;
            if (m == null || !m.leftButton.wasReleasedThisFrame) return;
            if (lastActionFrame == Time.frameCount) return;
            if (OverButton(m.position.ReadValue())) Play(Sfx.UiClick);
        }

        bool OverButton(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            hits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = screenPos }, hits);
            if (hits.Count == 0) return false;
            var sel = hits[0].gameObject.GetComponentInParent<Selectable>();
            return sel != null && sel.IsInteractable();
        }
    }
}
