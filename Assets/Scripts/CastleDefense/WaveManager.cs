using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// ระบบ Wave
    /// - จำนวนซอมบี้ต่อ wave = baseCount + perWave * n
    /// - แต่ละรอบเกิด สุ่มเปิด 2-3 ประตู (จุดเกิด)
    ///   2 ประตู -> ประตูละ 5-7 ตัว, 3 ประตู -> ประตูละ 3-5 ตัว
    public class WaveManager : MonoBehaviour
    {
        [Header("Nodes")]
        [Tooltip("จุดเกิด 3 ทาง: บน / ซ้าย / ขวา")]
        public PathNode[] spawnPoints;
        public PathNode castleNode;

        [Header("Zombie")]
        [Tooltip("Prefab ซอมบี้ (สร้างได้จาก Tools > Castle Defense > Create Unit Prefabs) ว่างไว้ = ใช้ capsule สีเขียว")]
        public Zombie zombiePrefab;
        [Tooltip("ยกตัวละครขึ้นจากพื้น (prefab ที่สร้างจากเมนูตั้งเท้าไว้ที่ 0 แล้ว)")]
        public float unitHeightOffset = 0f;

        [Header("Wave Formula (15 + 1n)")]
        public int baseCount = 15;
        public int perWave = 1;

        [Header("Timing (วินาที)")]
        public float firstWaveDelay = 3f;
        public float timeBetweenRounds = 6f;   // ระหว่างรอบเกิดใน wave เดียวกัน
        public float timeBetweenWaves = 10f;   // พักหลังเคลียร์ wave
        public float spawnInterval = 0.5f;     // ระยะห่างตัวต่อตัวในประตูเดียวกัน

        [Header("Bells")]
        [Tooltip("จำนวนครั้งที่กดกระดิ่งได้ต่อ wave (ใช้ร่วมกันทุกอัน)")]
        [Min(0)] public int bellUsesPerWave = 2;

        public static WaveManager Instance { get; private set; }
        /// จำนวนครั้งกดกระดิ่งที่เหลือใน wave นี้ (รวมทุกอัน)
        public int BellUsesLeft { get; private set; }

        /// ใช้โควตากระดิ่ง 1 ครั้ง
        public bool TryUseBell()
        {
            if (BellUsesLeft <= 0) return false;
            BellUsesLeft--;
            return true;
        }

        public int CurrentWave { get; private set; }
        public int RemainingToSpawn { get; private set; }
        public int AliveCount => Zombie.All.Count;
        public float NextWaveTimer { get; private set; }

        readonly Dictionary<PathNode, List<Vector3>> pathCache = new Dictionary<PathNode, List<Vector3>>();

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

        IEnumerator WaveLoop()
        {
            yield return Countdown(firstWaveDelay);
            while (true)
            {
                CurrentWave++;
                BellUsesLeft = bellUsesPerWave;
                RemainingToSpawn = ZombiesForWave(CurrentWave, baseCount, perWave);
                Debug.Log($"[WaveManager] Wave {CurrentWave}: {RemainingToSpawn} zombies");

                while (RemainingToSpawn > 0)
                {
                    yield return SpawnRound();
                    if (RemainingToSpawn > 0) yield return new WaitForSeconds(timeBetweenRounds);
                }

                // รอจนซอมบี้ตายหมด
                while (AliveCount > 0) yield return null;
                yield return Countdown(timeBetweenWaves);
            }
        }

        IEnumerator Countdown(float t)
        {
            NextWaveTimer = t;
            while (NextWaveTimer > 0f) { NextWaveTimer -= Time.deltaTime; yield return null; }
            NextWaveTimer = 0f;
        }

        IEnumerator SpawnRound()
        {
            int gateCount = Mathf.Min(Random.Range(2, 4), spawnPoints.Length); // 2 หรือ 3
            var gates = new List<PathNode>(spawnPoints);
            Shuffle(gates);
            gates.RemoveRange(gateCount, gates.Count - gateCount);

            // คำนวณจำนวนต่อประตู แล้วตัดไม่ให้เกินที่เหลือใน wave
            var counts = new int[gateCount];
            for (int i = 0; i < gateCount; i++)
            {
                int c = gateCount >= 3 ? Random.Range(3, 6) : Random.Range(5, 8);
                c = Mathf.Min(c, RemainingToSpawn);
                counts[i] = c;
                RemainingToSpawn -= c;
            }

            // ปล่อยทุกประตูพร้อมกัน ทีละตัว
            int max = 0; foreach (var c in counts) max = Mathf.Max(max, c);
            for (int k = 0; k < max; k++)
            {
                for (int i = 0; i < gateCount; i++)
                    if (k < counts[i]) SpawnZombie(gates[i]);
                yield return new WaitForSeconds(spawnInterval);
            }
        }

        void SpawnZombie(PathNode gate)
        {
            Vector3 pos = gate.Position + Vector3.up * unitHeightOffset;
            Zombie z;
            if (zombiePrefab != null) z = Instantiate(zombiePrefab, pos, Quaternion.identity);
            else z = UnitFactory.CreateZombie(pos);

            var offsetPath = new List<Vector3>();
            foreach (var p in pathCache[gate]) offsetPath.Add(p + Vector3.up * unitHeightOffset);
            z.Init(offsetPath);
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
