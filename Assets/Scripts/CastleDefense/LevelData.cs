using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    public enum GameMode
    {
        Level1,   // Introduction: 3 wave ซอมบี้ธรรมดาอย่างเดียว ใช้ได้แค่ Soldier
        Level2,   // 5 wave ธรรมดา + Tank (เดิมคือด่าน 1) ต้องชนะด่าน 1 ก่อน
        Level3,   // 5 wave ธรรมดา + ระเบิด + Tank (เดิมคือด่าน 2) ต้องชนะด่าน 2 ก่อน
        Endless,  // wave ไม่รู้จบ (สูตร 15 + n)
        Level4,   // แมพใหม่ (ซีน Level4): บ้านติดเชื้อ + ช่องสร้างตึก ต้องชนะด่าน 3 ก่อน (ต่อท้าย enum เพื่อไม่ให้เลขเดิมเลื่อน)
        Level5,   // แมพขยายจาก Blender (ซีน Level5): บาร์แลก 3 แบบ + บัลลังก์ราชา ต้องชนะด่าน 4 ก่อน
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

        public static int LevelNumber(GameMode m) => m == GameMode.Level1 ? 1 : m == GameMode.Level2 ? 2 : m == GameMode.Level3 ? 3 : m == GameMode.Level4 ? 4 : m == GameMode.Level5 ? 5 : 0;

        /// ชื่อซีนของด่านที่ใช้แมพแยก (ด่าน 4)
        public const string Level4Scene = "Level4";
        public const string Level5Scene = "Level5";
        /// ซีนนี้เป็นซีนของด่านที่ใช้แมพแยกไหม (ด่าน 4 / 5)
        public static bool IsLevelScene(string sceneName) => sceneName == Level4Scene || sceneName == Level5Scene;
        /// ซีนที่ด่านนี้ต้องเล่น (null = ซีนหลัก = ซีนแรกใน Build Settings)
        public static string SceneFor(GameMode m) => m == GameMode.Level4 ? Level4Scene : m == GameMode.Level5 ? Level5Scene : null;

        /// เล่นด่านนี้ได้ไหม (ต้องชนะด่านก่อนหน้า / Endless เล่นได้ตลอด)
        /// ใน Unity Editor ปลดล็อกทุกด่านไว้ให้เทสต์ (build เว็บยังต้องชนะด่านก่อนหน้า)
        public static bool UnlockAllForTesting => Application.isEditor;

        public static bool IsModeUnlocked(GameMode m) => UnlockAllForTesting || m == GameMode.Endless || LevelNumber(m) <= ClearedLevel + 1;

        /// ด่านถัดไป (ไม่มี = false)
        public static bool TryNextLevel(GameMode m, out GameMode next)
        {
            next = m;
            if (m == GameMode.Level1) { next = GameMode.Level2; return true; }
            if (m == GameMode.Level2) { next = GameMode.Level3; return true; }
            if (m == GameMode.Level3) { next = GameMode.Level4; return true; }
            if (m == GameMode.Level4) { next = GameMode.Level5; return true; }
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
    }
}
