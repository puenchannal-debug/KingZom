using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// สไตล์ UI จากเทมเพลต Figma (kingzomUI) ใช้ร่วมกันทุกแผง
    /// - Panel: พื้นเทาเข้มลายคลื่นเกาหลี ขอบมน (money_box, ยืดแบบ 9-slice)
    /// - Button: กล่องขอบมนแบบป้าย 0 / 10 (button_box สีอ่อน ย้อมสีได้)
    /// - Label: ฟอนต์ Fredoka ไล่สี + ขอบเข้ม (+ เงาล่าง)
    /// ตัวอย่าง: var b = UiStyle.Button(parent, "Open", UiStyle.Green, out Image bg); UiStyle.Label(bg.transform, "Label", 24).text = "OPEN";
    public static class UiStyle
    {
        public const string SpriteDir = "CastleDefense/UI/Hud/";
        const string FontPath = "CastleDefense/Fonts/Fredoka-SemiBold";

        public static readonly Color GoldTop = new Color32(0xFF, 0xE1, 0x00, 0xFF);
        public static readonly Color GoldBottom = new Color32(0xFF, 0x96, 0x02, 0xFF);
        public static readonly Color SilverBottom = new Color32(0xBF, 0xB9, 0xB9, 0xFF);
        public static readonly Color Ink = new Color32(0x24, 0x24, 0x24, 0xFF);

        // สีปุ่ม (ย้อมบนกล่องสีอ่อน)
        public static readonly Color Gray = new Color(0.42f, 0.42f, 0.44f);
        public static readonly Color Green = new Color(0.3f, 0.72f, 0.36f);
        public static readonly Color Blue = new Color(0.3f, 0.6f, 1f);
        public static readonly Color SkyBlue = new Color(0.35f, 0.78f, 1f);
        public static readonly Color Red = new Color(0.95f, 0.35f, 0.3f);
        public static readonly Color Orange = new Color(0.9f, 0.55f, 0.2f);
        public static readonly Color Gold = new Color(1f, 0.78f, 0.2f);
        public static readonly Color Steel = new Color(0.62f, 0.68f, 0.76f);
        public static readonly Color Disabled = new Color(0.3f, 0.3f, 0.3f);
        public static readonly Color FrostTint = new Color(0.7f, 0.9f, 1f, 1f);

        /// รูปการ์ดกรอบศาลาของแต่ละตัวละคร (Frost Archer ใช้การ์ด Archer ไม่มีชื่อ + ย้อมฟ้า)
        public static string CardSprite(UnitKind k)
        {
            switch (k)
            {
                case UnitKind.Soldier: return "card_soldier";
                case UnitKind.Elite: return "card_elite";
                case UnitKind.Bomber: return "card_bomber";
                case UnitKind.Archer: return "card_archer";
                case UnitKind.FrostArcher: return "card_archer_noname";
                default: return "card_blank";
            }
        }

        static Font font;
        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.Load<Font>(FontPath);
                if (font == null) font = UiKit.Font;
                return font;
            }
        }

        public static Sprite Sprite(string name)
        {
            var s = Resources.Load<Sprite>(SpriteDir + name);
            return s != null ? s : UiKit.LoadSprite(SpriteDir + name);
        }

        static Image Sliced(Image img, string sprite)
        {
            img.sprite = Sprite(sprite);
            if (img.sprite != null && img.sprite.border != Vector4.zero)
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2f; // รูปทำไว้ 2 เท่า
            }
            return img;
        }

        /// แผงพื้นลายคลื่น (ใช้แทนพื้นดำโปร่ง)
        public static Image Panel(Transform parent, string name, bool raycast = true)
        {
            var img = UiKit.NewImage(parent, name, Color.white, raycast);
            return Sliced(img, "money_box");
        }

        /// ปุ่มกล่องขอบมน ย้อมสีด้วย tint (เปลี่ยนสีทีหลังด้วย bg.color)
        public static Button Button(Transform parent, string name, Color tint, out Image bg)
        {
            bg = UiKit.NewImage(parent, name, tint, true);
            Sliced(bg, "button_box");
            var b = bg.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.transition = Selectable.Transition.None;
            UiHoverOutline.AddTo(bg.gameObject);
            return b;
        }

        /// ตัวอักษรขาว ขอบเข้ม
        public static Text Label(Transform parent, string name, int size, float outline = 2.5f) =>
            Label(parent, name, size, Color.white, Color.white, outline, 0f);

        /// ตัวอักษรไล่สี บน -> ล่าง + ขอบเข้ม + เงาล่าง
        public static Text Label(Transform parent, string name, int size, Color top, Color bottom, float outline, float shadow)
        {
            var t = UiKit.NewText(parent, name, "", size, TextAnchor.MiddleCenter, Color.white);
            t.font = Font;
            t.gameObject.AddComponent<UiGradient>().Set(top, bottom);
            var o = t.gameObject.AddComponent<UiTextOutline>();
            o.size = outline;
            o.color = Ink;
            o.shadow = new Vector2(0f, -shadow);
            return t;
        }

        /// เปลี่ยนสีไล่ของตัวอักษรที่สร้างด้วย Label
        public static void SetColors(Text t, Color top, Color bottom)
        {
            var g = t.GetComponent<UiGradient>();
            if (g != null) g.Set(top, bottom); else t.color = top;
        }

        public static Text GoldLabel(Transform parent, string name, int size) =>
            Label(parent, name, size, GoldTop, GoldBottom, size >= 40 ? 4f : 3f, size >= 40 ? 4f : 2.5f);
    }
}
