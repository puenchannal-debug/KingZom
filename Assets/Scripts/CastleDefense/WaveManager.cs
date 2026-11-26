using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    public enum ZombieType { Normal, Bomber, Tank }

    /// ระบบ Wave
    /// - Level 1: 5 wave ตาม levelOne รอดครบ = ชนะ
    /// - เคลียร์ wave แล้ว (ยังไม่จบด่าน) -> OnWaveCleared -> แผงรางวัลเลือก 1 ใน 2
    /// - Endless: จำนวนซอมบี้ต่อ wave = baseCount + perWave * n ไม่รู้จบ (ระเบิดเริ่ม wave 3, Tank เริ่ม wave 5)
    /// - ระหว่างนับถอยหลัง: UpcomingGates = ประตูที่ wave ถัดไปจะออก (ไอคอน "!") และกด CallWaveNow เพื่อเริ่มก่อนได้เงินโบนัส
    public class WaveManager : MonoBehaviour
    {
        [Header("Nodes")]
        [Tooltip("จุดเกิด 3 ทาง: กลาง / ซ้าย / ขวา (ตามลำดับนี้)")]
        public PathNode[] spawnPoints;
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

        [Header("Endless Formula (15 + 1n)")]
        public int baseCount = 15;
        public int perWave = 1;

        [Header("Timing (วินาที)")]
        [Tooltip("เวลาเตรียมตัวก่อน wave แรก")]
        public float prepTime = 12f;
        public float timeBetweenRounds = 6f;   // Endless: ระหว่างรอบเกิดใน wave เดียวกัน
        public float timeBetweenWaves = 10f;   // (ไม่ใช้แล้ว)
        [Tooltip("ปล่อยซอมบี้ของ wave ครบแล้ว นับถอยหลังกี่วิก่อน wave ถัดไปมา (ซอมบี้เก่ายังไม่ตายก็มา)")]
        public float nextWaveDelay = 40f;
        [Tooltip("ถ้าซอมบี้ตายหมดก่อน เวลาที่เหลือจะลดลงมาไม่เกินเท่านี้")]
        public float clearedWaveDelay = 10f;
        public float spawnInterval = 0.5f;     // Endless: ระยะห่างตัวต่อตัวในประตูเดียวกัน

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
        /// จำนวน wave ทั้งหมด (0 = Endless)
        public int TotalWaves => LevelWaves != null ? LevelWaves.Length : 0;
        /// wave ของด่านที่เล่นอยู่ (Endless = null)
        public WaveDef[] LevelWaves => Mode == GameMode.Level1 ? introWaves : Mode == GameMode.Level2 ? levelOne : Mode == GameMode.Level3 ? levelTwoWaves : Mode == GameMode.Level4 ? level4Waves : Mode == GameMode.Level5 ? level5Waves : null;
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

        readonly Dictionary<PathNode, List<Vector3>> pathCache = new Dictionary<PathNode, List<Vector3>>();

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
            foreach (var sp in spawnPoints)
            {
                var nodes = PathNode.FindPath(sp, castleNode);
                if (nodes.Count == 0) Debug.LogError($"[WaveManager] หาทางจาก {sp.name} ไปปราสาทไม่เจอ ตรวจ neighbors ของ PathNode");
                var pts = new List<Vector3>();
                foreach (var n in nodes) pts.Add(n.Position);
                pathCache[sp] = pts;
            }
            StartCoroutine(WaveLoop());
        }

        public static int ZombiesForWave(int n, int baseCount = 15, int perWave = 1) => baseCount + perWave * n;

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

                if (LevelWaves != null) yield return RunLevelWave(LevelWaves[wave - 1]);
                else yield return RunEndlessWave();
                spawnedWaves.Add(wave);

                // wave สุดท้ายของด่าน: รอซอมบี้ตายหมด = ชนะ
                if (LevelWaves != null && wave >= LevelWaves.Length)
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

        // wave ที่ปล่อยครบแล้วแต่ยังไม่ได้ประกาศว่าเคลียร์
        readonly List<int> spawnedWaves = new List<int>();

        void Update()
        {
            // wave ไหนซอมบี้ของ wave นั้นตายหมดแล้ว -> แจกรางวัล (wave ซ้อนกันก็นับแยก)
            for (int i = spawnedWaves.Count - 1; i >= 0; i--)
            {
                int w = spawnedWaves[i];
                bool alive = false;
                foreach (var z in Zombie.All) if (z.Wave == w) { alive = true; break; }
                if (alive) continue;
                spawnedWaves.RemoveAt(i);
                bool lastWave = LevelWaves != null && w >= LevelWaves.Length;
                if (!lastWave) OnWaveCleared?.Invoke(w);
            }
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
            var waves = LevelWaves;
            if (waves != null && wave >= 1 && wave <= waves.Length) UpcomingGates.AddRange(GatesOf(waves[wave - 1]));
            else UpcomingGates.AddRange(spawnPoints); // Endless สุ่มทุกรอบ -> เตือนทุกประตู
        }

        List<PathNode> GatesOf(WaveDef def)
        {
            var gates = new List<PathNode>();
            if (def.fromMid && spawnPoints.Length > 0) gates.Add(spawnPoints[0]);
            if (def.fromLeft && spawnPoints.Length > 1) gates.Add(spawnPoints[1]);
            if (def.fromRight && spawnPoints.Length > 2) gates.Add(spawnPoints[2]);
            if (def.fromExtra && spawnPoints.Length > 3) gates.Add(spawnPoints[3]);
            if (gates.Count == 0 && spawnPoints.Length > 0) gates.Add(spawnPoints[0]);
            return gates;
        }

        // ---------- Level ----------
        IEnumerator RunLevelWave(WaveDef def)
        {
            // Queue (FIFO): ตัวที่อยู่หัวแถวออกก่อน ใช้ Dequeue ดึงทีละตัว
            var queue = new Queue<ZombieType>(BuildQueue(def.normal, def.bombers, def.tanks));
            RemainingToSpawn = queue.Count;
            Debug.Log($"[WaveManager] Wave {CurrentWave}/{TotalWaves}: {def.normal} normal + {def.bombers} bomber + {def.tanks} tank");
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

        // ---------- Endless ----------
        IEnumerator RunEndlessWave()
        {
            int total = ZombiesForWave(CurrentWave, baseCount, perWave);
            int bombers = CurrentWave >= 3 ? CurrentWave / 3 : 0;
            int tanks = CurrentWave >= 5 ? CurrentWave / 5 : 0;
            var queue = new Queue<ZombieType>(BuildQueue(Mathf.Max(0, total - bombers - tanks), bombers, tanks));
            RemainingToSpawn = queue.Count;
            Debug.Log($"[WaveManager] Endless wave {CurrentWave}: {queue.Count} zombies ({bombers} bomber, {tanks} tank)");

            while (queue.Count > 0)
            {
                // สุ่มเปิด 2-3 ประตู: 2 ประตู -> ประตูละ 5-7 ตัว, 3 ประตู -> ประตูละ 3-5 ตัว
                int gateCount = Mathf.Min(Random.Range(2, 4), spawnPoints.Length);
                var gates = new List<PathNode>(spawnPoints);
                Shuffle(gates);
                gates.RemoveRange(gateCount, gates.Count - gateCount);

                var counts = new int[gateCount];
                int max = 0;
                for (int i = 0; i < gateCount; i++)
                {
                    counts[i] = gateCount >= 3 ? Random.Range(3, 6) : Random.Range(5, 8);
                    max = Mathf.Max(max, counts[i]);
                }
                for (int k = 0; k < max && queue.Count > 0; k++)
                {
                    for (int i = 0; i < gateCount && queue.Count > 0; i++)
                        if (k < counts[i]) { SpawnZombie(gates[i], queue.Dequeue()); RemainingToSpawn--; }
                    yield return new WaitForSeconds(spawnInterval);
                }
                if (queue.Count > 0) yield return new WaitForSeconds(timeBetweenRounds);
            }
        }

        /// ลำดับการเกิด: ซอมบี้ธรรมดาเป็นหลัก แทรกตัวพิเศษให้ห่างกันเท่าๆ กัน
        /// ตัวอย่าง: ปกติ 14 + ระเบิด 3 + Tank 1 -> ตัวพิเศษ 4 ตัวกระจายอยู่ที่ประมาณตัวที่ 3, 7, 10, 14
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
            if (!pathCache.ContainsKey(from))
            {
                var nodes = PathNode.FindPath(from, castleNode);
                if (nodes.Count == 0) { Debug.LogError($"[WaveManager] หาทางจาก {from.name} ไปปราสาทไม่เจอ"); return false; }
                var pts = new List<Vector3>();
                foreach (var n in nodes) pts.Add(n.Position);
                pathCache[from] = pts;
            }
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

            var offsetPath = new List<Vector3>();
            foreach (var p in pathCache[gate]) offsetPath.Add(p + Vector3.up * unitHeightOffset);
            z.Wave = CurrentWave;
            z.Init(offsetPath);
        }

        static void Tint(Zombie z, Color c)
        {
            foreach (var r in z.GetComponentsInChildren<Renderer>()) r.material.color = c;
        }

        static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
