using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    public enum ZombieType { Normal, Bomber, Tank }

    /// ระบบ Wave (ผู้จัดการปล่อยซอมบี้)
    /// - แต่ละด่านมีใบสั่ง WaveDef[] (Array) เช่น ด่าน 1 = introWaves 3 wave
    /// - ปล่อยครบทุก wave และซอมบี้ตายหมด = ชนะ
    /// - เคลียร์ wave แล้ว (ยังไม่จบด่าน) -> OnWaveCleared -> แผงรางวัลเลือก 1 ใน 2
    /// - ระหว่างนับถอยหลัง: UpcomingGates = ประตูที่ wave ถัดไปจะออก (ไอคอน "!") และกด CallWaveNow เพื่อเริ่มก่อนได้เงินโบนัส
    ///
    /// Data Structure ที่ใช้ในไฟล์นี้:
    ///   Array      lanes (ZombieLane[]), WaveDef[] ของแต่ละด่าน, เส้นทาง Vector3[]   -> จำนวนตายตัว
    ///   Dictionary pathOf      : จุดเกิด -> ทางเดินไปปราสาท                 -> หาทางจากจุดเกิดได้ทันที
    ///   Dictionary aliveByWave : เลข wave -> ซอมบี้ที่ยังไม่ตาย              -> นับแยกแต่ละ wave
    ///   HashSet    fullySpawned: wave ที่ปล่อยครบแล้ว                        -> ไม่ซ้ำ ถาม Contains() ได้ทันที
    ///   Queue      ลำดับซอมบี้ที่รอปล่อยใน wave                               -> ใครเข้าคิวก่อนได้ออกก่อน
    ///   List       UpcomingGates : ประตูที่ wave ถัดไปจะออก                  -> จำนวนเปลี่ยนทุก wave
    public class WaveManager : MonoBehaviour
    {
        [Header("Nodes")]
        [Tooltip("จุดเกิด 3 ทาง: กลาง / ซ้าย / ขวา (ตามลำดับนี้)")]
        public ZombieLane[] lanes;
        public PathNode castleNode;

        [Header("Zombie")]
        [Tooltip("Prefab ซอมบี้ (สร้างได้จาก Tools > Castle Defense > Create Unit Prefabs) ว่างไว้ = ใช้ capsule สีเขียว")]
        public Zombie zombiePrefab;
        [Tooltip("Prefab ซอมบี้ Bomber (โมเดลของตัวเอง) ว่างไว้ = ใช้ prefab ซอมบี้ + ย้อมสี")]
        public Zombie bomberZombiePrefab;
        [Tooltip("Prefab ซอมบี้ Tank (โมเดลของตัวเอง) ว่างไว้ = ใช้ prefab ซอมบี้ + ย้อมสี")]
        public Zombie tankZombiePrefab;
        [Tooltip("ยกตัวละครขึ้นจากพื้น (prefab ที่สร้างจากเมนูตั้งเท้าไว้ที่ 0 แล้ว)")]
        public float unitHeightOffset = 0f;
        [Tooltip("ขนาดซอมบี้ (0.5 = ครึ่งหนึ่งของ prefab)")]
        [Min(0.05f)] public float unitScale = 0.5f;

        [Header("Normal (ซอมบี้ธรรมดา)")]
        [Tooltip("คูณเลือดจาก prefab (2 = เก่งขึ้นเท่าตัว)")]
        [Min(0.1f)] public float zombieHpMultiplier = 2f;
        [Tooltip("คูณดาเมจจาก prefab")]
        [Min(0.1f)] public float zombieDamageMultiplier = 2f;
        [Min(0)] public int normalGold = 6;

        [Header("Bomber (ระเบิดประตู)")]
        [Min(1f)] public float bomberHP = 80f;
        [Min(0)] public int bomberGold = 10;
        public Color bomberColor = new Color(1f, 0.35f, 0.1f);

        [Header("Tank (ช้า เลือดเยอะ)")]
        [Min(1f)] public float tankHP = 350f;
        [Tooltip("ตีเบาเท่าซอมบี้ธรรมดา (ถึกอย่างเดียว)")]
        [Min(0f)] public float tankHitDamage = 20f;
        [Tooltip("ตีช้ากว่าซอมบี้ธรรมดา (ครั้ง/วินาที)")]
        [Min(0.1f)] public float tankAttackRate = 0.6f;
        [Tooltip("ช้ากว่าซอมบี้ธรรมดา 30% (2.5 x 0.7)")]
        [Min(0.1f)] public float tankMoveSpeed = 1.75f;
        [Min(0)] public int tankReward = 12;
        [Tooltip("ขนาดเทียบกับซอมบี้ธรรมดา")]
        [Min(0.1f)] public float tankSize = 1.5f;
        public Color tankColor = new Color(0.25f, 0.55f, 1f);

        [Header("Level 1 (Introduction)")]
        public WaveDef[] introWaves = DefaultIntro();

        // ชื่อตัวแปรคงเดิมเพื่อเก็บค่าที่ตั้งไว้ในซีน: levelOne = ด่าน 2 / levelTwoWaves = ด่าน 3
        [Header("Level 2 (เดิมคือด่าน 1)")]
        public WaveDef[] levelOne = DefaultLevel1();

        [Header("Level 3 (เดิมคือด่าน 2)")]
        public WaveDef[] levelTwoWaves = DefaultLevel2();
        [Header("Level 4 (แมพใหม่ 4 จุดเกิด)")]
        public WaveDef[] level4Waves = DefaultLevel4();
        [Header("Level 5 (แมพขยาย + บาร์แลก)")]
        public WaveDef[] level5Waves = DefaultLevel5();
        [Tooltip("ประตูละไม่เกินกี่ตัวต่อรอบ")]
        [Min(1)] public int groupSize = 4;

        [Header("Timing (วินาที)")]
        [Tooltip("เวลาเตรียมตัวก่อน wave แรก")]
        public float prepTime = 12f;
        [Tooltip("ปล่อยซอมบี้ของ wave ครบแล้ว นับถอยหลังกี่วิก่อน wave ถัดไปมา (ซอมบี้เก่ายังไม่ตายก็มา)")]
        public float nextWaveDelay = 40f;
        [Tooltip("ถ้าซอมบี้ตายหมดก่อน เวลาที่เหลือจะลดลงมาไม่เกินเท่านี้")]
        public float clearedWaveDelay = 10f;

        [Header("Call Wave Early")]
        [Tooltip("เงินโบนัสต่อวินาทีที่เหลือ ตอนกดเรียก wave ก่อนเวลา")]
        [Min(0)] public int callBonusPerSecond = 2;

        [Header("Bells")]
        [Tooltip("จำนวนครั้งที่กดกระดิ่งได้ต่อ wave (ใช้ร่วมกันทุกอัน)")]
        [Min(0)] public int bellUsesPerWave = 2;

        public static WaveManager Instance { get; private set; }
        /// จำนวนครั้งกดกระดิ่งที่เหลือใน wave นี้ (รวมทุกอัน)
        public int BellUsesLeft { get; private set; }

        public GameMode Mode { get; private set; }
        public int CurrentWave { get; private set; }
        /// จำนวน wave ทั้งหมดของด่านนี้
        public int TotalWaves => waves.Length;
        /// ใบสั่ง wave ของด่านที่เล่นอยู่ (โหมด Endless เลิกใช้แล้ว -> ใช้ใบสั่งด่าน 1 แทน)
        public WaveDef[] waves
        {
            get
            {
                switch (Mode)
                {
                    case GameMode.Level2: return levelOne;
                    case GameMode.Level3: return levelTwoWaves;
                    case GameMode.Level4: return level4Waves;
                    case GameMode.Level5: return level5Waves;
                    default: return introWaves;
                }
            }
        }
        public int RemainingToSpawn { get; private set; }
        public int AliveCount => Zombie.All.Count;
        public float NextWaveTimer { get; private set; }
        public bool IsCountingDown => NextWaveTimer > 0f;
        /// ประตูที่ wave ถัดไปจะออก (มีค่าเฉพาะตอนนับถอยหลัง)
        public readonly List<PathNode> UpcomingGates = new List<PathNode>();
        /// เงินที่จะได้ถ้ากดเรียก wave ตอนนี้
        public int CallBonus => IsCountingDown ? Mathf.CeilToInt(NextWaveTimer) * callBonusPerSecond : 0;

        /// เคลียร์ wave (ส่งเลข wave ที่เพิ่งผ่าน) ไม่เรียกตอน wave สุดท้ายของด่าน
        public event System.Action<int> OnWaveCleared;

        /// Dictionary: key = จุดเกิด -> value = ตำแหน่งทุกจุดที่ต้องเดินไปปราสาท (Array)
        /// ตัวอย่าง: pathOf[Spawn_Mid] = [Spawn_Mid, Junction_Mid, CastleGate_Mid, Castle]
        /// หาครั้งเดียวตอนเริ่มเกม แล้วใช้ซ้ำทุกตัวที่เกิดจากประตูเดียวกัน
        readonly Dictionary<PathNode, Vector3[]> pathOf = new Dictionary<PathNode, Vector3[]>();

        /// Dictionary: key = เลข wave -> value = ซอมบี้ของ wave นั้นที่ยังไม่ตาย
        /// ตัวอย่าง: { 1: 2, 2: 6 } = wave 1 เหลือ 2 ตัว, wave 2 เหลือ 6 ตัว (wave ซ้อนกันได้ นับแยก)
        /// ปล่อย 1 ตัว = +1 / ตาย 1 ตัว = -1
        readonly Dictionary<int, int> aliveByWave = new Dictionary<int, int>();

        /// HashSet: wave ที่ปล่อยครบแล้ว (เลขไม่ซ้ำ) ยังไม่ประกาศเคลียร์
        /// wave จะเคลียร์ได้ต้อง "ปล่อยครบแล้ว" และ "เหลือ 0 ตัว" (กันประกาศเคลียร์ตอนยังปล่อยไม่หมด)
        readonly HashSet<int> fullySpawned = new HashSet<int>();

        /// ใช้โควตากระดิ่ง 1 ครั้ง
        public bool TryUseBell()
        {
            if (BellUsesLeft <= 0) return false;
            BellUsesLeft--;
            return true;
        }

        /// ด่าน 1 (Introduction): ซอมบี้ธรรมดาอย่างเดียว 3 wave ปล่อยห่างๆ สอนเล่น
        public static WaveDef[] DefaultIntro() => new[]
        {
            //           ปกติ ระเบิด Tank  กลาง  ซ้าย   ขวา   ถี่    พักรอบ
            new WaveDef(3,  0, 0, true, false, false, 1.5f, 6f),  // ส่งทหารออกไปตี
            new WaveDef(4,  0, 0, true, false, false, 1.5f, 6f),  // ซื้อทหารเพิ่ม / ปิดประตูถ่วงเวลา
            new WaveDef(6,  0, 0, true, true,  false, 1.5f, 6f),  // แบ่งทหาร 2 ทาง / ลองตีกระดิ่ง
        };

        /// ด่าน 2 (เดิมด่าน 1): ซอมบี้ธรรมดา 3 wave แรก แล้ว Tank มาเพิ่ม 2 wave หลัง (ไม่มีซอมบี้ระเบิด)
        public static WaveDef[] DefaultLevel1() => new[]
        {
            //           ปกติ ระเบิด Tank  กลาง  ซ้าย   ขวา   ถี่    พักรอบ
            new WaveDef(4,  0, 0, true, false, false, 1.2f, 6f),  // สอนเล่น: ทางกลางทางเดียว
            new WaveDef(6,  0, 0, true, true,  false, 1.1f, 6f),  // แบ่งทหาร 2 ทาง
            new WaveDef(8,  0, 0, true, true,  true,  1.0f, 6f),  // 3 ประตู
            new WaveDef(8,  0, 1, true, true,  true,  1.0f, 6f),  // เปิดตัว Tank
            new WaveDef(10, 0, 2, true, true,  true,  0.9f, 5f),  // wave สุดท้าย
        };

        /// ด่าน 3 (เดิมด่าน 2): Tank ที่ wave 3-5 (wave 5 สองตัว) / ซอมบี้ระเบิด wave 3-5
        public static WaveDef[] DefaultLevel2() => new[]
        {
            //           ปกติ ระเบิด Tank  กลาง  ซ้าย   ขวา   ถี่    พักรอบ
            new WaveDef(6,  0, 0, true, true,  false, 1.0f, 6f),
            new WaveDef(8,  0, 0, true, false, true,  0.9f, 6f),
            new WaveDef(9,  1, 1, true, true,  true,  0.9f, 6f),
            new WaveDef(10, 1, 1, true, true,  true,  0.8f, 5f),
            new WaveDef(12, 2, 2, true, true,  true,  0.7f, 5f),
        };

        /// ด่าน 4 (แมพใหม่): จุดเกิด 4 จุด = กลาง(บนกลาง) / ซ้าย(บนซ้าย) / ขวา / extra(ล่างซ้าย)
        public static WaveDef[] DefaultLevel4() => new[]
        {
            //           ปกติ ระเบิด Tank  กลาง   ซ้าย   ขวา   ถี่    พักรอบ
            new WaveDef(5,  0, 0, false, true,  false, 1.2f, 6f),                       // บนซ้าย: ผ่านหน้าบ้านติดเชื้อ
            new WaveDef(8,  0, 0, false, true,  false, 1.0f, 6f) { fromExtra = true },  // ฝั่งซ้าย 2 ทาง
            new WaveDef(9,  0, 1, true,  false, true,  1.0f, 6f),                       // ฝั่งขวา 2 ทาง
            new WaveDef(12, 1, 1, true,  true,  true,  0.9f, 5f),
            new WaveDef(14, 2, 2, true,  true,  true,  0.8f, 5f) { fromExtra = true },  // ครบ 4 ทาง
        };

        /// ด่าน 5 (แมพขยาย 3 ทางเกิด + บาร์แลก): ยากกว่าด่าน 3 ทุก wave
        public static WaveDef[] DefaultLevel5() => new[]
        {
            //           ปกติ ระเบิด Tank  กลาง  ซ้าย   ขวา   ถี่    พักรอบ
            new WaveDef(8,  0, 0, true, true,  false, 1.0f, 6f),
            new WaveDef(10, 0, 1, true, false, true,  0.9f, 6f),
            new WaveDef(12, 1, 1, true, true,  true,  0.9f, 6f),
            new WaveDef(14, 2, 2, true, true,  true,  0.8f, 5f),
            new WaveDef(16, 2, 3, true, true,  true,  0.7f, 5f),
        };

        void Awake()
        {
            Instance = this;
            BellUsesLeft = bellUsesPerWave;
        }

        void Start()
        {
            // หาทางเดินของทุกจุดเกิดไว้ก่อน
            foreach (var lane in lanes) RememberPath(lane.Gate);
            StartCoroutine(WaveLoop());
        }

        /// หาทางจากจุด from ไปปราสาท แล้วจดลง pathOf (มีแล้ว = ไม่ต้องหาใหม่)
        bool RememberPath(PathNode from)
        {
            if (pathOf.ContainsKey(from)) return true;
            List<PathNode> nodes = PathNode.FindPath(from, castleNode);
            if (nodes.Count == 0)
            {
                Debug.LogError($"[WaveManager] หาทางจาก {from.name} ไปปราสาทไม่เจอ ตรวจ neighbors ของ PathNode");
                return false;
            }
            // แปลงจุด (PathNode) -> ตำแหน่ง (Vector3) เก็บเป็น Array ยาวเท่าจำนวนจุด
            Vector3[] pts = new Vector3[nodes.Count];
            for (int i = 0; i < nodes.Count; i++) pts[i] = nodes[i].Position;
            pathOf[from] = pts;
            return true;
        }

        /// ปุ่ม CALL WAVE: เริ่ม wave ถัดไปทันที ได้เงิน CallBonus
        public void CallWaveNow()
        {
            if (!IsCountingDown) return;
            if (Castle.Instance != null && Castle.Instance.IsEnded) return;
            int bonus = CallBonus;
            if (Economy.Instance != null) Economy.Instance.AddGold(bonus);
            NextWaveTimer = 0f;
        }

        IEnumerator WaveLoop()
        {
            // รอผู้เล่นกด START ที่หน้าเลือกตัวละคร
            while (LoadoutScreen.Instance != null && !LoadoutScreen.Instance.IsConfirmed) yield return null;
            Mode = GameSession.Mode;

            SetUpcoming(1);
            yield return Countdown(prepTime);
            while (true)
            {
                CurrentWave++;
                SfxManager.Play(Sfx.WaveStart);
                int wave = CurrentWave;
                BellUsesLeft = bellUsesPerWave;

                yield return SpawnWave(waves[wave - 1]);
                fullySpawned.Add(wave);   // จดว่า wave นี้ปล่อยครบแล้ว
                TryClearWave(wave);       // เผื่อตายหมดตั้งแต่ระหว่างปล่อย

                // wave สุดท้ายของด่าน: รอซอมบี้ตายหมด = ชนะ
                if (wave >= waves.Length)
                {
                    while (AliveCount > 0) yield return null;
                    if (Castle.Instance != null) Castle.Instance.Victory();
                    yield break;
                }

                // ปล่อยครบแล้ว -> นับถอยหลัง wave ถัดไปทันที (กด SKIP ได้ / ซอมบี้เก่ายังอยู่ก็มา)
                SetUpcoming(wave + 1);
                NextWaveTimer = nextWaveDelay;
                while (NextWaveTimer > 0f)
                {
                    if (AliveCount == 0 && NextWaveTimer > clearedWaveDelay) NextWaveTimer = clearedWaveDelay;
                    NextWaveTimer -= Time.deltaTime;
                    yield return null;
                }
                NextWaveTimer = 0f;
                UpcomingGates.Clear();
            }
        }

        /// ซอมบี้ของ wave นี้หายไป 1 ตัว (ตาย หรือระเบิดตัวเองใส่ประตู) -> ลด aliveByWave ลง 1 แล้วเช็คว่าเคลียร์ไหม
        /// ตัวอย่าง: aliveByWave = { 3: 6 } ซอมบี้ wave 3 ตาย 1 ตัว -> { 3: 5 }
        public void OnZombieDied(int wave)
        {
            if (!aliveByWave.TryGetValue(wave, out int n)) return;
            aliveByWave[wave] = n - 1;
            TryClearWave(wave);
        }

        /// wave นี้เคลียร์ได้ไหม: ต้องปล่อยครบแล้ว (อยู่ใน fullySpawned) และเหลือ 0 ตัว
        /// ผ่านทั้งคู่ -> ลบออกจากทั้งสองกล่อง แล้วประกาศ OnWaveCleared (แผงรางวัลเด้ง) ยกเว้น wave สุดท้าย
        void TryClearWave(int wave)
        {
            if (!fullySpawned.Contains(wave)) return;
            if (aliveByWave.TryGetValue(wave, out int n) && n > 0) return;
            fullySpawned.Remove(wave);
            aliveByWave.Remove(wave);
            bool lastWave = wave >= waves.Length; // wave สุดท้าย -> ชนะแทน ไม่แจกรางวัล
            if (!lastWave) OnWaveCleared?.Invoke(wave);
        }

        IEnumerator Countdown(float t)
        {
            NextWaveTimer = t;
            while (NextWaveTimer > 0f) { NextWaveTimer -= Time.deltaTime; yield return null; }
            NextWaveTimer = 0f;
            UpcomingGates.Clear();
        }

        void SetUpcoming(int wave)
        {
            UpcomingGates.Clear();
            if (wave >= 1 && wave <= waves.Length) UpcomingGates.AddRange(GatesOf(waves[wave - 1]));
        }

        List<PathNode> GatesOf(WaveDef def)
        {
            var gates = new List<PathNode>();
            if (def.fromMid && lanes.Length > 0) gates.Add(lanes[0].Gate);
            if (def.fromLeft && lanes.Length > 1) gates.Add(lanes[1].Gate);
            if (def.fromRight && lanes.Length > 2) gates.Add(lanes[2].Gate);
            if (def.fromExtra && lanes.Length > 3) gates.Add(lanes[3].Gate);
            if (gates.Count == 0 && lanes.Length > 0) gates.Add(lanes[0].Gate);
            return gates;
        }

        // ---------- Level ----------
        IEnumerator SpawnWave(WaveDef def)
        {
            // Queue (FIFO): ตัวที่อยู่หัวแถวออกก่อน ใช้ Dequeue ดึงทีละตัว
            var queue = new Queue<ZombieType>(BuildQueue(def.normal, def.bombers, def.tanks));
            RemainingToSpawn = queue.Count;
            Debug.Log($"[WaveManager] Wave {CurrentWave}/{TotalWaves}: {def.normal} normal + {def.bombers} bomber + {def.tanks} tank | zombiesPerLane = [{string.Join(", ", def.zombiesPerLane)}]");
            var gates = GatesOf(def);

            while (queue.Count > 0)
            {
                // 1 รอบ: ทุกประตูปล่อยพร้อมกัน ประตูละไม่เกิน groupSize ตัว
                for (int k = 0; k < groupSize && queue.Count > 0; k++)
                {
                    foreach (var g in gates)
                    {
                        if (queue.Count == 0) break;
                        SpawnZombie(g, queue.Dequeue());
                        RemainingToSpawn--;
                    }
                    yield return new WaitForSeconds(def.spawnInterval);
                }
                if (queue.Count > 0) yield return new WaitForSeconds(def.roundDelay);
            }
        }

        /// ลำดับการเกิด: ซอมบี้ธรรมดาเป็นหลัก แทรกตัวพิเศษให้ห่างกันเท่าๆ กัน
        /// ตัวอย่าง: ปกติ 14 + ระเบิด 3 + Tank 1 -> ตัวพิเศษ 4 ตัวอยู่ลำดับที่ 3, 7, 11, 15 ในคิว
        static List<ZombieType> BuildQueue(int normal, int bombers, int tanks)
        {
            var q = new List<ZombieType>();
            for (int i = 0; i < normal; i++) q.Add(ZombieType.Normal);
            var specials = new List<ZombieType>();
            for (int i = 0; i < bombers; i++) specials.Add(ZombieType.Bomber);
            for (int i = 0; i < tanks; i++) specials.Add(ZombieType.Tank);
            for (int s = 0; s < specials.Count; s++)
            {
                int at = Mathf.Clamp((s + 1) * normal / (specials.Count + 1) + s, 0, q.Count);
                q.Insert(at, specials[s]);
            }
            return q;
        }

        /// ปล่อยซอมบี้เพิ่มจากจุดไหนก็ได้บนทางเดิน (เช่น บ้านติดเชื้อในด่าน 4) เดินทางสั้นสุดไปปราสาท นับเป็นซอมบี้ของ wave ปัจจุบัน
        public bool SpawnExtra(PathNode from, ZombieType type)
        {
            if (from == null || castleNode == null) return false;
            if (Castle.Instance != null && Castle.Instance.IsEnded) return false;
            if (!RememberPath(from)) return false;
            SpawnZombie(from, type);
            return true;
        }

        void SpawnZombie(PathNode gate, ZombieType type)
        {
            Vector3 pos = gate.Position + Vector3.up * unitHeightOffset;
            Zombie own = type == ZombieType.Bomber ? bomberZombiePrefab : type == ZombieType.Tank ? tankZombiePrefab : null;
            Zombie prefab = own != null ? own : zombiePrefab;
            Zombie z = prefab != null ? Instantiate(prefab, pos, Quaternion.identity)
                                      : UnitFactory.CreateZombie(pos);
            var h = z.GetComponent<Health>();
            float size = 1f;
            switch (type)
            {
                case ZombieType.Bomber:
                    z.name = "Bomber";
                    z.explodesOnDoor = true;
                    z.goldReward = bomberGold;
                    h.maxHP = bomberHP;
                    if (own == null) Tint(z, bomberColor);
                    size = 1.15f;
                    break;
                case ZombieType.Tank:
                    z.name = "Tank";
                    z.goldReward = tankReward;
                    h.maxHP = tankHP;
                    z.attackDamage = tankHitDamage;
                    z.attackSpeed = tankAttackRate;
                    z.moveSpeed = tankMoveSpeed;
                    if (own == null) Tint(z, tankColor);
                    size = tankSize;
                    break;
                default:
                    z.goldReward = normalGold;
                    h.maxHP *= zombieHpMultiplier;
                    z.attackDamage *= zombieDamageMultiplier;
                    break;
            }
            h.ResetHP();
            UnitFactory.ApplyScale(z.transform, h, unitScale * size);

            // ก๊อปทางของประตูนี้เป็น Array ใหม่ (ยกความสูงขึ้น) ซอมบี้แต่ละตัวได้ทางเป็นของตัวเอง
            Vector3[] basePath = pathOf[gate];
            Vector3[] myPath = new Vector3[basePath.Length];
            for (int i = 0; i < basePath.Length; i++) myPath[i] = basePath[i] + Vector3.up * unitHeightOffset;

            int wave = CurrentWave;
            z.Wave = wave;
            z.Init(myPath);

            // นับเพิ่มใน wave นี้ แล้วฝากไว้ว่าตอนตัวนี้ตายให้ลดลงเอง (event)
            aliveByWave.TryGetValue(wave, out int n); // ยังไม่มี key -> n = 0
            aliveByWave[wave] = n + 1;
            z.Health.OnDied += _ => OnZombieDied(wave);
        }

        static void Tint(Zombie z, Color c)
        {
            foreach (var r in z.GetComponentsInChildren<Renderer>()) r.material.color = c;
        }
    }
}
