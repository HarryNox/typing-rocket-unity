// UI Toolkit で Web 版の CSS（style.css）の値をそのまま組むための小さなヘルパー
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace TypingRocket.Game
{
    public static class Ui
    {
        public static Color C(string hex)
        {
            if (hex.Length == 4) hex = "#" + hex[1] + hex[1] + hex[2] + hex[2] + hex[3] + hex[3];
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        public static FontDefinitions Fonts;

        public static T Box<T>(T e, float? width = null, float? height = null) where T : VisualElement
        {
            if (width.HasValue) e.style.width = width.Value;
            if (height.HasValue) e.style.height = height.Value;
            return e;
        }

        public static VisualElement Div(string name = null, FlexDirection dir = FlexDirection.Column)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            e.style.flexDirection = dir;
            e.style.flexShrink = 0;
            return e;
        }

        public static void Margin(VisualElement e, float t, float r, float b, float l)
        {
            e.style.marginTop = t; e.style.marginRight = r; e.style.marginBottom = b; e.style.marginLeft = l;
        }

        public static void Padding(VisualElement e, float t, float r, float b, float l)
        {
            e.style.paddingTop = t; e.style.paddingRight = r; e.style.paddingBottom = b; e.style.paddingLeft = l;
        }

        public static void Border(VisualElement e, float w, Color c, float radius = 0)
        {
            e.style.borderTopWidth = e.style.borderRightWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = w;
            e.style.borderTopColor = e.style.borderRightColor = e.style.borderBottomColor = e.style.borderLeftColor = c;
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = radius;
        }

        public static void BorderBottom(VisualElement e, float w, Color c)
        {
            e.style.borderBottomWidth = w;
            e.style.borderBottomColor = c;
        }

        // CSS の line-height の行を1つ持つラベル（1行で収まる文字用）。行の高さを固定し、文字は上下中央
        public static Label Line(string text, float fontSize, float lineHeight, string color = "#222", bool bold = false, bool mono = false)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            Reset(l);
            l.style.fontSize = fontSize;
            l.style.height = lineHeight;
            l.style.color = C(color);
            l.style.unityTextAlign = TextAnchor.MiddleLeft;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.unityFontDefinition = mono ? Fonts.Mono : Fonts.Sans;
            if (bold) l.style.unityFontStyleAndWeight = FontStyle.Bold;
            return l;
        }

        // 折り返す段落。行の間隔は CSS の line-height に合わせる
        public static Label Para(string text, float fontSize, float lineHeight, string color = "#222", bool mono = false)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            Reset(l);
            l.style.fontSize = fontSize;
            l.style.color = C(color);
            l.style.unityTextAlign = TextAnchor.UpperLeft;
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.unityFontDefinition = mono ? Fonts.Mono : Fonts.Sans;
            l.style.minHeight = lineHeight;
            l.userData = new ParaInfo { FontSize = fontSize, LineHeight = lineHeight };
            SetPara(l, text);
            return l;
        }

        public sealed class ParaInfo { public float FontSize, LineHeight; }

        // 行送りを CSS の line-height に揃え、1行目も CSS と同じく行の中央に来るよう上に半分の余白を入れる
        public static void SetPara(Label l, string richText)
        {
            var info = (ParaInfo)l.userData;
            float half = (info.LineHeight - info.FontSize * ContentEm) / 2;
            l.style.paddingTop = Mathf.Max(0, half);
            l.style.paddingBottom = Mathf.Max(0, half);
            l.text = $"<line-height={info.LineHeight:0.##}px>{richText}";
        }

        // フォントの ascender + descender（em）。Noto Sans JP の hhea に合わせる
        public static float ContentEm = 1.448f;

        static void Reset(VisualElement l)
        {
            Margin(l, 0, 0, 0, 0);
            Padding(l, 0, 0, 0, 0);
            l.style.flexShrink = 0;
        }

        // <kbd>: 等幅、枠 1px #888、角丸 2、左右 5px、背景白
        public static VisualElement Kbd(string text, float fontSize)
        {
            var box = Div(null, FlexDirection.Row);
            Border(box, 1, C("#888"), 2);
            box.style.backgroundColor = C("#fff");
            Padding(box, 0, 5, 0, 5);
            box.style.alignItems = Align.Center;
            var l = Line(text, fontSize, Mathf.Round(fontSize * 1.13f), "#222", mono: true);
            box.Add(l);
            return box;
        }

        // クリックできる箱（ボタン）。hover で色を変える
        public sealed class Btn : VisualElement
        {
            public Color Normal, Hover;
            public Action OnClick;
            bool hovering;

            // マウスで押したボタンにはフォーカスが移る（Chrome と同じ。フォーカスの枠は出ない）
            public static Action<Btn> PointerFocused;

            public Btn(Color normal, Color hover, Action onClick)
            {
                Normal = normal;
                Hover = hover;
                OnClick = onClick;
                focusable = false;
                pickingMode = PickingMode.Position;
                style.flexShrink = 0;
                style.flexDirection = FlexDirection.Row;
                style.alignItems = Align.Center;
                style.justifyContent = Justify.Center;
                RegisterCallback<PointerEnterEvent>(_ => SetHover(true));
                RegisterCallback<PointerLeaveEvent>(_ => SetHover(false));
                RegisterCallback<PointerDownEvent>(_ => PointerFocused?.Invoke(this), TrickleDown.TrickleDown);
                this.AddManipulator(new Clickable(() => OnClick?.Invoke()));
                Apply();
            }

            // button:hover の色と cursor: pointer
            public void SetHover(bool on)
            {
                hovering = on;
                Apply();
                PointerCursor.Set(on);
            }

            // 画面を切り替えて見えなくなったときに hover を外す
            public void ClearHover()
            {
                if (hovering) SetHover(false);
            }

            public void SetColors(Color normal, Color hover)
            {
                Normal = normal;
                Hover = hover;
                Apply();
            }

            void Apply() => style.backgroundColor = hovering ? Hover : Normal;
        }

        // CSS の cubic-bezier（transition の ease / ease-in / ease-out）
        public static float Bezier(float x1, float y1, float x2, float y2, float x)
        {
            if (x <= 0) return 0;
            if (x >= 1) return 1;
            float lo = 0, hi = 1, t = x;
            for (int i = 0; i < 40; i++)
            {
                t = (lo + hi) / 2;
                float bx = 3 * (1 - t) * (1 - t) * t * x1 + 3 * (1 - t) * t * t * x2 + t * t * t;
                if (bx < x) lo = t; else hi = t;
            }
            return 3 * (1 - t) * (1 - t) * t * y1 + 3 * (1 - t) * t * t * y2 + t * t * t;
        }

        public static float Ease(float x) => Bezier(0.25f, 0.1f, 0.25f, 1, x);
        public static float EaseIn(float x) => Bezier(0.42f, 0, 1, 1, x);
        public static float EaseOut(float x) => Bezier(0, 0, 0.58f, 1, x);
    }

    // 1px の破線の枠（UI Toolkit の border は実線だけなので自前で描く）。Chrome と同じく 3px 描いて 3px 空ける
    public sealed class DashedBorder : VisualElement
    {
        readonly Color color;

        public DashedBorder(Color color)
        {
            this.color = color;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.top = style.right = style.bottom = 0;
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect;
            float w = r.width, h = r.height;
            if (w <= 0 || h <= 0) return;
            var p = mgc.painter2D;
            p.fillColor = color;
            void Rect(float x, float y, float rw, float rh)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(x, y));
                p.LineTo(new Vector2(x + rw, y));
                p.LineTo(new Vector2(x + rw, y + rh));
                p.LineTo(new Vector2(x, y + rh));
                p.ClosePath();
                p.Fill();
            }
            // 横の辺: 角から 3px ずつ。端数は両端にそろえる（Chrome は辺の長さに合わせて間隔を少し伸ばす）
            void Edge(float len, Action<float, float> seg)
            {
                const float D = 3;
                int n = Mathf.Max(1, Mathf.RoundToInt((len + D) / (2 * D)));
                float gap = n > 1 ? (len - n * D) / (n - 1) : 0;
                for (int i = 0; i < n; i++) seg(i * (D + gap), D);
            }
            Edge(w, (x, d) => { Rect(x, 0, d, 1); Rect(x, h - 1, d, 1); });
            Edge(h, (y, d) => { Rect(0, y, 1, d); Rect(w - 1, y, 1, d); });
        }
    }
}
