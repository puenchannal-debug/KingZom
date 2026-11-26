using System.Collections.Generic;
using UnityEngine;

namespace CastleDefense
{
    /// สกิลบาร์แลก Arrow: ธนูตกลงมาเป็นวงกลม แบ่งดาเมจเป็นหลายจังหวะ
    public class ArrowRain : MonoBehaviour
    {
        const int Ticks = 10;
        const float Duration = 1.2f;
        const int Arrows = 36;
        static readonly Color ArrowColor = new Color(0.35f, 0.24f, 0.14f);

        float radius, damagePerTick, timer, tickTimer, spawnTimer;
        int ticksDone, arrowsDone;
        Material arrowMat;

        public static ArrowRain Spawn(Vector3 center, float radius, float totalDamage)
        {
            var go = new GameObject("ArrowRain");
            go.transform.position = center;
            var r = go.AddComponent<ArrowRain>();
            r.radius = radius;
            r.damagePerTick = totalDamage / Ticks;
            CombatVfx.Ring(center, 0.3f, radius, 0.35f, 0.25f, new Color(1f, 0.85f, 0.3f));
            return r;
        }

        void Update()
        {
            timer += Time.deltaTime;
            spawnTimer -= Time.deltaTime;
            while (spawnTimer <= 0f && arrowsDone < Arrows)
            {
                spawnTimer += Duration / Arrows;
                arrowsDone++;
                DropArrow();
            }
            tickTimer -= Time.deltaTime;
            if (tickTimer <= 0f && ticksDone < Ticks)
            {
                tickTimer = Duration / Ticks;
                ticksDone++;
                Vector3 c = transform.position;
                for (int i = Zombie.All.Count - 1; i >= 0; i--)
                {
                    var z = Zombie.All[i];
                    if (z == null || z.Health.IsDead) continue;
                    Vector3 d = z.transform.position - c; d.y = 0f;
                    if (d.magnitude <= radius) z.Health.TakeDamage(damagePerTick);
                }
            }
            if (ticksDone >= Ticks && arrowsDone >= Arrows && timer > Duration + 0.6f) Destroy(gameObject);
        }

        void DropArrow()
        {
            Vector2 r = Random.insideUnitCircle * radius;
            Vector3 ground = transform.position + new Vector3(r.x, 0f, r.y);
            var a = GameObject.CreatePrimitive(PrimitiveType.Cube);
            a.name = "RainArrow";
            Destroy(a.GetComponent<Collider>());
            a.transform.localScale = new Vector3(0.08f, 1.1f, 0.08f);
            if (arrowMat == null) { arrowMat = new Material(a.GetComponent<Renderer>().sharedMaterial); arrowMat.color = ArrowColor; }
            a.GetComponent<Renderer>().sharedMaterial = arrowMat;
            a.AddComponent<FallingArrow>().Init(ground);
        }

        void OnDestroy() { if (arrowMat != null) Destroy(arrowMat); }
    }

    /// ธนูที่ตกจากฟ้า (แค่ภาพ)
    public class FallingArrow : MonoBehaviour
    {
        Vector3 target;
        float speed = 28f, stuck;

        public void Init(Vector3 ground)
        {
            target = ground + Vector3.up * 0.4f;
            transform.position = target + new Vector3(Random.Range(-1f, 1f), 12f, Random.Range(-1f, 1f));
            transform.up = (transform.position - target).normalized;
        }

        void Update()
        {
            if (stuck > 0f) { stuck -= Time.deltaTime; if (stuck <= 0f) Destroy(gameObject); return; }
            transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
            if ((transform.position - target).sqrMagnitude < 0.01f) stuck = 0.6f;
        }
    }

    /// สกิลบาร์แลก Frost: พื้นน้ำแข็งสี่เหลี่ยมยาว ซอมบี้ที่อยู่บนพื้นช้าลง
    public class FrostField : MonoBehaviour
    {
        static readonly Color IceColor = new Color(0.55f, 0.85f, 1f, 0.45f);
        Vector2 size;
        float lifeLeft, slow, pulse;

        float brittle;

        public static FrostField Spawn(Vector3 center, Vector3 dir, Vector2 size, float duration, float slowFactor, float damage, float brittleBonus = 0f)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "IceField";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = center + Vector3.up * 0.06f;
            go.transform.rotation = Quaternion.LookRotation(dir.normalized);
            go.transform.localScale = new Vector3(size.x, 0.08f, size.y);
            go.GetComponent<Renderer>().sharedMaterial = Highlight.Ghost(IceColor);
            var f = go.AddComponent<FrostField>();
            f.size = size;
            f.lifeLeft = duration;
            f.slow = slowFactor;
            f.brittle = brittleBonus;
            foreach (var z in f.Inside()) z.Health.TakeDamage(damage);
            CombatVfx.Ring(center, 0.3f, size.y * 0.5f, 0.4f, 0.2f, new Color(0.6f, 0.9f, 1f));
            return f;
        }

        List<Zombie> Inside()
        {
            var list = new List<Zombie>();
            foreach (var z in Zombie.All)
            {
                if (z == null || z.Health.IsDead) continue;
                Vector3 local = transform.InverseTransformPoint(z.transform.position); // สเกลของกล่อง = ขนาดพื้น -> ข้างใน = |x|,|z| <= 0.5
                if (Mathf.Abs(local.x) <= 0.5f && Mathf.Abs(local.z) <= 0.5f) list.Add(z);
            }
            return list;
        }

        void Update()
        {
            lifeLeft -= Time.deltaTime;
            if (lifeLeft <= 0f) { Destroy(gameObject); return; }
            pulse -= Time.deltaTime;
            if (pulse > 0f) return;
            pulse = 0.2f;
            foreach (var z in Inside())
            {
                z.ApplySlow(slow, 0.5f);
                if (brittle > 0f) z.Health.MakeVulnerable(brittle, 0.5f); // ยืนบนน้ำแข็ง = เปราะ
            }
        }
    }

    /// สกิลบาร์แลก Bomb: ทุ่นระเบิด
    /// - วางแล้วมีวงแดงบนพื้น (รัศมี = ครึ่งหนึ่งของความกว้างทางกลาง คลุมทั้งทาง)
    /// - ใครเข้าวง (ซอมบี้ หรือ ทหารเรา) -> นับถอยหลัง 2 วิ (ตัวเลขลอยเหนือระเบิด) -> ระเบิดทุกคนที่อยู่ในวงตอนนั้น
    public class BombTrap : MonoBehaviour
    {
        const float ArmTime = 0.6f;
        static readonly Color AreaColor = new Color(1f, 0.2f, 0.15f);
        float damage, radius, fuse, stun, age, fuseLeft = -1f;
        Renderer dotRenderer;
        Material lightMat, bodyMat;
        LineRenderer ring;
        GameObject disc;
        UnityEngine.UI.Text countText;

        public static BombTrap Spawn(Vector3 pos, float damage, float radius, float fuse, float stun = 0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "BombTrap";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = pos + Vector3.up * 0.35f;
            go.transform.localScale = new Vector3(1.1f, 0.6f, 1.1f);
            var body = go.GetComponent<Renderer>();
            var m = new Material(body.sharedMaterial); m.color = new Color(0.12f, 0.1f, 0.1f);
            body.sharedMaterial = m;

            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(dot.GetComponent<Collider>());
            dot.transform.SetParent(go.transform, false);
            dot.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            dot.transform.localScale = Vector3.one * 0.35f;

            var t = go.AddComponent<BombTrap>();
            t.damage = damage;
            t.radius = radius;
            t.fuse = Mathf.Max(0.1f, fuse);
            t.stun = stun;
            t.bodyMat = m;
            t.dotRenderer = dot.GetComponent<Renderer>();
            t.lightMat = new Material(t.dotRenderer.sharedMaterial);
            t.dotRenderer.sharedMaterial = t.lightMat;
            t.BuildArea(pos);
            CombatVfx.Ring(pos, 0.2f, radius, 0.3f, 0.2f, AreaColor);
            return t;
        }

        // วงแดงบนพื้น (ไม่หมุน/ยืดตามตัวระเบิด)
        void BuildArea(Vector3 ground)
        {
            var r = new GameObject("BombArea");
            r.transform.SetParent(transform, true);
            ring = r.AddComponent<LineRenderer>();
            ring.useWorldSpace = true;
            ring.loop = true;
            ring.positionCount = 64;
            ring.widthMultiplier = 0.3f;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.receiveShadows = false;
            ring.sharedMaterial = Highlight.Ghost(new Color(AreaColor.r, AreaColor.g, AreaColor.b, 0.95f));
            for (int i = 0; i < 64; i++)
            {
                float a = i * Mathf.PI * 2f / 64f;
                ring.SetPosition(i, ground + new Vector3(Mathf.Cos(a) * radius, 0.15f, Mathf.Sin(a) * radius));
            }

            disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "BombAreaFill";
            Destroy(disc.GetComponent<Collider>());
            disc.transform.position = ground + Vector3.up * 0.05f;
            disc.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            disc.GetComponent<Renderer>().sharedMaterial = Highlight.Ghost(new Color(AreaColor.r, AreaColor.g, AreaColor.b, 0.18f));
            disc.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // ตัวเลขนับถอยหลังลอยเหนือระเบิด (UI แบบเดียวกับตัวเลขอื่นในเกม)
            var ui = BarracksController.Instance != null ? BarracksController.Instance.UiRoot : null;
            if (ui != null)
            {
                countText = UiTheme.Title(ui, "BombCountdown", 46, new Color(1f, 0.85f, 0.25f), UiTheme.Night, 3f, new Vector2(2f, -2f));
                countText.alignment = TextAnchor.MiddleCenter;
                countText.rectTransform.sizeDelta = new Vector2(80f, 60f);
                var f = countText.gameObject.AddComponent<WorldFollower>();
                f.target = transform;
                f.worldOffset = Vector3.up * 1.6f;
                f.pivot = new Vector2(0.5f, 0f);
                countText.text = "";
            }
        }

        void Update()
        {
            age += Time.deltaTime;
            float blink = fuseLeft >= 0f ? 0.2f : 0.8f; // นับถอยหลัง = กะพริบเร็ว
            bool on = Mathf.Repeat(age, blink) < blink * 0.5f;
            if (lightMat != null) lightMat.color = on ? new Color(1f, 0.15f, 0.1f) : new Color(0.3f, 0.05f, 0.05f);

            if (fuseLeft >= 0f)
            {
                fuseLeft -= Time.deltaTime;
                if (countText != null) countText.text = Mathf.CeilToInt(Mathf.Max(0.01f, fuseLeft)).ToString();
                if (fuseLeft <= 0f) Explode();
                return;
            }
            if (age < ArmTime) return;
            if (Someone(radius)) fuseLeft = fuse; // มีคนเข้าวง -> เริ่มนับ
        }

        bool Someone(float r)
        {
            Vector3 p = transform.position;
            foreach (var z in Zombie.All) if (z != null && !z.Health.IsDead && Flat(z.transform.position, p) <= r) return true;
            foreach (var s in Soldier.All) if (s != null && s.IsDeployed && !s.Health.IsDead && Flat(s.transform.position, p) <= r) return true;
            return false;
        }

        void Explode()
        {
            Vector3 p = transform.position;
            for (int i = Zombie.All.Count - 1; i >= 0; i--)
            {
                var z = Zombie.All[i];
                if (z == null || z.Health.IsDead || Flat(z.transform.position, p) > radius) continue;
                z.Health.TakeDamage(damage);
                if (!z.Health.IsDead) z.Stun(stun); // รอดจากระเบิด = มึนยืนนิ่ง
            }
            for (int i = Soldier.All.Count - 1; i >= 0; i--)
            {
                var s = Soldier.All[i];
                if (s != null && s.IsDeployed && !s.Health.IsDead && Flat(s.transform.position, p) <= radius) s.Health.TakeDamage(damage);
            }
            CombatVfx.Explosion(p);
            CombatVfx.Ring(p, 0.3f, radius, 0.4f, 0.35f, CombatVfx.ExplosionColor);
            Destroy(gameObject);
        }

        static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

        void OnDestroy()
        {
            if (lightMat != null) Destroy(lightMat);
            if (bodyMat != null) Destroy(bodyMat);
            if (disc != null) Destroy(disc);
            if (countText != null) Destroy(countText.gameObject);
        }
    }

    /// บาร์แลก Bomb ยิงอัตโนมัติ: โยนระเบิดลูกเล็กเป็นวิถีโค้ง ตกแล้วระเบิดเป็นวงเล็ก (โดนแค่ซอมบี้)
    public class ThrownBomb : MonoBehaviour
    {
        const float FlightTime = 0.7f, ArcHeight = 4f;
        Vector3 from, to;
        float t, damage, radius;
        Material mat;

        public static ThrownBomb Throw(Vector3 from, Vector3 target, float damage, float radius)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "ThrownBomb";
            Destroy(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * 0.6f;
            var r = go.GetComponent<Renderer>();
            var b = go.AddComponent<ThrownBomb>();
            b.mat = new Material(r.sharedMaterial) { color = new Color(0.12f, 0.1f, 0.1f) };
            r.sharedMaterial = b.mat;
            b.from = from;
            b.to = new Vector3(target.x, target.y + 0.2f, target.z);
            b.damage = damage;
            b.radius = radius;
            go.transform.position = from;
            return b;
        }

        void Update()
        {
            t += Time.deltaTime / FlightTime;
            float k = Mathf.Clamp01(t);
            Vector3 p = Vector3.Lerp(from, to, k) + Vector3.up * ArcHeight * 4f * k * (1f - k);
            transform.position = p;
            if (k < 1f) return;
            for (int i = Zombie.All.Count - 1; i >= 0; i--)
            {
                var z = Zombie.All[i];
                if (z == null || z.Health.IsDead) continue;
                Vector3 d = z.transform.position - to; d.y = 0f;
                if (d.magnitude <= radius) z.Health.TakeDamage(damage);
            }
            CombatVfx.Ring(to, 0.2f, radius, 0.3f, 0.25f, CombatVfx.ExplosionColor);
            SfxManager.Play(Sfx.Explode, 0.6f); // ระเบิดลูกเล็ก (บาร์แลก Bomb ขว้างอัตโนมัติ) เบากว่าระเบิดใหญ่
            Destroy(gameObject);
        }

        void OnDestroy() { if (mat != null) Destroy(mat); }
    }
}
