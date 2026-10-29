using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CastleDefense
{
    /// ปุ่มกระดิ่งเป็นรูปกระดิ่ง ลอยอยู่เหนือกระดิ่งแต่ละอันในฉาก
    /// - ชี้เมาส์: ขอบขาวรอบรูป + โชว์พื้นที่ล่อ (แถบสีส้มบนทางเดินที่ซอมบี้จะโดนล่อ)
    /// - คลิก: สั่นกระดิ่ง / ใต้รูปบอกจำนวนครั้งที่เหลือ หรือเวลาที่ยังดังอยู่
    /// (ปุ่มตัวหนังสือแบบเก่าถูกซ่อน)
    public class BellButtons : MonoBehaviour
    {
        [Tooltip("ขนาดรูปกระดิ่งบนจอ")]
        public float iconSize = 56f;
        [Tooltip("ลอยเหนือกระดิ่งกี่หน่วย")]
        public float heightAboveBell = 2.5f;
        [Tooltip("ขยับไอคอนจากกระดิ่งเข้าไปทางปราสาทกี่หน่วย (ไปอยู่บนหลังคา ไม่บังประตูด้านใน)")]
        public float insetToCastle = 4f;

        static readonly Color ZoneColor = new Color(1f, 0.55f, 0.1f, 0.35f);
        static readonly Color RingingZoneColor = new Color(1f, 0.85f, 0.2f, 0.45f);

        class Item { public Bell bell; public HoverFlag hover; public Image outline; public Image icon; public Text label; public readonly List<LineRenderer> zones = new List<LineRenderer>(); }
        readonly List<Item> items = new List<Item>();

        void Start()
        {
            var ui = GetComponent<GameUI>();
            if (ui == null || ui.bells == null) return;

            // ซ่อนปุ่มตัวหนังสือแบบเก่า
            if (ui.bellLabels != null)
                foreach (var l in ui.bellLabels)
                    if (l != null && l.transform.parent != null) l.transform.parent.gameObject.SetActive(false);

            var bellSprite = UiKit.LoadSprite("CastleDefense/UI/bell");
            var outlineSprite = UiKit.LoadSprite("CastleDefense/UI/bell_outline");
            foreach (var bell in ui.bells)
                if (bell != null) items.Add(Build(bell, bellSprite, outlineSprite));
        }

        Item Build(Bell bell, Sprite bellSprite, Sprite outlineSprite)
        {
            var root = UiKit.NewRect(transform, "BellIcon_" + bell.displayName);
            root.sizeDelta = new Vector2(iconSize, iconSize + 22f);
            var follow = root.gameObject.AddComponent<WorldFollower>();
            // ไม่ลอยทับประตู: เลื่อนเข้าไปทางกลางปราสาท ให้อยู่บนหลังคาข้างประตู (ประตูคลิกซ่อมได้)
            Vector3 castle = CastlePoint();
            Vector3 inward = castle - bell.transform.position; inward.y = 0f;
            if (inward.sqrMagnitude > 0.01f)
            {
                follow.worldPoint = bell.transform.position + inward.normalized * Mathf.Min(insetToCastle, inward.magnitude * 0.5f);
                follow.worldOffset = Vector3.up * bell.visualHeight;
            }
            else
            {
                follow.target = bell.transform;
                follow.worldOffset = Vector3.up * (bell.visualHeight + heightAboveBell);
            }

            var outline = UiKit.NewImage(root, "Outline", Color.white);
            outline.sprite = outlineSprite;
            UiKit.Place(outline.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(iconSize, iconSize));
            outline.enabled = false;

            var btn = UiKit.NewButton(root, "Icon", Color.white, out Image icon);
            icon.sprite = bellSprite;
            icon.preserveAspect = true;
            if (bellSprite == null) icon.color = new Color(1f, 0.75f, 0.1f);
            UiKit.Place(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(iconSize, iconSize));
            btn.onClick.AddListener(() => bell.Ring());
            var hover = icon.gameObject.AddComponent<HoverFlag>();

            var label = UiKit.NewText(root, "Uses", "", 16, TextAnchor.MiddleCenter, Color.white);
            UiKit.Place(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(160f, 22f));
            label.gameObject.AddComponent<Shadow>().effectColor = Color.black;

            var item = new Item { bell = bell, hover = hover, outline = outline, icon = icon, label = label };
            var z1 = BuildZone(bell, bell.lureChain, bell.zoneSegments);
            var z2 = BuildZone(bell, bell.extraLureChain, bell.extraZoneSegments); // เลนกลาง (กระดิ่งประตูกลาง)
            if (z1 != null) item.zones.Add(z1);
            if (z2 != null) item.zones.Add(z2);
            return item;
        }

        static Vector3 CastlePoint()
        {
            var sm = SoldierManager.Instance;
            if (sm != null && sm.castleNode != null) return sm.castleNode.Position;
            var wm = WaveManager.Instance;
            if (wm != null && wm.castleNode != null) return wm.castleNode.Position;
            return Castle.Instance != null ? Castle.Instance.transform.position : Vector3.zero;
        }

        /// แถบพื้นที่ล่อ: ช่วงแรกของ lureChain จำนวน zoneSegments ช่วง กว้างเท่าโซนจริง
        static LineRenderer BuildZone(Bell bell, PathNode[] chain, int zoneSegments)
        {
            if (chain == null || chain.Length < 2) return null;
            var go = new GameObject("BellZone_" + bell.displayName);
            var lr = go.AddComponent<LineRenderer>();
            int segs = Mathf.Min(zoneSegments, chain.Length - 1);
            var pts = new List<Vector3>();
            for (int i = 0; i <= segs; i++)
                if (chain[i] != null) pts.Add(chain[i].Position + Vector3.up * 0.15f);
            lr.positionCount = pts.Count;
            lr.SetPositions(pts.ToArray());
            lr.useWorldSpace = true;
            lr.startWidth = lr.endWidth = bell.laneHalfWidth * 2f * 0.9f;
            lr.numCornerVertices = 6;
            lr.numCapVertices = 6;
            lr.alignment = LineAlignment.TransformZ;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // แบนราบกับพื้น
            lr.sharedMaterial = Highlight.Ghost(ZoneColor);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        void Update()
        {
            var wm = WaveManager.Instance;
            foreach (var it in items)
            {
                if (it.bell == null) continue;
                bool hovered = it.hover.IsHovered;
                it.outline.enabled = hovered;
                foreach (var zone in it.zones)
                {
                    zone.enabled = hovered || it.bell.IsRinging;
                    zone.sharedMaterial = Highlight.Ghost(it.bell.IsRinging ? RingingZoneColor : ZoneColor);
                }
                if (it.bell.IsRinging) it.label.text = $"{it.bell.RingTimeLeft:0.0}s";
                else it.label.text = wm != null ? $"{wm.BellUsesLeft}/{wm.bellUsesPerWave}" : "";
                bool usable = wm != null && wm.BellUsesLeft > 0 && !it.bell.IsRinging;
                it.icon.color = usable || it.bell.IsRinging ? Color.white : new Color(0.5f, 0.5f, 0.5f, 0.8f);
            }
        }
    }
}
