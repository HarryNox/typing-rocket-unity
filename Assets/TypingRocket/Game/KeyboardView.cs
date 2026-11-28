// プレイ画面下のキーボード図と指ガイド。Web 版 js/keyboard.js（SVG）の移植
using System.Collections.Generic;
using System.Linq;
using TypingRocket.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace TypingRocket.Game
{
    public sealed class KeyboardView : VisualElement
    {
        const float U = 40;     // 1キー分の幅（SVG座標）
        const float KEY = 36;   // キーの見た目の大きさ
        const float HEIGHT = 268;
        const float WIDTH = 13.5f * U - (U - KEY);
        public const float DISPLAY_W = 520; // CSS: width: min(100%, 520px)
        public static float Scale => DISPLAY_W / (WIDTH + 2);
        public static float DisplayH => (HEIGHT + 2) * Scale;

        // 指の形: 中心x（ホーム段のキーの中心）、指先のy。下端は図の下で切れる
        static readonly Dictionary<string, string> HOME = new Dictionary<string, string>
        {
            ["L5"] = "a", ["L4"] = "s", ["L3"] = "d", ["L2"] = "f", ["R2"] = "j", ["R3"] = "k", ["R4"] = "l", ["R5"] = ";"
        };
        static readonly Dictionary<char, float> TIP = new Dictionary<char, float> { ['5'] = 226, ['4'] = 212, ['3'] = 204, ['2'] = 212 };
        const float FINGER_W = 28;
        const float SPREAD = 10;
        const float THUMB_W = 30, THUMB_LEN = 40, THUMB_TILT = 22;

        static readonly Color KeyFill = Hex("#fff"), KeyStroke = Hex("#888"), Text = Hex("#444"), ModText = Hex("#888");
        static readonly Color OnFill = Hex("#f2b544"), OnStroke = Hex("#222"), MissFill = Hex("#e8a597");
        static readonly Color FingerFill = Hex("#e6e3da"), FingerStroke = Hex("#888");
        static readonly Dictionary<string, Color> FingerTint = new Dictionary<string, Color>
        {
            ["L5"] = Hex("#f4ecdf"), ["R5"] = Hex("#f4ecdf"), ["L4"] = Hex("#e9efe3"), ["R4"] = Hex("#e9efe3"),
            ["L3"] = Hex("#e5ebf1"), ["R3"] = Hex("#e5ebf1"), ["L2"] = Hex("#f1e6ea"), ["R2"] = Hex("#f1e6ea")
        };

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h.Length == 4 ? "#" + h[1] + h[1] + h[2] + h[2] + h[3] + h[3] : h, out var c); return c; }

        sealed class Key
        {
            public string Id;
            public VisualElement Box;
            public Label Label;
            public Color Base;
            public bool Mod;
            public float X, Y, W; // SVG 上の四角（線を除く）
        }

        readonly Dictionary<string, Key> keys = new Dictionary<string, Key>();
        readonly Dictionary<string, (float cx, float top, float w, float bottom, bool thumb, float tx, float rot)> fingers = new Dictionary<string, (float, float, float, float, bool, float, float)>();
        readonly HashSet<string> onKeys = new HashSet<string>(), onFingers = new HashSet<string>(), missKeys = new HashSet<string>();
        readonly VisualElement canvas;
        readonly VisualElement fingerLayer;

        public KeyboardView(FontDefinitions fonts)
        {
            style.width = DISPLAY_W;
            style.height = DisplayH;
            style.alignSelf = Align.Center;
            style.overflow = Overflow.Hidden;
            pickingMode = PickingMode.Ignore;

            // viewBox -1 -1 (WIDTH+2) (HEIGHT+2) を 520px 幅に縮めて表示する
            canvas = new VisualElement { pickingMode = PickingMode.Ignore };
            canvas.style.position = Position.Absolute;
            canvas.style.left = 0;
            canvas.style.top = 0;
            canvas.style.width = WIDTH + 2;
            canvas.style.height = HEIGHT + 2;
            canvas.style.transformOrigin = new TransformOrigin(0, 0);
            canvas.style.scale = new Scale(new Vector2(Scale, Scale));
            Add(canvas);

            var homeX = new Dictionary<string, float>();
            var rows = KeyboardLayout.ROWS;
            for (int r = 0; r < rows.Length; r++)
            {
                for (int i = 0; i < rows[r].keys.Length; i++)
                {
                    string k = rows[r].keys[i].ToString();
                    float x = (float)(rows[r].x + i) * U;
                    var key = AddKey(k, k.ToUpperInvariant(), x, r * U, KEY, FingerTint[KeyboardLayout.FINGER[k]], false, fonts);
                    if (k == "f" || k == "j")
                    {
                        var home = new VisualElement { pickingMode = PickingMode.Ignore };
                        home.style.position = Position.Absolute;
                        home.style.left = KEY / 2 - 5;
                        home.style.top = KEY - 7;
                        home.style.width = 10;
                        home.style.height = 2;
                        home.style.backgroundColor = Hex("#444");
                        key.Box.Add(home);
                    }
                    homeX[k] = x + KEY / 2;
                }
            }
            AddKey("ShiftL", "shift", 0, 3 * U, 1.25f * U - (U - KEY), FingerTint["L5"], true, fonts);
            AddKey("ShiftR", "shift", 12.25f * U, 3 * U, 1.25f * U - (U - KEY), FingerTint["R5"], true, fonts);
            AddKey("Eisu", "英数", 2.25f * U, 4 * U, KEY, KeyFill, true, fonts);
            AddKey("Space", "", 3.25f * U, 4 * U, 5 * U - (U - KEY), KeyFill, true, fonts);
            AddKey("Kana", "かな", 8.25f * U, 4 * U, KEY, KeyFill, true, fonts);

            // 手: 指は担当キーの列の下、親指はスペースの下で内側に傾ける
            var thumbX = new Dictionary<string, float> { ["L1"] = 4.8f * U, ["R1"] = 6.6f * U };
            foreach (var side in new[] { "L", "R" })
            {
                foreach (var n in new[] { '5', '4', '3', '2' })
                {
                    string f = side + n;
                    float cx = homeX[HOME[f]] + (side == "L" ? -SPREAD : SPREAD);
                    fingers[f] = (cx, TIP[n], FINGER_W, HEIGHT + 10, false, 0, 0);
                }
                string t = side + "1";
                fingers[t] = (0, -THUMB_LEN, THUMB_W, 30, true, thumbX[t], side == "L" ? THUMB_TILT : -THUMB_TILT);
            }
            fingerLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            fingerLayer.style.position = Position.Absolute;
            fingerLayer.style.left = 0;
            fingerLayer.style.top = 0;
            fingerLayer.style.width = WIDTH + 2;
            fingerLayer.style.height = HEIGHT + 2;
            fingerLayer.generateVisualContent += DrawFingers;
            canvas.Add(fingerLayer);
        }

        Key AddKey(string id, string label, float x, float y, float w, Color fill, bool mod, FontDefinitions fonts)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.style.position = Position.Absolute;
            // SVG の座標は viewBox の -1 からなので +1。線（1px）は四角の輪郭線の中心にかかるので 0.5 外へ広げる
            box.style.left = x + 1 - 0.5f;
            box.style.top = y + 1 - 0.5f;
            box.style.width = w + 1;
            box.style.height = KEY + 1;
            SetBorder(box, 1, KeyStroke);
            box.style.backgroundColor = fill;
            Label l = null;
            if (!string.IsNullOrEmpty(label))
            {
                l = new Label(label) { pickingMode = PickingMode.Ignore };
                l.style.position = Position.Absolute;
                l.style.left = 0;
                l.style.right = 0;
                l.style.top = 1;
                l.style.bottom = 0;
                l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
                l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                l.style.fontSize = mod ? 11 : 15;
                l.style.color = mod ? ModText : Text;
                l.style.unityFontDefinition = mod ? fonts.Sans : fonts.Mono;
                box.Add(l);
            }
            canvas.Add(box);
            var key = new Key { Id = id, Box = box, Label = l, Base = fill, Mod = mod, X = x, Y = y, W = w };
            keys[id] = key;
            return key;
        }

        static void SetBorder(VisualElement e, float w, Color c)
        {
            e.style.borderLeftWidth = e.style.borderRightWidth = e.style.borderTopWidth = e.style.borderBottomWidth = w;
            e.style.borderLeftColor = e.style.borderRightColor = e.style.borderTopColor = e.style.borderBottomColor = c;
        }

        void Refresh()
        {
            foreach (var k in keys.Values)
            {
                bool on = onKeys.Contains(k.Id), miss = missKeys.Contains(k.Id);
                // CSS では .key.miss rect が .key.on rect より後に書かれているので、両方なら miss の塗り・on の線
                Color fill = miss ? MissFill : on ? OnFill : k.Base;
                k.Box.style.backgroundColor = fill;
                float bw = on ? 2 : 1;
                SetBorder(k.Box, bw, on ? OnStroke : KeyStroke);
                // SVG の stroke と同じく、線は四角の輪郭を中心に内外へ広がる
                float grow = bw / 2;
                k.Box.style.left = k.X + 1 - grow;
                k.Box.style.top = k.Y + 1 - grow;
                k.Box.style.width = k.W + bw;
                k.Box.style.height = KEY + bw;
                if (k.Label != null)
                {
                    k.Label.style.color = on ? Hex("#222") : (k.Mod ? ModText : Text);
                    k.Label.style.unityFontStyleAndWeight = on ? FontStyle.Bold : FontStyle.Normal;
                }
            }
            fingerLayer.MarkDirtyRepaint();
        }

        // 上が半円の縦長の形（中心x=cx、上端top、下端bottom）
        void DrawFingers(MeshGenerationContext mgc)
        {
            var p = mgc.painter2D;
            foreach (var kv in fingers)
            {
                var (cx, top, w, bottom, thumb, tx, rot) = kv.Value;
                bool on = onFingers.Contains(kv.Key);
                float r = w / 2;
                var pts = new List<Vector2>();
                // 左下 → 左の縦線 → 上の半円 → 右の縦線 → 右下
                pts.Add(new Vector2(cx - r, bottom));
                pts.Add(new Vector2(cx - r, top + r));
                const int SEG = 24;
                for (int s = 1; s < SEG; s++)
                {
                    float a = Mathf.PI + Mathf.PI * s / SEG;
                    pts.Add(new Vector2(cx + r * Mathf.Cos(a), top + r + r * Mathf.Sin(a)));
                }
                pts.Add(new Vector2(cx + r, top + r));
                pts.Add(new Vector2(cx + r, bottom));
                if (thumb)
                {
                    float rad = rot * Mathf.Deg2Rad, cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
                    for (int i = 0; i < pts.Count; i++)
                    {
                        var q = pts[i];
                        pts[i] = new Vector2(tx + q.x * cs - q.y * sn, HEIGHT + q.x * sn + q.y * cs);
                    }
                }
                for (int i = 0; i < pts.Count; i++) pts[i] += Vector2.one; // viewBox の原点 -1
                p.fillColor = on ? OnFill : FingerFill;
                p.strokeColor = on ? OnStroke : FingerStroke;
                p.lineWidth = on ? 2 : 1;
                p.lineJoin = LineJoin.Miter;
                p.BeginPath();
                p.MoveTo(pts[0]);
                for (int i = 1; i < pts.Count; i++) p.LineTo(pts[i]);
                p.ClosePath();
                p.Fill();
                p.Stroke();
            }
        }

        // 次に押すキーとその指を光らせる。null で消す
        public void Show(string ch)
        {
            onKeys.Clear();
            onFingers.Clear();
            if (ch != null)
            {
                foreach (var k in KeyboardLayout.KeysFor(ch)) onKeys.Add(k);
                foreach (var f in KeyboardLayout.FingersFor(ch)) onFingers.Add(f);
            }
            Refresh();
        }

        public IReadOnlyCollection<string> OnKeys => onKeys;
        public IReadOnlyCollection<string> MissKeys => missKeys;

        // ミスで押されたキーを一瞬だけ示す（消すのは呼び出し側のタイマー）
        public void SetMiss(string ch)
        {
            missKeys.Clear();
            if (ch != null) foreach (var k in KeyboardLayout.KeysFor(ch)) missKeys.Add(k);
            Refresh();
        }
    }

    public struct FontDefinitions
    {
        public StyleFontDefinition Sans, Mono;
    }
}
