using UnityEngine;

namespace CastleDefense
{
    /// ตัวละคร/ประตูกะพริบแดงตอนโดนตี (Health ใส่ให้อัตโนมัติ)
    /// ใช้ MaterialPropertyBlock -> ไม่แก้วัสดุจริง หายแล้วกลับเป็นสีเดิม
    [DisallowMultipleComponent]
    public class HitFlash : MonoBehaviour
    {
        public Color flashColor = new Color(1f, 0.1f, 0.1f);
        [Tooltip("ระยะเวลากะพริบ (วินาทีจริง ไม่ขึ้นกับ x2)")]
        [Min(0.01f)] public float duration = 0.12f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        Health health;
        Renderer[] renderers;
        MaterialPropertyBlock block;
        float timer;
        bool flashing;

        void Awake()
        {
            health = GetComponent<Health>();
            block = new MaterialPropertyBlock();
        }

        void OnEnable() { if (health != null) health.OnDamaged += OnHit; }

        void OnDisable()
        {
            if (health != null) health.OnDamaged -= OnHit;
            SetFlash(false);
        }

        void OnHit(Health h, float amount)
        {
            timer = duration;
            SetFlash(true);
        }

        void Update()
        {
            if (!flashing) return;
            timer -= Time.unscaledDeltaTime;
            if (timer <= 0f) SetFlash(false);
        }

        void SetFlash(bool on)
        {
            if (renderers == null) renderers = GetComponentsInChildren<Renderer>(true);
            flashing = on;
            foreach (var r in renderers)
            {
                if (r == null || r is LineRenderer) continue;
                if (on)
                {
                    r.GetPropertyBlock(block);
                    block.SetColor(BaseColorId, flashColor);
                    block.SetColor(ColorId, flashColor);
                    r.SetPropertyBlock(block);
                }
                else r.SetPropertyBlock(null);
            }
        }
    }
}
