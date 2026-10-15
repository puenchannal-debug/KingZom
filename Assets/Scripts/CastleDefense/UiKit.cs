using UnityEngine;
using UnityEngine.UI;

namespace CastleDefense
{
    /// ตัวช่วยสร้าง UI ตอนรันเกม (ใช้กับ LoadoutScreen / UnitBar)
    public static class UiKit
    {
        static Font font;
        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        public static RectTransform NewRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            return r;
        }

        public static RectTransform Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            r.anchorMin = anchor; r.anchorMax = anchor; r.pivot = pivot;
            r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        public static RectTransform Stretch(RectTransform r, float pad = 0f)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 0.5f);
            r.offsetMin = new Vector2(pad, pad); r.offsetMax = new Vector2(-pad, -pad);
            return r;
        }

        public static Image NewImage(Transform parent, string name, Color c, bool raycast = false)
        {
            var img = NewRect(parent, name).gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = raycast;
            return img;
        }

        public static Text NewText(Transform parent, string name, string text, int size, TextAnchor align, Color c)
        {
            var t = NewRect(parent, name).gameObject.AddComponent<Text>();
            t.font = Font; t.text = text; t.fontSize = size; t.alignment = align; t.color = c;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        static readonly System.Collections.Generic.Dictionary<string, Sprite> sprites = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// โหลดรูปจาก Assets/Resources (เช่น "CastleDefense/UI/bell") เป็น Sprite (ไม่เจอ = null)
        public static Sprite LoadSprite(string path)
        {
            if (sprites.TryGetValue(path, out var sp) && sp != null) return sp;
            var tex = Resources.Load<Texture2D>(path);
            if (tex == null) { Debug.LogWarning($"[UiKit] ไม่เจอรูป Resources/{path}"); return null; }
            sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sprites[path] = sp;
            return sp;
        }

        /// ลำดับชั้น UI (ยิ่งมากยิ่งอยู่บน): ให้แผงนี้วาดทับและรับคลิกก่อนทุกอย่างที่ชั้นต่ำกว่า
        public const int LayerReward = 50, LayerDoorPanel = 60, LayerCursor = 80, LayerPauseMenu = 90, LayerLoadout = 100;

        public static void SetLayer(GameObject go, int order)
        {
            var c = go.GetComponent<Canvas>();
            if (c == null) c = go.AddComponent<Canvas>();
            c.overrideSorting = true;
            c.sortingOrder = order;
            if (go.GetComponent<GraphicRaycaster>() == null) go.AddComponent<GraphicRaycaster>();
        }

        public static Button NewButton(Transform parent, string name, Color c, out Image bg)
        {
            bg = NewImage(parent, name, c, true);
            var b = bg.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            return b;
        }
    }
}
