using UnityEngine;

namespace CastleDefense
{
    /// ต่อท่าทางของโมเดลที่มีริก (Animator อยู่ในลูก "Model") เข้ากับเกม
    /// - เดิน/ยืน: ดูจากความเร็วที่ตัวละครเคลื่อนจริง (ไม่ต้องแก้สคริปต์เดิน)
    /// - ตี: สคริปต์ตีเรียก UnitAnimator.Attack(this)
    /// - ตาย: แยกโมเดลออกเป็นศพ เล่นท่าตาย แล้วลบทิ้ง (ตัวจริงถูก Destroy ตามเดิม)
    [DisallowMultipleComponent]
    public class UnitAnimator : MonoBehaviour
    {
        [Tooltip("ความเร็วขั้นต่ำ (หน่วย/วินาที เทียบขนาดตัว) ที่จะเล่นท่าเดิน")]
        public float walkThreshold = 0.15f;
        [Tooltip("ศพอยู่กี่วินาทีก่อนหายไป")]
        [Min(0.1f)] public float corpseSeconds = 2.5f;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int AttackId = Animator.StringToHash("Attack");
        static readonly int DieId = Animator.StringToHash("Die");

        Animator anim;
        Health health;
        Vector3 last;
        float speed;

        void Awake()
        {
            anim = GetComponentInChildren<Animator>(true);
            health = GetComponent<Health>();
            if (health != null) health.OnDied += OnDied;
            last = transform.position;
        }

        void OnDestroy()
        {
            if (health != null) health.OnDied -= OnDied;
        }

        void OnEnable() { last = transform.position; speed = 0f; }

        void LateUpdate()
        {
            if (anim == null || !anim.isActiveAndEnabled) return;
            float dt = Time.deltaTime;
            Vector3 d = transform.position - last; d.y = 0f;
            last = transform.position;
            if (dt <= 0f) return;
            float scale = Mathf.Max(0.01f, transform.lossyScale.x);
            float raw = d.magnitude / dt / scale;
            speed = Mathf.Lerp(speed, raw, 1f - Mathf.Exp(-12f * dt));
            anim.SetFloat(SpeedId, speed < walkThreshold ? 0f : speed);
        }

        public void PlayAttack()
        {
            if (anim != null && anim.isActiveAndEnabled) anim.SetTrigger(AttackId);
        }

        /// เรียกจากสคริปต์ตี เช่น UnitAnimator.Attack(this)
        public static void Attack(Component unit)
        {
            if (unit == null) return;
            var u = unit.GetComponent<UnitAnimator>();
            if (u != null) u.PlayAttack();
        }

        void OnDied(Health h)
        {
            if (anim == null || !gameObject.activeInHierarchy) return;
            var corpse = new GameObject(name + "_Corpse");
            corpse.transform.SetPositionAndRotation(transform.position, transform.rotation);
            corpse.transform.localScale = transform.lossyScale;
            anim.transform.SetParent(corpse.transform, true);
            anim.SetTrigger(DieId);
            Destroy(corpse, corpseSeconds);
            anim = null;
        }
    }
}
