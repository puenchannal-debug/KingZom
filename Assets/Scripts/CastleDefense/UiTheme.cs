using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// ธีม UI แบบ "FINAL" (เกาหลียุคโชซอน): ไม้ลงรักสีเข้ม + ขอบทอง + ลายทันชอง + กรอบหลังคาศาลา
    /// รูปอยู่ที่ Resources/CastleDefense/UI/Final, ฟอนต์หัวข้อ Resources/CastleDefense/Fonts/BlackHanSans-Regular
    /// ใช้ร่วมกัน: HudBar, LoadoutScreen, PauseMenu
    public static class UiTheme
    {
        public const string Dir = "CastleDefense/UI/Final/";
        const string TitleFontPath = "CastleDefense/Fonts/BlackHanSans-Regular";

        public static readonly Color Wood = Hex("2B1B15");
        public static readonly Color WoodDark = Hex("1A110D");
        public static readonly Color WoodLight = Hex("3B261C");
        public static readonly Color Night = Hex("140D0A");
        public static readonly Color Gold = Hex("D9A83A");
        public static readonly Color GoldText = Hex("F2C14E");
        public static readonly Color Price = Hex("FFD23A");
        public static readonly Color PriceShadow = Hex("3A1F00");
        public static readonly Color Cream = Hex("F6EBD3");
        public static readonly Color CreamDim = Hex("D8C8A8");
        public static readonly Color Muted = Hex("9C8F80");
        public static readonly Color Bronze = Hex("8A6A3A");
        public static readonly Color Line = Hex("4A3326");
        public static readonly Color Jade = Hex("2F8F74");
        public static readonly Color JadeDark = Hex("1E4F42");
        public static readonly Color JadeText = Hex("9FE0A4");
        public static readonly Color Lacquer = Hex("A3263A");
        public static readonly Color LacquerDark = Hex("5E1220");
        public static readonly Color Blue = Hex("2D5C8A");
        public static readonly Color BlueLight = Hex("4F86C6");
        public static readonly Color Orange = Hex("E07B39");
        public static readonly Color Red = Hex("E0533D");
        public static readonly Color HpGreen = Hex("5DBB63");
        public static readonly Color HpYellow = Hex("E3A82B");

        public static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString("#" + h, out var c);
            return c;
        }

        public static Color HpColor(float pct) => pct > 0.6f ? HpGreen : pct > 0.3f ? HpYellow : Red;

        // ---------- ฟอนต์ ----------
        static Font titleFont;
        public static Font TitleFont
        {
            get
            {
                if (titleFont == null) titleFont = Resources.Load<Font>(TitleFontPath);
                if (titleFont == null) titleFont = UiStyle.Font;
                return titleFont;
            }
        }

        // ---------- รูป ----------
        public static Sprite Sprite(string name) => UiKit.LoadSprite(Dir + name);

        static readonly Dictionary<string, Sprite> sliced = new Dictionary<string, Sprite>();

        /// รูปแบบ 9-slice (border = ซ้าย, ล่าง, ขวา, บน หน่วยพิกเซลของรูป)
        public static Sprite SlicedSprite(string name, Vector4 border)
        {
            if (sliced.TryGetValue(name, out var sp) && sp != null) return sp;
            var tex = Resources.Load<Texture2D>(Dir + name);
            if (tex == null) { Debug.LogWarning($"[UiTheme] ไม่เจอรูป Resources/{Dir}{name}"); return null; }
            sp = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sliced[name] = sp;
            return sp;
        }

        // กรอบหลังคาศาลา (frame_roof.png 512x512: ขอบ ซ้าย 50 ล่าง 30 ขวา 50 บน 112)
        const float RoofTopPx = 112f;
        static readonly Vector4 RoofBorder = new Vector4(50f, 30f, 50f, 112f);

        /// ความหนาเสา/คานที่แสดงจริง เมื่อหลังคาสูง roofHeight
        public static float RoofSide(float roofHeight) => 50f * roofHeight / RoofTopPx;
        public static float RoofBottom(float roofHeight) => 30f * roofHeight / RoofTopPx;

        /// กรอบหลังคาแดง (โปร่งตรงกลาง) roofHeight = ความสูงหลังคาบนจอ
        public static Image RoofFrame(Transform parent, string name, float roofHeight)
        {
            var img = UiKit.NewImage(parent, name, Color.white);
            img.sprite = SlicedSprite("frame_roof", RoofBorder);
            img.type = Image.Type.Sliced;
            img.fillCenter = true;
            img.pixelsPerUnitMultiplier = RoofTopPx / Mathf.Max(1f, roofHeight);
            return img;
        }

        /// แผงพร้อมกรอบหลังคา: คืน "เนื้อหา" (พื้นไม้เข้มในช่องหน้าต่าง) ให้ใส่ของต่อ
        /// box = ตัวแผงทั้งก้อน (วางตำแหน่ง/ขนาดที่ตัวนี้)
        public static RectTransform RoofPanel(Transform parent, string name, float roofHeight, Color inner, out RectTransform box)
        {
            box = UiKit.NewRect(parent, name);
            float side = RoofSide(roofHeight), bottom = RoofBottom(roofHeight);
            // พื้นในช่องหน้าต่าง (อยู่ใต้กรอบ) ขยายใต้หลังคาเล็กน้อยให้ไม่เห็นช่องโหว่
            var bg = UiKit.NewImage(box, "Inner", inner);
            UiKit.Stretch(bg.rectTransform);
            bg.rectTransform.offsetMin = new Vector2(side * 0.6f, bottom * 0.6f);
            bg.rectTransform.offsetMax = new Vector2(-side * 0.6f, -roofHeight * 0.75f);
            var frame = RoofFrame(box, "Frame", roofHeight);
            UiKit.Stretch(frame.rectTransform);
            var content = UiKit.NewRect(box, "Content");
            UiKit.Stretch(content);
            content.offsetMin = new Vector2(side, bottom);
            content.offsetMax = new Vector2(-side, -roofHeight);
            return content;
        }

        /// กล่องขอบมน (พื้น + เส้นขอบ) radius = รัศมีมุมบนจอ
        public static Image Box(Transform parent, string name, Color fill, Color line, float radius = 8f, bool raycast = false)
        {
            var img = UiKit.NewImage(parent, name, fill, raycast);
            img.sprite = SlicedSprite("round", new Vector4(16f, 16f, 16f, 16f));
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 14f / Mathf.Max(1f, radius);
            if (line.a > 0f)
            {
                var l = UiKit.NewImage(img.transform, "Line", line);
                l.sprite = SlicedSprite("round_line", new Vector4(16f, 16f, 16f, 16f));
                l.type = Image.Type.Sliced;
                l.pixelsPerUnitMultiplier = img.pixelsPerUnitMultiplier;
                UiKit.Stretch(l.rectTransform);
                l.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            }
            return img;
        }

        static Sprite whiteSprite;

        /// แถบชาร์จไล่จากล่างขึ้นบน เต็มพื้นที่ในกล่อง (มุมโค้งเท่ากรอบพอดี ไม่มีขอบดำคั่น)
        /// ใช้ .fillAmount ของรูปที่คืนมาเหมือนเดิม
        public static Image ChargeFill(Image box, Color color)
        {
            // ตัวตัดขอบ: รูปขอบมนแบบเดียวกับกล่อง ซ่อนตัวเอง แต่ตัดของข้างในให้มุมโค้งตาม
            var maskImg = UiKit.NewImage(box.transform, "ChargeMask", Color.white);
            maskImg.sprite = box.sprite;
            maskImg.type = Image.Type.Sliced;
            maskImg.pixelsPerUnitMultiplier = box.pixelsPerUnitMultiplier;
            maskImg.raycastTarget = false;
            UiKit.Stretch(maskImg.rectTransform);
            maskImg.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            maskImg.transform.SetSiblingIndex(0); // อยู่ใต้เส้นกรอบทอง

            if (whiteSprite == null)
                whiteSprite = UnityEngine.Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            var fill = UiKit.NewImage(maskImg.transform, "Charge", color);
            fill.sprite = whiteSprite;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Vertical;
            fill.fillOrigin = (int)Image.OriginVertical.Bottom;
            fill.raycastTarget = false;
            UiKit.Stretch(fill.rectTransform);
            return fill;
        }

        /// เปลี่ยนสีกล่องที่สร้างด้วย Box
        public static void SetBox(Image box, Color fill, Color line)
        {
            box.color = fill;
            var l = box.transform.Find("Line");
            if (l != null) l.GetComponent<Image>().color = line;
        }

        /// แถบลายทันชอง (เขียว ทอง แดง น้ำเงิน) ปูซ้ำแนวนอน
        public static Image Stripe(Transform parent, string name, float height)
        {
            var img = UiKit.NewImage(parent, name, Color.white);
            img.sprite = Sprite("stripe");
            img.type = Image.Type.Tiled;
            img.pixelsPerUnitMultiplier = 16f / Mathf.Max(1f, height);
            return img;
        }

        /// ไอคอนรูป (ไม่ยืดสัดส่วน)
        public static Image Icon(Transform parent, string name, string sprite, Color tint)
        {
            var img = UiKit.NewImage(parent, name, tint);
            img.sprite = Sprite(sprite);
            img.preserveAspect = true;
            return img;
        }

        // ---------- ตัวอักษร ----------
        /// หัวข้อ/ตัวเลขใหญ่ (Black Han Sans) + ขอบ + เงา
        public static Text Title(Transform parent, string name, int size, Color color, Color outlineColor, float outline, Vector2 shadow)
        {
            var t = UiKit.NewText(parent, name, "", size, TextAnchor.MiddleCenter, color);
            t.font = TitleFont;
            if (outline > 0f || shadow != Vector2.zero)
            {
                var o = t.gameObject.AddComponent<UiTextOutline>();
                o.color = outlineColor;
                o.size = outline;
                o.shadow = shadow;
            }
            return t;
        }

        /// ราคาเหลืองขอบน้ำตาลเข้ม
        public static Text PriceLabel(Transform parent, string name, int size) =>
            Title(parent, name, size, Price, PriceShadow, Mathf.Max(1.5f, size / 14f), new Vector2(Mathf.Max(2f, size / 10f), -Mathf.Max(2f, size / 10f)));

        /// ตัวอักษรเนื้อหา (Fredoka) ไม่มีขอบ
        public static Text Body(Transform parent, string name, int size, Color color)
        {
            var t = UiKit.NewText(parent, name, "", size, TextAnchor.MiddleCenter, color);
            t.font = UiStyle.Font;
            return t;
        }

        // ---------- ปุ่ม ----------
        /// ปุ่มหลัก (แดงลงรัก ขอบทอง) / ปุ่มรอง (ไม้ ขอบทองแดง)
        public static Button Button(Transform parent, string name, bool primary, string label, int fontSize, out Image bg, out Text text)
        {
            bg = Box(parent, name, primary ? Lacquer : Wood, primary ? GoldText : Bronze, 10f, true);
            var b = bg.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.transition = Selectable.Transition.None;
            UiHoverOutline.AddTo(bg.gameObject);
            text = Title(bg.transform, "Label", fontSize, primary ? Cream : CreamDim, primary ? LacquerDark : Night, 0f, primary ? new Vector2(2f, -2f) : Vector2.zero);
            text.text = label;
            UiKit.Stretch(text.rectTransform);
            return b;
        }

        /// เงาแข็งใต้กล่อง (เหมือน box-shadow 0 Npx 0)
        public static void HardShadow(Graphic g, float y, Color c)
        {
            var s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = c;
            s.effectDistance = new Vector2(0f, -y);
        }
    }
}
