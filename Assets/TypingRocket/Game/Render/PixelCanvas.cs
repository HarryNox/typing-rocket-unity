// Canvas 2D の必要な部分だけをまねた小さなソフトウェア描画（Web 版の canvas 描画コードをそのまま移植するため）
//   fillRect（軸に平行な四角。端は面積で半透明にする = ブラウザのアンチエイリアスと同じ考え方）
//   drawImage（補間なし。回転・拡大を含む任意のアフィン変換）
//   save / restore / translate / rotate / scale / globalAlpha
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TypingRocket.Game.Render
{
    public struct Affine
    {
        // x' = a*x + c*y + e, y' = b*x + d*y + f（Canvas の setTransform と同じ並び）
        public double a, b, c, d, e, f;
        public static Affine Identity => new Affine { a = 1, d = 1 };

        public Affine Multiply(Affine m) => new Affine
        {
            a = a * m.a + c * m.b,
            b = b * m.a + d * m.b,
            c = a * m.c + c * m.d,
            d = b * m.c + d * m.d,
            e = a * m.e + c * m.f + e,
            f = b * m.e + d * m.f + f
        };

        public bool AxisAligned => Math.Abs(b) < 1e-12 && Math.Abs(c) < 1e-12;
    }

    public sealed class PixelCanvas
    {
        public readonly int Width, Height;
        public readonly Color32[] Pixels; // 上の行から順（Texture に送るときに上下を返す）

        Affine m = Affine.Identity;
        double alpha = 1;
        readonly Stack<(Affine, double)> stack = new Stack<(Affine, double)>();

        public Color32 FillStyle = new Color32(0, 0, 0, 255);
        public double GlobalAlpha { get => alpha; set => alpha = value; }

        public PixelCanvas(int w, int h)
        {
            Width = w;
            Height = h;
            Pixels = new Color32[w * h];
        }

        public void Save() => stack.Push((m, alpha));
        public void Restore() { if (stack.Count > 0) (m, alpha) = stack.Pop(); }
        public void ResetTransform() { m = Affine.Identity; }
        public void Translate(double x, double y) => m = m.Multiply(new Affine { a = 1, d = 1, e = x, f = y });
        public void Scale(double sx, double sy) => m = m.Multiply(new Affine { a = sx, d = sy });
        public void Rotate(double rad)
        {
            double cs = Math.Cos(rad), sn = Math.Sin(rad);
            m = m.Multiply(new Affine { a = cs, b = sn, c = -sn, d = cs });
        }

        public void Clear()
        {
            Array.Clear(Pixels, 0, Pixels.Length);
        }

        public void ClearRect(int x, int y, int w, int h)
        {
            int x0 = Math.Max(0, x), y0 = Math.Max(0, y), x1 = Math.Min(Width, x + w), y1 = Math.Min(Height, y + h);
            for (int j = y0; j < y1; j++)
                for (int i = x0; i < x1; i++) Pixels[j * Width + i] = default;
        }

        // source-over（非プリマルチプライのアルファ合成）
        void Blend(int idx, Color32 src, double a)
        {
            if (a <= 0) return;
            if (a >= 1) { Pixels[idx] = new Color32(src.r, src.g, src.b, 255); return; }
            var dst = Pixels[idx];
            double da = dst.a / 255.0;
            double oa = a + da * (1 - a);
            if (oa <= 0) return;
            double r = (src.r * a + dst.r * da * (1 - a)) / oa;
            double g = (src.g * a + dst.g * da * (1 - a)) / oa;
            double bl = (src.b * a + dst.b * da * (1 - a)) / oa;
            Pixels[idx] = new Color32((byte)Math.Round(r), (byte)Math.Round(g), (byte)Math.Round(bl), (byte)Math.Round(oa * 255));
        }

        public void FillRect(double x, double y, double w, double h) => FillRect(x, y, w, h, FillStyle);

        public void FillRect(double x, double y, double w, double h, Color32 color)
        {
            double a0 = alpha * color.a / 255.0;
            if (a0 <= 0 || w == 0 || h == 0) return;
            if (!m.AxisAligned) { FillPolygonRect(x, y, w, h, color, a0); return; }
            double X0 = m.a * x + m.e, X1 = m.a * (x + w) + m.e;
            double Y0 = m.d * y + m.f, Y1 = m.d * (y + h) + m.f;
            if (X0 > X1) (X0, X1) = (X1, X0);
            if (Y0 > Y1) (Y0, Y1) = (Y1, Y0);
            X0 = Math.Max(0, X0); Y0 = Math.Max(0, Y0);
            X1 = Math.Min(Width, X1); Y1 = Math.Min(Height, Y1);
            if (X0 >= X1 || Y0 >= Y1) return;
            int i0 = (int)Math.Floor(X0), i1 = (int)Math.Ceiling(X1);
            int j0 = (int)Math.Floor(Y0), j1 = (int)Math.Ceiling(Y1);
            for (int j = j0; j < j1; j++)
            {
                double cy = Math.Min(Y1, j + 1) - Math.Max(Y0, j);
                for (int i = i0; i < i1; i++)
                {
                    double cx = Math.Min(X1, i + 1) - Math.Max(X0, i);
                    double cov = cx * cy;
                    if (cov <= 0) continue;
                    Blend(j * Width + i, color, a0 * (cov >= 0.999 ? 1 : cov));
                }
            }
        }

        // 回転した四角（ほぼ使わない）。画素の中心が入っていれば塗る
        void FillPolygonRect(double x, double y, double w, double h, Color32 color, double a0)
        {
            var inv = Invert(m);
            ForEachInBounds(x, y, w, h, (i, j, u, v) =>
            {
                if (u >= x && u < x + w && v >= y && v < y + h) Blend(j * Width + i, color, a0);
            }, inv);
        }

        static Affine Invert(Affine t)
        {
            double det = t.a * t.d - t.b * t.c;
            var r = new Affine { a = t.d / det, b = -t.b / det, c = -t.c / det, d = t.a / det };
            r.e = -(r.a * t.e + r.c * t.f);
            r.f = -(r.b * t.e + r.d * t.f);
            return r;
        }

        void ForEachInBounds(double x, double y, double w, double h, Action<int, int, double, double> fn, Affine inv)
        {
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (var (px, py) in new[] { (x, y), (x + w, y), (x, y + h), (x + w, y + h) })
            {
                double X = m.a * px + m.c * py + m.e, Y = m.b * px + m.d * py + m.f;
                minX = Math.Min(minX, X); maxX = Math.Max(maxX, X); minY = Math.Min(minY, Y); maxY = Math.Max(maxY, Y);
            }
            int i0 = Math.Max(0, (int)Math.Floor(minX)), i1 = Math.Min(Width, (int)Math.Ceiling(maxX));
            int j0 = Math.Max(0, (int)Math.Floor(minY)), j1 = Math.Min(Height, (int)Math.Ceiling(maxY));
            for (int j = j0; j < j1; j++)
                for (int i = i0; i < i1; i++)
                {
                    double cx = i + 0.5, cy = j + 0.5;
                    double u = inv.a * cx + inv.c * cy + inv.e, v = inv.b * cx + inv.d * cy + inv.f;
                    fn(i, j, u, v);
                }
        }

        // 補間なしの drawImage（imageSmoothingEnabled = false）。src は上の行から順の画素
        public void DrawImage(PixelCanvas src, double dx, double dy, double dw, double dh)
        {
            var inv = Invert(m);
            double sx = src.Width / dw, sy = src.Height / dh;
            double ga = alpha;
            ForEachInBounds(dx, dy, dw, dh, (i, j, u, v) =>
            {
                if (u < dx || v < dy || u >= dx + dw || v >= dy + dh) return;
                int si = (int)Math.Floor((u - dx) * sx), sj = (int)Math.Floor((v - dy) * sy);
                if (si < 0 || sj < 0 || si >= src.Width || sj >= src.Height) return;
                var c = src.Pixels[sj * src.Width + si];
                if (c.a == 0) return;
                Blend(j * Width + i, c, ga * c.a / 255.0);
            }, inv);
        }

        // Texture2D へ送る（Texture の 0 行目は下）
        public void Upload(Texture2D tex, Color32[] scratch)
        {
            for (int j = 0; j < Height; j++)
                Array.Copy(Pixels, j * Width, scratch, (Height - 1 - j) * Width, Width);
            tex.SetPixels32(scratch);
            tex.Apply(false);
        }

        public static Color32 Hex(string hex)
        {
            if (hex.Length == 4) hex = "#" + hex[1] + hex[1] + hex[2] + hex[2] + hex[3] + hex[3];
            return new Color32(Convert.ToByte(hex.Substring(1, 2), 16), Convert.ToByte(hex.Substring(3, 2), 16), Convert.ToByte(hex.Substring(5, 2), 16), 255);
        }

        public static Color32 Rgb(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);
        public static Color32 Rgba(int r, int g, int b, double a) => new Color32((byte)r, (byte)g, (byte)b, (byte)Math.Round(Math.Max(0, Math.Min(1, a)) * 255));
    }
}
