using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// กระดิ่งล่อซอมบี้
    /// กดแล้วดัง lureDuration วินาที: ซอมบี้ที่อยู่บนทางในโซน (lureChain ช่วงแรก zoneSegments ช่วง)
    /// จะเปลี่ยนทางเดินไปตาม lureChain จนถึงปลายทาง (ประตูที่กระดิ่งอยู่ -> ปราสาท)
    /// จำนวนครั้งที่กดได้ต่อ wave ใช้ร่วมกันทุกอัน (ตั้งที่ WaveManager > bellUsesPerWave)
    public class Bell : MonoBehaviour
    {
        public static readonly List<Bell> All = new List<Bell>();

        [Tooltip("ชื่อที่แสดงบนปุ่ม")]
        public string displayName = "Bell";

        [Header("Lure Path")]
        [Tooltip("ลำดับจุดที่ซอมบี้จะถูกล่อให้เดิน (เริ่มจากไกลสุด -> ประตูกระดิ่ง -> ปราสาท)")]
        public PathNode[] lureChain;
        [Tooltip("จำนวนช่วงทาง (นับจากต้น lureChain) ที่เป็นโซนล่อ ซอมบี้ในช่วงนี้จะโดนล่อ")]
        [Min(1)] public int zoneSegments = 4;
        [Tooltip("เส้นทางล่อเพิ่ม (เช่น กระดิ่งประตูกลาง: ล่อซอมบี้ที่เดินมาตามเลนกลางด้วย) ว่างไว้ = ถ้ากระดิ่งพาไปประตูกลาง จะใช้เลนกลาง Spawn_Mid ให้อัตโนมัติ")]
        public PathNode[] extraLureChain;
        [Tooltip("จำนวนช่วงทางของเส้นล่อเพิ่มที่เป็นโซนล่อ")]
        [Min(1)] public int extraZoneSegments = 1;
        [Tooltip("ความกว้างครึ่งหนึ่งของทางเดินที่นับว่าอยู่ในโซน")]
        [Min(0.5f)] public float laneHalfWidth = 4.5f;

        [Header("Timing")]
        [Tooltip("ระยะเวลาที่กระดิ่งดัง (วินาที) ซอมบี้ที่เข้าโซนในช่วงนี้ก็โดนล่อด้วย")]
        [Min(0.1f)] public float lureDuration = 3f;

        [Header("Visual")]
        public Color idleColor = new Color(0.85f, 0.65f, 0.1f);
        public Color ringColor = new Color(1f, 1f, 0.3f);
        [Tooltip("ความสูงของตัวแทนกระดิ่งจากพื้น")]
        public float visualHeight = 4f;

        public bool IsRinging => ringTimer > 0f;
        public float RingTimeLeft => ringTimer;

        float ringTimer;
        /// ซอมบี้ที่โดนล่อไปแล้วในการกดครั้งนี้ (HashSet: ไม่ซ้ำ และถาม Contains() ได้ทันที)
        /// กดใหม่ -> Clear() / ระหว่างดัง 3 วินาที ระฆังวนเช็คทุกเฟรม ตัวที่อยู่ใน lured แล้วจะข้าม
        readonly HashSet<Zombie> lured = new HashSet<Zombie>();
        Renderer visual;
        Light ringLight;
        Vector3 visualBasePos;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Awake()
        {
            CreatePlaceholder();
            AutoMiddleLane();
        }

        /// กระดิ่งที่พาไปประตูกลาง (CastleGate_Mid) -> ล่อซอมบี้ที่เดินมาตามเลนกลางด้วย
        void AutoMiddleLane()
        {
            if (extraLureChain != null && extraLureChain.Length >= 2) return;
            if (lureChain == null || lureChain.Length < 2) return;
            // ประตูปลายทาง = จุดก่อนสุดท้ายของเส้นล่อ (ก่อนเข้าปราสาท)
            var gate = lureChain[lureChain.Length - 2];
            bool toMidGate = gate != null && gate.name == "CastleGate_Mid";
            var end = lureChain[lureChain.Length - 1];
            if (!toMidGate || end == null) return;
            PathNode spawnMid = null;
            foreach (var p in FindObjectsByType<PathNode>()) if (p.name == "Spawn_Mid") spawnMid = p;
            if (spawnMid == null) return;
            var path = PathNode.FindPath(spawnMid, end); // Spawn_Mid -> Junction_Mid -> CastleGate_Mid -> Castle
            if (path.Count < 2) return;
            extraLureChain = path.ToArray();
            extraZoneSegments = 1; // ช่วง Spawn_Mid -> Junction_Mid (เลนกลางก่อนถึงทางแยก)
        }

        void Update()
        {
            if (ringTimer > 0f)
            {
                ringTimer -= Time.deltaTime;
                LureZombiesInZone();
                // แกว่งกระดิ่ง
                if (visual != null)
                    visual.transform.position = visualBasePos + Vector3.right * Mathf.Sin(Time.time * 30f) * 0.25f;
                if (ringTimer <= 0f) StopRinging();
            }
        }

        /// เรียกจากปุ่ม UI
        public bool Ring()
        {
            if (IsRinging) return false;
            if (Castle.Instance != null && Castle.Instance.IsGameOver) return false;
            var wm = WaveManager.Instance;
            if (wm == null || !wm.TryUseBell()) { Debug.Log("กดกระดิ่งครบจำนวนใน wave นี้แล้ว"); return false; }
            ringTimer = lureDuration;
            SfxManager.Play(Sfx.Bell);
            lured.Clear();
            if (visual != null) visual.material.color = ringColor;
            if (ringLight != null) ringLight.enabled = true;
            LureZombiesInZone();
            return true;
        }

        void StopRinging()
        {
            ringTimer = 0f;
            if (visual != null) { visual.material.color = idleColor; visual.transform.position = visualBasePos; }
            if (ringLight != null) ringLight.enabled = false;
        }

        void LureZombiesInZone()
        {
            LureAlong(lureChain, zoneSegments);
            LureAlong(extraLureChain, extraZoneSegments);
        }

        void LureAlong(PathNode[] chain, int zoneSegs)
        {
            if (chain == null || chain.Length < 2) return;
            int segs = Mathf.Min(zoneSegs, chain.Length - 1);
            float heightOffset = WaveManager.Instance != null ? WaveManager.Instance.unitHeightOffset : 0f;

            foreach (var z in Zombie.All)
            {
                if (z == null || z.Health.IsDead || lured.Contains(z)) continue;
                int seg = FindSegment(chain, z.transform.position, segs);
                if (seg < 0) continue;

                // เส้นทางใหม่ (Array): จุดถัดไปในโซน -> ... -> ปลายเส้นล่อ
                // ตัวอย่าง: chain 7 จุด ซอมบี้อยู่ช่วงที่ 0 -> ทางใหม่ = จุด 1..6 (6 จุด)
                // ไม่ได้แก้ lanes ของด่าน แค่สร้าง Array ใหม่ให้ซอมบี้ตัวนี้ตัวเดียว
                Vector3[] newPath = new Vector3[chain.Length - (seg + 1)];
                for (int i = 0; i < newPath.Length; i++)
                    newPath[i] = chain[seg + 1 + i].Position + Vector3.up * heightOffset;
                z.Init(newPath);
                lured.Add(z); // จดไว้ ล่อซ้ำไม่ได้ในการกดครั้งนี้
            }
        }

        /// อยู่บนช่วงทางไหนของโซน (-1 = ไม่อยู่ในโซน)
        int FindSegment(PathNode[] chain, Vector3 p, int segs)
        {
            int best = -1; float bestDist = laneHalfWidth;
            for (int i = 0; i < segs; i++)
            {
                if (chain[i] == null || chain[i + 1] == null) continue;
                float d = DistanceToSegmentXZ(p, chain[i].Position, chain[i + 1].Position);
                if (d <= bestDist) { bestDist = d; best = i; }
            }
            return best;
        }

        static float DistanceToSegmentXZ(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 P = new Vector2(p.x, p.z), A = new Vector2(a.x, a.z), B = new Vector2(b.x, b.z);
            Vector2 ab = B - A;
            float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(P - A, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(P, A + ab * t);
        }

        // ตัวแทนกระดิ่ง (ทรงกลมสีทอง + ไฟกะพริบตอนดัง) ถ้ามีโมเดลลูกอยู่แล้วจะไม่สร้าง
        void CreatePlaceholder()
        {
            if (GetComponentInChildren<Renderer>() != null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "BellPlaceholder";
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * visualHeight;
            go.transform.localScale = Vector3.one * 1.2f;
            Destroy(go.GetComponent<Collider>());
            visual = go.GetComponent<Renderer>();
            visual.material.color = idleColor;
            visualBasePos = go.transform.position;

            var lightGo = new GameObject("BellLight");
            lightGo.transform.SetParent(go.transform, false);
            ringLight = lightGo.AddComponent<Light>();
            ringLight.type = LightType.Point;
            ringLight.color = ringColor;
            ringLight.range = 12f;
            ringLight.intensity = 5f;
            ringLight.enabled = false;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.85f, 0f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * visualHeight, 0.8f);
            if (lureChain == null) return;
            int segs = Mathf.Min(zoneSegments, lureChain.Length - 1);
            for (int i = 0; i < lureChain.Length - 1; i++)
            {
                if (lureChain[i] == null || lureChain[i + 1] == null) continue;
                Gizmos.color = i < segs ? new Color(1f, 0.5f, 0f) : new Color(1f, 0.5f, 0f, 0.3f);
                Gizmos.DrawLine(lureChain[i].Position + Vector3.up * 0.5f, lureChain[i + 1].Position + Vector3.up * 0.5f);
            }
        }
    }
}
