using UnityEngine;

namespace CastleDefense
{
    /// ลูกธนู: บินตามเป้า (homing) ถึงแล้วทำดาเมจ ถ้าเป้าตายก่อนก็บินไปจุดสุดท้ายแล้วหายไป
    public class Arrow : MonoBehaviour
    {
        static Material material;
        static Material iceMaterial;
        static Material IceMaterial => iceMaterial != null ? iceMaterial : (iceMaterial = UnitFactory.MakeMaterial(new Color(0.5f, 0.85f, 1f)));

        Zombie target;
        float damage;
        float speed;
        float slowFactor = 1f, slowDuration;
        float brittleBonus, brittleDuration;

        /// โดนแล้วซอมบี้ "เปราะ" รับดาเมจจากทุกอย่างเพิ่ม bonus เป็นเวลา duration วินาที (ธนูของบาร์แลก Frost)
        public Arrow WithBrittle(float bonus, float duration)
        {
            brittleBonus = bonus;
            brittleDuration = duration;
            return this;
        }
        Vector3 lastAim;

        /// slowFactor < 1 = ลูกธนูน้ำแข็ง: โดนแล้วซอมบี้เดินช้าลง (0.5 = ครึ่งหนึ่ง) เป็นเวลา slowDuration วินาที
        public static Arrow Shoot(Vector3 from, Zombie target, float damage, float speed, float slowFactor = 1f, float slowDuration = 0f)
        {
            SfxManager.Play(Sfx.ArrowShoot);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Arrow";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = from;
            go.transform.localScale = new Vector3(0.08f, 0.08f, 0.7f);
            if (material == null) material = UnitFactory.MakeMaterial(new Color(0.45f, 0.3f, 0.15f));
            go.GetComponent<Renderer>().sharedMaterial = material;

            var a = go.AddComponent<Arrow>();
            a.target = target;
            a.damage = damage;
            a.speed = speed;
            a.slowFactor = slowFactor;
            a.slowDuration = slowDuration;
            if (slowFactor < 1f) go.GetComponent<Renderer>().sharedMaterial = IceMaterial;
            a.lastAim = AimPoint(target);
            go.transform.rotation = Quaternion.LookRotation(a.lastAim - from);
            return a;
        }

        // เล็งกลางลำตัว (root ของซอมบี้อยู่ที่เท้า)
        static Vector3 AimPoint(Zombie z) => z.transform.position + Vector3.up * z.transform.lossyScale.y;

        void Update()
        {
            bool alive = target != null && !target.Health.IsDead;
            if (alive) lastAim = AimPoint(target);

            Vector3 d = lastAim - transform.position;
            float step = speed * Time.deltaTime;
            if (d.magnitude <= step)
            {
                if (alive)
                {
                    if (slowFactor < 1f) target.ApplySlow(slowFactor, slowDuration);
                    target.Health.TakeDamage(damage);
                    if (brittleBonus > 0f && !target.Health.IsDead) target.Health.MakeVulnerable(brittleBonus, brittleDuration);
                }
                Destroy(gameObject);
                return;
            }
            transform.position += d.normalized * step;
            transform.rotation = Quaternion.LookRotation(d);
        }
    }
}
