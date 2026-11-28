// 開始画面の飾り（js/title.js）とプレイ画面の調子表示（js/status.js）の描画
using System;
using System.Collections.Generic;
using TypingRocket.Core;
using UnityEngine;
using static TypingRocket.Game.Render.PixelCanvas;

namespace TypingRocket.Game.Render
{
    public static class TitleArt
    {
        const int DOT = RocketArt.DOT;
        static readonly Color32 SKY = Hex("#d6e2e8");

        // 小さな雲。W = 白、S = 影
        static readonly string[][] CLOUD_MAPS =
        {
            new[] { "...WWW....", ".WWWWWWW..", "WWWWWWWWWW", ".SSSSSSSS." },
            new[] { "..WW...", "WWWWWW.", "SSSSSSS" }
        };
        static readonly Dictionary<char, Color32> CLOUD_COLORS = new Dictionary<char, Color32> { ['W'] = Hex("#fafaf5"), ['S'] = Hex("#bfccd3") };

        static double Snap(double v) => RocketArt.JsRound(v / DOT) * DOT;

        // lampOn: タワー上の標識灯。点滅させるのはこれだけ
        public static void Draw(PixelCanvas ctx, bool lampOn)
        {
            int W = ctx.Width, H = ctx.Height;
            ctx.ResetTransform();
            ctx.GlobalAlpha = 1;
            ctx.FillRect(0, 0, W, H, SKY);
            RocketArt.PaintMap(ctx, CLOUD_MAPS[0], CLOUD_COLORS, Snap(W * 0.08), Snap(H * 0.14), DOT);
            RocketArt.PaintMap(ctx, CLOUD_MAPS[1], CLOUD_COLORS, Snap(W * 0.68), Snap(H * 0.3), DOT);

            int ox = (int)Snap(W * 0.55), oy = H - (int)Snap(Math.Min(40, H * 0.22));
            RocketArt.DrawGround(ctx, W, H, ox, oy);
            RocketArt.DrawRocket(ctx, ox, oy, 0, 0, 0, null);
            if (!lampOn) ctx.FillRect(ox - 14 * DOT, oy - 30 * DOT, 2 * DOT, DOT, Hex("#6e3a2e"));
        }
    }

    public static class StatusArt
    {
        public const int W = 44, H = 64;  // 表示サイズ
        const double SCALE = 0.5;         // 結果画面のロケット（1ドット 4px）を 1ドット 2px に縮める
        const int D = 2;                  // このキャンバスでの1ドット
        const int COLS = RocketArt.COLS, ROWS = RocketArt.ROWS;
        const double RX = W / 2.0;        // 機体の底の中心
        const double RY = 56;

        static List<(int i, int j)>[] halo;

        // 機体のシルエットを 1〜2 ドット太らせた輪（オーラ用）
        static List<(int, int)>[] BuildHalo()
        {
            int cw = COLS + 4, ch = ROWS + 4;
            bool Solid(int i, int j)
            {
                if (i < 2 || j < 2 || i >= 2 + COLS || j >= 2 + ROWS) return false;
                return RocketArt.ROCKET_MAP[j - 2][i - 2] != '.';
            }
            var ring = new[] { new List<(int, int)>(), new List<(int, int)>() };
            for (int j = 0; j < ch; j++)
                for (int i = 0; i < cw; i++)
                {
                    if (Solid(i, j)) continue;
                    int d = 3;
                    for (int dj = -2; dj <= 2; dj++)
                        for (int di = -2; di <= 2; di++)
                            if (Solid(i + di, j + dj)) d = Math.Min(d, Math.Max(Math.Abs(di), Math.Abs(dj)));
                    if (d <= 2) ring[d - 1].Add((i - 2 - COLS / 2, j - 2 - ROWS));
                }
            return ring;
        }

        // 煙の粒。ノズルから左右に分かれて、機体の横をゆっくり上がりながら薄れる
        static readonly (int side, double phase)[] PUFFS =
        {
            (-1, 0.0), (1, 0.33), (-1, 0.66), (1, 0.16), (-1, 0.5), (1, 0.83)
        };
        const double PUFF_LIFE = 2.6; // 秒

        static void DrawSmoke(PixelCanvas ctx, double t, double level, double heavyLevel)
        {
            int count = heavyLevel > 0.5 ? 6 : 4;
            var rgb = heavyLevel > 0.5 ? (112, 109, 103) : (158, 155, 148);
            for (int n = 0; n < count; n++)
            {
                var p = PUFFS[n];
                double q = ((t / PUFF_LIFE + p.phase) % 1 + 1) % 1;
                double dx = p.side * (3 + RocketArt.JsRound(q * 5)) * D;
                double dy = -RocketArt.JsRound(q * 14) * D;
                int size = q < 0.3 ? 2 : 3;
                double alpha = level * (0.5 + 0.15 * heavyLevel) * Math.Sin(Math.PI * Math.Min(1, q * 1.15));
                if (alpha <= 0.01) continue;
                alpha = Math.Round(alpha, 3);
                double x = RX + dx - (size * D) / 2.0, y = RY + dy - size * D;
                ctx.FillRect(RocketArt.JsRound(x / D) * D, RocketArt.JsRound(y / D) * D, size * D, size * D, Rgba(rgb.Item1, rgb.Item2, rgb.Item3, alpha));
            }
        }

        public static void Draw(PixelCanvas ctx, double t, double aura, double smoke, double heavy)
        {
            ctx.ResetTransform();
            ctx.GlobalAlpha = 1;
            ctx.Clear();
            if (aura > 0.01)
            {
                if (halo == null) halo = BuildHalo();
                double breathe = 0.85 + 0.15 * Math.Sin(t * 2 * Math.PI / 3); // 3秒周期でわずかに濃淡
                var rings = new[] { (halo[0], 0.42), (halo[1], 0.2) };
                foreach (var (dots, k) in rings)
                {
                    var c = Rgba(240, 190, 70, Math.Round(aura * k * breathe, 3));
                    foreach (var (i, j) in dots) ctx.FillRect(RX + i * D, RY + j * D, D, D, c);
                }
            }
            if (smoke > 0.01) DrawSmoke(ctx, t, smoke, heavy);

            ctx.Save();
            ctx.Translate(RX, RY);
            ctx.Scale(SCALE, SCALE);
            RocketArt.DrawRocket(ctx, 0, 0, 0, 0, 0, null);
            ctx.Restore();
        }
    }
}
