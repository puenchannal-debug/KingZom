using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    public enum GameMode
    {
        Level1,
        Level2,
        Level3,
        Endless,
        Level4,
        Level5,
    }

    public static class GameSession
    {
        public static GameMode Mode = GameMode.Level1;
        public static List<UnitKind> LastLoadout;
        public static bool SkipLoadoutOnce;

        const string ClearedKey = "CastleDefense_ClearedLevel";

        public static int ClearedLevel => PlayerPrefs.GetInt(ClearedKey, 0);

        public static int LevelNumber(GameMode m) => m == GameMode.Level1 ? 1 : m == GameMode.Level2 ? 2 : m == GameMode.Level3 ? 3 : m == GameMode.Level5 ? 4 : 0;
        public static bool IsNewMapMode(GameMode m) => m == GameMode.Level1 || m == GameMode.Level2 || m == GameMode.Level3 || m == GameMode.Level5;

        public const string Level4Scene = "Level4";
        public const string Level5Scene = "Level5";
        public static bool IsLevelScene(string sceneName) => sceneName == Level4Scene || sceneName == Level5Scene;
        public static string SceneFor(GameMode m) => m == GameMode.Level4 ? Level4Scene : IsNewMapMode(m) ? Level5Scene : null;

        public static bool UnlockAllForTesting => Application.isEditor;

        public static bool IsModeUnlocked(GameMode m) => UnlockAllForTesting || LevelNumber(m) <= ClearedLevel + 1;

        public static bool TryNextLevel(GameMode m, out GameMode next)
        {
            next = m;
            if (m == GameMode.Level1) { next = GameMode.Level2; return true; }
            if (m == GameMode.Level2) { next = GameMode.Level3; return true; }
            if (m == GameMode.Level3) { next = GameMode.Level5; return true; }
            return false;
        }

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

    [Serializable]
    public class ZombieLane
    {
        public string name;
        // Array: จุดบนเลน (ตัวแรก = จุดเกิด)
        public PathNode[] nodes;

        public ZombieLane() { }
        public ZombieLane(string name, params PathNode[] nodes) { this.name = name; this.nodes = nodes; }

        public PathNode Gate => nodes != null && nodes.Length > 0 ? nodes[0] : null;
    }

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

        // Array: จำนวนซอมบี้ที่ออกแต่ละเลน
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
