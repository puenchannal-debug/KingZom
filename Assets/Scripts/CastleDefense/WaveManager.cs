using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    public enum ZombieType { Normal, Bomber, Tank }

    public class WaveManager : MonoBehaviour
    {
        [Header("Nodes")]
        [Tooltip("จุดเกิด 3 ทาง: กลาง / ซ้าย / ขวา (ตามลำดับนี้)")]
        // Array: เก็บ 3 เลนที่ซอมบี้เดิน (กลาง ซ้าย ขวา)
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
        // Array: wave ของแต่ละด่าน (ด่าน 1 = introWaves)
        public WaveDef[] introWaves = DefaultIntro();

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
        public int BellUsesLeft { get; private set; }

        public GameMode Mode { get; private set; }
        public int CurrentWave { get; private set; }
        public int TotalWaves => waves.Length;
        // Array: wave ของด่านที่เล่นอยู่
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
        // List: ประตูที่ wave ถัดไปจะออก
        public readonly List<PathNode> UpcomingGates = new List<PathNode>();
        public int CallBonus => IsCountingDown ? Mathf.CeilToInt(NextWaveTimer) * callBonusPerSecond : 0;

        public event System.Action<int> OnWaveCleared;

        // Dictionary: จุดเกิด -> ทางเดินไปปราสาท
        readonly Dictionary<PathNode, Vector3[]> pathOf = new Dictionary<PathNode, Vector3[]>();

        // Dictionary: เลข wave -> ซอมบี้ที่ยังไม่ตาย
        readonly Dictionary<int, int> aliveByWave = new Dictionary<int, int>();

        // HashSet: wave ที่ปล่อยซอมบี้ครบแล้ว
        readonly HashSet<int> fullySpawned = new HashSet<int>();

        public bool TryUseBell()
        {
            if (BellUsesLeft <= 0) return false;
            BellUsesLeft--;
            return true;
        }

        public static WaveDef[] DefaultIntro() => new[]
        {
            new WaveDef(3,  0, 0, true, false, false, 1.5f, 6f),
            new WaveDef(4,  0, 0, true, false, false, 1.5f, 6f),
            new WaveDef(6,  0, 0, true, true,  false, 1.5f, 6f),
        };

        public static WaveDef[] DefaultLevel1() => new[]
        {
            new WaveDef(4,  0, 0, true, false, false, 1.2f, 6f),
            new WaveDef(6,  0, 0, true, true,  false, 1.1f, 6f),
            new WaveDef(8,  0, 0, true, true,  true,  1.0f, 6f),
            new WaveDef(8,  0, 1, true, true,  true,  1.0f, 6f),
            new WaveDef(10, 0, 2, true, true,  true,  0.9f, 5f),
        };

        public static WaveDef[] DefaultLevel2() => new[]
        {
            new WaveDef(6,  0, 0, true, true,  false, 1.0f, 6f),
            new WaveDef(8,  0, 0, true, false, true,  0.9f, 6f),
            new WaveDef(9,  1, 1, true, true,  true,  0.9f, 6f),
            new WaveDef(10, 1, 1, true, true,  true,  0.8f, 5f),
            new WaveDef(12, 2, 2, true, true,  true,  0.7f, 5f),
        };

        public static WaveDef[] DefaultLevel4() => new[]
        {
            new WaveDef(5,  0, 0, false, true,  false, 1.2f, 6f),
            new WaveDef(8,  0, 0, false, true,  false, 1.0f, 6f) { fromExtra = true },
            new WaveDef(9,  0, 1, true,  false, true,  1.0f, 6f),
            new WaveDef(12, 1, 1, true,  true,  true,  0.9f, 5f),
            new WaveDef(14, 2, 2, true,  true,  true,  0.8f, 5f) { fromExtra = true },
        };

        public static WaveDef[] DefaultLevel5() => new[]
        {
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
            foreach (var lane in lanes) RememberPath(lane.Gate);
            StartCoroutine(WaveLoop());
        }

        bool RememberPath(PathNode from)
        {
            if (pathOf.ContainsKey(from)) return true;
            List<PathNode> nodes = PathNode.FindPath(from, castleNode);
            if (nodes.Count == 0)
            {
                Debug.LogError($"[WaveManager] หาทางจาก {from.name} ไปปราสาทไม่เจอ ตรวจ neighbors ของ PathNode");
                return false;
            }
            Vector3[] pts = new Vector3[nodes.Count];
            for (int i = 0; i < nodes.Count; i++) pts[i] = nodes[i].Position;
            pathOf[from] = pts;
            return true;
        }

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
                fullySpawned.Add(wave);
                TryClearWave(wave);

                if (wave >= waves.Length)
                {
                    while (AliveCount > 0) yield return null;
                    if (Castle.Instance != null) Castle.Instance.Victory();
                    yield break;
                }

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

        public void OnZombieDied(int wave)
        {
            if (!aliveByWave.TryGetValue(wave, out int n)) return;
            aliveByWave[wave] = n - 1;
            TryClearWave(wave);
        }

        void TryClearWave(int wave)
        {
            if (!fullySpawned.Contains(wave)) return;
            if (aliveByWave.TryGetValue(wave, out int n) && n > 0) return;
            fullySpawned.Remove(wave);
            aliveByWave.Remove(wave);
            bool lastWave = wave >= waves.Length;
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

        IEnumerator SpawnWave(WaveDef def)
        {
            // Queue: ซอมบี้ที่รอปล่อย ตัวแรกออกก่อน
            var queue = new Queue<ZombieType>(BuildQueue(def.normal, def.bombers, def.tanks));
            RemainingToSpawn = queue.Count;
            Debug.Log($"[WaveManager] Wave {CurrentWave}/{TotalWaves}: {def.normal} normal + {def.bombers} bomber + {def.tanks} tank | zombiesPerLane = [{string.Join(", ", def.zombiesPerLane)}]");
            var gates = GatesOf(def);

            while (queue.Count > 0)
            {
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

            Vector3[] basePath = pathOf[gate];
            Vector3[] myPath = new Vector3[basePath.Length];
            for (int i = 0; i < basePath.Length; i++) myPath[i] = basePath[i] + Vector3.up * unitHeightOffset;

            int wave = CurrentWave;
            z.Wave = wave;
            z.Init(myPath);

            aliveByWave.TryGetValue(wave, out int n);
            aliveByWave[wave] = n + 1;
            z.Health.OnDied += _ => OnZombieDied(wave);
        }

        static void Tint(Zombie z, Color c)
        {
            foreach (var r in z.GetComponentsInChildren<Renderer>()) r.material.color = c;
        }
    }
}
