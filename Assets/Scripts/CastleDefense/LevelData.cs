using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    public enum GameMode
    {
        // ทุกด่านเล่นบนแมพใหม่ (ซีน Level5 = แมพขยายจาก Blender) / ชื่อ enum เดิมไว้ ไม่ให้เลขเลื่อน
        Level1,   // ด่าน 1 สอนซื้อ/ส่งทหาร: ซอมบี้ธรรมดา ใช้ได้แค่ Soldier ไม่มีบาร์แลก
        Level2,   // ด่าน 2 สอนบาร์แลก + นักธนู: Soldier, Archer + บาร์แลก Arrow
        Level3,   // ด่าน 3 (wave เดิมของด่าน 3): ธรรมดา + ระเบิด + Tank / ปลดล็อก Frost, Bomber, S Soldier + บาร์แลกครบ
        Endless,  // ไม่ใช้แล้ว (เอาออกจากหน้าเลือกด่าน)
        Level4,   // ไม่ใช้แล้ว: แมพบ้านติดเชื้อ (ซีน Level4) เก็บไฟล์ไว้เฉยๆ
        Level5,   // ด่าน 4 (เดิมด่าน 5): บาร์แลกครบ wave ยากสุด
    }

    /// ค่าที่ต้องจำข้ามการโหลดซีนใหม่ (Restart / Menu)
    public static class GameSession
    {
        /// โหมดที่เลือกจากหน้าเลือกตัวละคร
        public static GameMode Mode = GameMode.Level1;
        /// ทีมล่าสุดที่กด START (ใช้ตอน Restart)
        public static List<UnitKind> LastLoadout;
        /// true = โหลดซีนครั้งหน้าข้ามหน้าเลือกตัวละคร (Restart)
        public static bool SkipLoadoutOnce;

        const string ClearedKey = "CastleDefense_ClearedLevel";

        /// ด่านสูงสุดที่ชนะแล้ว (บันทึกไว้ในเครื่อง ปิดเกมแล้วยังอยู่) 0 = ยังไม่ชนะด่านไหน
        public static int ClearedLevel => PlayerPrefs.GetInt(ClearedKey, 0);

        /// เลขด่านที่โชว์ผู้เล่น (Level5 = ด่าน 4 / Level4, Endless ไม่ใช้แล้ว = 0)
        public static int LevelNumber(GameMode m) => m == GameMode.Level1 ? 1 : m == GameMode.Level2 ? 2 : m == GameMode.Level3 ? 3 : m == GameMode.Level5 ? 4 : 0;
        /// ด่านที่เล่นบนแมพใหม่
        public static bool IsNewMapMode(GameMode m) => m == GameMode.Level1 || m == GameMode.Level2 || m == GameMode.Level3 || m == GameMode.Level5;

        /// ชื่อซีนของด่านที่ใช้แมพแยก (ด่าน 4)
        public const string Level4Scene = "Level4";
        public const string Level5Scene = "Level5";
        /// ซีนนี้เป็นซีนของด่านที่ใช้แมพแยกไหม (ด่าน 4 / 5)
        public static bool IsLevelScene(string sceneName) => sceneName == Level4Scene || sceneName == Level5Scene;
        /// ซีนที่ด่านนี้ต้องเล่น (null = ซีนหลัก = ซีนแรกใน Build Settings)
        public static string SceneFor(GameMode m) => m == GameMode.Level4 ? Level4Scene : IsNewMapMode(m) ? Level5Scene : null;

        /// เล่นด่านนี้ได้ไหม (ต้องชนะด่านก่อนหน้า / Endless เล่นได้ตลอด)
        /// ใน Unity Editor ปลดล็อกทุกด่านไว้ให้เทสต์ (build เว็บยังต้องชนะด่านก่อนหน้า)
        public static bool UnlockAllForTesting => Application.isEditor;

        public static bool IsModeUnlocked(GameMode m) => UnlockAllForTesting || LevelNumber(m) <= ClearedLevel + 1;

        /// ด่านถัดไป (ไม่มี = false)
        public static bool TryNextLevel(GameMode m, out GameMode next)
        {
            next = m;
            if (m == GameMode.Level1) { next = GameMode.Level2; return true; }
            if (m == GameMode.Level2) { next = GameMode.Level3; return true; }
            if (m == GameMode.Level3) { next = GameMode.Level5; return true; } // ด่าน 3 -> ด่าน 4 (Level5)
            return false;
        }

        /// ชนะด่าน -> จำไว้
        public static void MarkCleared(GameMode m)
        {
            int n = LevelNumber(m);
            if (n > ClearedLevel) { PlayerPrefs.SetInt(ClearedKey, n); PlayerPrefs.Save(); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Mode = GameMode.Level1;
            LastLoadout = null;
            SkipLoadoutOnce = false;
        }
    }

    /// 1 เลนของซอมบี้: ชื่อเลน + จุดบนทาง (nodes[0] = จุดเกิด)
    /// ตัวอย่าง: lanes[0] = { name = "Mid", nodes = [Spawn_Mid] }
    [Serializable]
    public class ZombieLane
    {
        public string name;
        public PathNode[] nodes;

        public ZombieLane() { }
        public ZombieLane(string name, params PathNode[] nodes) { this.name = name; this.nodes = nodes; }

        /// จุดเกิดของเลนนี้ (จุดแรกใน nodes)
        public PathNode Gate => nodes != null && nodes.Length > 0 ? nodes[0] : null;
    }

    /// ข้อมูล 1 wave ของด่าน
    [Serializable]
    public class WaveDef
    {
        [Tooltip("ซอมบี้ธรรมดา")]
        [Min(0)] public int normal;
        [Tooltip("ซอมบี้ระเบิดประตู")]
        [Min(0)] public int bombers;
        [Tooltip("ซอมบี้ Tank (ช้า เลือดเยอะ)")]
        [Min(0)] public int tanks;
        [Tooltip("ประตูเกิดที่ใช้")]
        public bool fromMid = true;
        public bool fromLeft;
        public bool fromRight;
        [Tooltip("ประตูเกิดที่ 4 (ใช้กับแมพที่มีจุดเกิด 4 จุด เช่น ด่าน 4)")]
        public bool fromExtra;
        [Tooltip("ระยะห่างระหว่างตัวในรอบเดียวกัน (วินาที)")]
        [Min(0.05f)] public float spawnInterval = 0.8f;
        [Tooltip("พักระหว่างรอบปล่อย (วินาที)")]
        [Min(0f)] public float roundDelay = 6f;

        public WaveDef() { }

        public WaveDef(int normal, int bombers, int tanks, bool mid, bool left, bool right, float spawnInterval, float roundDelay)
        {
            this.normal = normal; this.bombers = bombers; this.tanks = tanks;
            fromMid = mid; fromLeft = left; fromRight = right;
            this.spawnInterval = spawnInterval; this.roundDelay = roundDelay;
        }

        public int Total => normal + bombers + tanks;

        /// ซอมบี้ที่ออกแต่ละเลน [กลาง, ซ้าย, ขวา] (SpawnWave() แจกวนทีละเลน)
        /// ตัวอย่าง: 6 ตัว ออกกลาง+ซ้าย -> zombiesPerLane = [3, 3, 0]
        public int[] zombiesPerLane
        {
            get
            {
                var used = new List<int>();
                if (fromMid) used.Add(0);
                if (fromLeft) used.Add(1);
                if (fromRight) used.Add(2);
                if (fromExtra) used.Add(3);
                if (used.Count == 0) used.Add(0);
                var per = new int[fromExtra ? 4 : 3];
                for (int i = 0; i < Total; i++) per[used[i % used.Count]]++;
                return per;
            }
        }
    }
}
