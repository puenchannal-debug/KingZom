using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    [Serializable]
    public class SoldierRoute
    {
        public string name;
        [Tooltip("ลำดับจุดที่ทหารเดิน (เริ่มและจบที่ปราสาท)")]
        public PathNode[] nodes;
    }

    /// จัดการทหาร: เก็บทหารในปราสาท (reserve) และส่งออกไปตามเส้นทางที่กำหนด
    /// มีแค่ 4 เส้นทางที่อนุญาต (ห้ามวิ่งซ้าย->ขวา หรือ ขวา->ซ้าย)
    public class SoldierManager : MonoBehaviour
    {
        public static SoldierManager Instance { get; private set; }

        public PathNode castleNode;
        public SoldierRoute[] routes;
        [Tooltip("Prefab ทหาร (สร้างได้จาก Tools > Castle Defense > Create Unit Prefabs) ว่างไว้ = ใช้ capsule สีฟ้า")]
        public Soldier soldierPrefab;
        [Min(0)] public int startingSoldiers = 5;
        [Tooltip("ยกตัวละครขึ้นจากพื้น (prefab ที่สร้างจากเมนูตั้งเท้าไว้ที่ 0 แล้ว)")]
        public float unitHeightOffset = 0f;

        [Header("Auto Heal")]
        [Tooltip("HP ที่ฟื้นต่อวินาที")]
        [Min(0)] public float healPerSecond = 5f;
        [Tooltip("ฟื้น HP ทุกๆ กี่วินาที (ฟื้นครั้งละ healPerSecond x ช่วงเวลา)")]
        [Min(0.1f)] public float healTickInterval = 1f;
        [Tooltip("ฟื้น HP ตอนอยู่ข้างนอกด้วย (ปิด = ฟื้นเฉพาะตอนพักในปราสาท)")]
        public bool healWhileOutside = false;

        float healTimer;

        readonly List<Soldier> reserve = new List<Soldier>();
        readonly List<Soldier> deployed = new List<Soldier>();

        public IReadOnlyList<Soldier> Reserve => reserve;
        public IReadOnlyList<Soldier> Deployed => deployed;
        /// จำนวนทหารที่ตายไปแล้ว (ชุบได้)
        public int DeadCount { get; private set; }
        public event Action OnChanged;

        void Awake() => Instance = this;

        void Start()
        {
            for (int i = 0; i < startingSoldiers; i++) AddSoldier();
        }

        void Update()
        {
            healTimer += Time.deltaTime;
            if (healTimer < healTickInterval) return;
            float amount = healPerSecond * healTimer;
            healTimer = 0f;
            foreach (var s in reserve) s.Health.Heal(amount);
            if (healWhileOutside) foreach (var s in deployed) s.Health.Heal(amount);
            if (amount > 0f) OnChanged?.Invoke();
        }

        /// ชุบทหารที่ตาย 1 คน กลับเข้าปราสาท (เรียกผ่าน Economy.UseReviveItem)
        public Soldier ReviveSoldier(float hpPercent)
        {
            if (DeadCount <= 0) return null;
            DeadCount--;
            var s = AddSoldier();
            s.Health.SetHP(s.Health.maxHP * hpPercent);
            OnChanged?.Invoke();
            return s;
        }

        /// เพิ่มทหารใหม่เข้าปราสาท (ต่อยอดเป็นระบบจ้างทหารได้)
        public Soldier AddSoldier()
        {
            Vector3 pos = castleNode.Position + Vector3.up * unitHeightOffset;
            Soldier s = soldierPrefab != null ? Instantiate(soldierPrefab, pos, Quaternion.identity)
                                              : UnitFactory.CreateSoldier(pos);
            s.name = $"Soldier_{reserve.Count + deployed.Count + 1}";
            s.gameObject.SetActive(false);
            reserve.Add(s);
            OnChanged?.Invoke();
            return s;
        }

        /// เรียกจากปุ่ม UI: ส่งทหาร 1 คน (HP มากสุด) ไปตามเส้นทาง routeIndex
        public void SendSoldier(int routeIndex)
        {
            if (Castle.Instance != null && Castle.Instance.IsGameOver) return;
            if (routeIndex < 0 || routeIndex >= routes.Length) return;
            if (reserve.Count == 0) { Debug.Log("ไม่มีทหารเหลือในปราสาท"); return; }

            Soldier best = reserve[0];
            foreach (var s in reserve) if (s.Health.CurrentHP > best.Health.CurrentHP) best = s;

            var path = new List<Vector3>();
            foreach (var n in routes[routeIndex].nodes)
                if (n != null) path.Add(n.Position + Vector3.up * unitHeightOffset);
            if (path.Count < 2) { Debug.LogError($"Route {routeIndex} ยังไม่ได้ตั้งค่า nodes"); return; }

            reserve.Remove(best);
            deployed.Add(best);
            best.gameObject.SetActive(true);
            best.Deploy(path);
            OnChanged?.Invoke();
        }

        public void OnSoldierReturned(Soldier s)
        {
            deployed.Remove(s);
            reserve.Add(s);
            s.gameObject.SetActive(false);
            OnChanged?.Invoke();
        }

        public void OnSoldierDied(Soldier s)
        {
            DeadCount++;
            deployed.Remove(s);
            reserve.Remove(s);
            OnChanged?.Invoke();
        }
    }
}
