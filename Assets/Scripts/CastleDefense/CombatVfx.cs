using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// เอฟเฟกต์วงแหวนบนพื้น (ใช้ pool ไม่สร้างใหม่ทุกครั้ง)
    /// - AttackRing: วงสีแดงขยายออกรอบตัวคนที่กำลังตี/ยิง
    /// - Explosion: วงสีส้มใหญ่ ตอนซอมบี้ระเบิดประตู
    public class CombatVfx : MonoBehaviour
    {
        public static readonly Color AttackColor = new Color(1f, 0.15f, 0.1f);
        public static readonly Color ExplosionColor = new Color(1f, 0.55f, 0.1f);
        const int Segments = 32;

        static readonly Stack<CombatVfx> pool = new Stack<CombatVfx>();
        static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { pool.Clear(); materials.Clear(); }

        LineRenderer lr;
        float t, life, r0, r1, w0;

        public static void AttackRing(Vector3 feet, float radius) =>
            Ring(feet, radius * 0.4f, radius, 0.3f, 0.12f, AttackColor);

        public static void Explosion(Vector3 pos)
        {
            SfxManager.Play(Sfx.Explode);
            Ring(pos, 0.5f, 5f, 0.5f, 0.5f, ExplosionColor);
            Ring(pos, 0.2f, 3f, 0.35f, 0.35f, AttackColor);
        }

        public static void Ring(Vector3 center, float fromRadius, float toRadius, float duration, float width, Color color)
        {
            CombatVfx v = null;
            while (pool.Count > 0 && v == null) v = pool.Pop(); // ข้ามตัวที่ถูกทำลายไปพร้อมซีน
            if (v == null) v = Create();

            if (!materials.TryGetValue(color, out var m) || m == null)
            {
                m = UnitFactory.MakeMaterial(color);
                materials[color] = m;
            }
            v.lr.sharedMaterial = m;
            v.transform.position = center + Vector3.up * 0.08f;
            v.t = 0f;
            v.life = Mathf.Max(0.01f, duration);
            v.r0 = fromRadius; v.r1 = toRadius; v.w0 = width;
            v.gameObject.SetActive(true);
            v.Draw(fromRadius, width);
        }

        static CombatVfx Create()
        {
            var go = new GameObject("VfxRing");
            var v = go.AddComponent<CombatVfx>();
            v.lr = go.AddComponent<LineRenderer>();
            v.lr.loop = true;
            v.lr.useWorldSpace = false;
            v.lr.positionCount = Segments;
            v.lr.startWidth = 1f;
            v.lr.endWidth = 1f;
            v.lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            v.lr.receiveShadows = false;
            return v;
        }

        void Draw(float radius, float width)
        {
            lr.widthMultiplier = width;
            for (int i = 0; i < Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / life);
            Draw(Mathf.Lerp(r0, r1, k), w0 * (1f - k));
            if (k >= 1f)
            {
                gameObject.SetActive(false);
                pool.Push(this);
            }
        }
    }
}
