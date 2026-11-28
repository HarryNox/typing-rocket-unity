// 結果画面の打ち上げ演出の描画。Web 版 js/rocket.js の描画部分（draw / drawGround / drawRocket / 爆発）の移植
using System;
using System.Collections.Generic;
using System.Linq;
using TypingRocket.Core;
using UnityEngine;
using static TypingRocket.Game.Render.PixelCanvas;

namespace TypingRocket.Game.Render
{
    // 描画の結果のうち、文字（高度表示）とフラッシュは UI 側で重ねる
    public struct SkyFrame
    {
        public RocketPose RocketPose;
        public List<string> Lines;
        public double SkyK;          // 0 = 昼の空, 1 = 宇宙
        public double FlashAlpha;    // 白いフラッシュの濃さ（0 なら無し）
    }

    public static class RocketArt
    {
        public const int DOT = 4; // 1ドットの大きさ(px)

        static readonly (double x, double y, int s)[] STARS = Enumerable.Range(0, 120).Select(i =>
        {
            double r = Math.Sin(i * 12.9898) * 43758.5453;
            double r2 = Math.Sin(i * 78.233) * 12345.678;
            return (r - Math.Floor(r), r2 - Math.Floor(r2), (i % 3) + 1);
        }).ToArray();

        static int[] Mix(int[] a, int[] b, double k) => a.Select((v, i) => (int)JsRound(v + (b[i] - v) * k)).ToArray();

        // Math.round（.5 は大きい方へ）
        public static double JsRound(double v) => Math.Floor(v + 0.5);

        public static SkyFrame Draw(PixelCanvas ctx, FlightPlan plan, double t)
        {
            int W = ctx.Width, H = ctx.Height;
            var s = Rocket.GetPose(plan, t);
            double groundY = H - 70;
            double camY = Math.Max(0, s.Y - (H * 0.55 - 70));
            // 宇宙で爆発するパターンは爆発が画面端で切れないよう、横方向もロケットに近く追う
            double lead = plan.Outcome == Outcome.Tilted ? W * 0.1 : W * 0.25;
            double camX = Math.Sign(s.X) * Math.Max(0, Math.Abs(s.X) - lead);

            // 空（高度が上がるほど暗く）
            double k = Rocket.Clamp01(Math.Log10(1 + s.Alt / 100) / 3);
            var skyRgb = Mix(new[] { 214, 226, 232 }, new[] { 28, 32, 40 }, k);
            var sky = Rgb(skyRgb[0], skyRgb[1], skyRgb[2]);
            ctx.ResetTransform();
            ctx.GlobalAlpha = 1;
            ctx.FillRect(0, 0, W, H, sky);

            // 爆発直後は画面を揺らす（高度表示は揺らさない）
            ctx.Save();
            var shake = s.Exploded ? ShakeOffset(s.ExplodeT) : (0.0, 0.0);
            ctx.Translate(shake.Item1, shake.Item2);

            // 星
            var starColor = Rgba(255, 255, 255, k);
            foreach (var st in STARS)
            {
                double y = Mod(Mod(st.y * H + camY * 0.3 * st.s, H) + H, H);
                double x = Mod(Mod(st.x * W - camX * 0.3, W) + W, W);
                ctx.FillRect(x, y, st.s, st.s, starColor);
            }

            // 地面と発射台
            double gy = groundY + camY;
            if (gy < H) DrawGround(ctx, W, H, (int)JsRound(W / 2.0 - camX), (int)JsRound(gy));

            double rx = JsRound(W / 2.0 + s.X - camX);
            double ry = JsRound(groundY - s.Y + camY);

            // 地上で倒れた時に地面へめり込まないよう持ち上げる
            double lift = s.Y == 0 ? 24 * Math.Sin(s.Angle * Math.PI / 180) : 0;
            if (s.Exploded)
            {
                double a = s.Angle * Math.PI / 180;
                double cx = rx + 44 * Math.Sin(a);
                double cy = Math.Min(ry - lift - 44 * Math.Cos(a), gy - 16);
                if (s.ExplodeT < FUSE)
                {
                    // 点火した TNT のように白く点滅しながら膨らむ
                    double q = s.ExplodeT / FUSE;
                    bool white = (int)Math.Floor(s.ExplodeT / 0.075) % 2 == 0;
                    DrawRocket(ctx, rx, ry - lift, s.Angle, 0, t, new RocketFx { White = white, Scale = 1 + 0.18 * q * q, Cx = cx, Cy = cy });
                }
                if (s.InSpace) DrawSpaceExplosion(ctx, cx, cy, s.ExplodeT);
                else DrawExplosion(ctx, cx, cy, gy, s.ExplodeT);
            }
            else
            {
                double jitter = s.Flame > 0 && s.Y < 5 ? JsRound(Math.Sin(t * 60) * 1.5) : 0;
                DrawRocket(ctx, rx + jitter, ry - lift, s.Angle, s.Flame, t, null);
            }
            ctx.Restore();

            // 高度表示。下降・墜落後や宇宙での爆発後は最高高度も並べる（結果表の「最高到達高度」と揃える）
            var lines = new List<string> { $"高度 {Rocket.FormatAlt(s.Alt)}" };
            if (Rocket.FormatAlt(s.MaxAlt) != Rocket.FormatAlt(s.Alt) || s.InSpace) lines.Add($"最高 {Rocket.FormatAlt(s.MaxAlt)}");
            // 星と重ならないよう下地を敷く
            ctx.GlobalAlpha = 1;
            ctx.FillRect(0, 0, 180, 20 + 22 * lines.Count, sky);

            double flash = 0;
            if (s.Exploded)
            {
                double u = s.ExplodeT - FUSE;
                if (u >= 0 && u < 0.12) flash = 0.85 * (1 - u / 0.12);
            }
            return new SkyFrame { RocketPose = s, Lines = lines, SkyK = k, FlashAlpha = flash };
        }

        // JS の % と同じ（符号は被除数に従う）
        static double Mod(double a, double n) => a - n * Math.Truncate(a / n);

        // ---------- ロケットと発射台（ドット絵調） ----------
        public static readonly string[] ROCKET_MAP =
        {
            ".....KK.....",
            "....KRDK....",
            "....KRDK....",
            "...KRRRDK...",
            "..KRRRRRDK..",
            "..KKKKKKKK..",
            "..KWWWWWSK..",
            "..KWWWWWSK..",
            "..KWKKKKSK..",
            "..KWKLBKSK..",
            "..KWKBBKSK..",
            "..KWKKKKSK..",
            "..KWWWWWSK..",
            "..KRRRRRDK..",
            "..KWWWWWSK..",
            ".KKWWWWWSKK.",
            "KRKWWWWWSKDK",
            "KRKWWWWWSKDK",
            "KRKWWWWWSKDK",
            "KRKWWWWWSKDK",
            "KKKKKKKKKKKK",
            "...KGGGGK..."
        };
        static readonly Dictionary<char, Color32> ROCKET_COLORS = new Dictionary<char, Color32>
        {
            ['K'] = Hex("#222222"), ['W'] = Hex("#fafaf5"), ['S'] = Hex("#d6d3c7"), ['R'] = Hex("#b0432c"),
            ['D'] = Hex("#7e2f1f"), ['B'] = Hex("#5d7a8c"), ['L'] = Hex("#cfe0ea"), ['G'] = Hex("#6b6b6b")
        };
        static readonly Dictionary<char, Color32> ROCKET_WHITE = new Dictionary<char, Color32>
        {
            ['K'] = Hex("#9a9a9a"), ['W'] = Hex("#ffffff"), ['S'] = Hex("#ffffff"), ['R'] = Hex("#ffffff"),
            ['D'] = Hex("#ffffff"), ['B'] = Hex("#ffffff"), ['L'] = Hex("#ffffff"), ['G'] = Hex("#ffffff")
        };
        public const int FLAME_ROWS = 10;
        public const int COLS = 12, ROWS = 22;

        // 鉄骨タワー（上に赤い標識灯、X字の筋交い）
        static readonly string[] TOWER_MAP = new[] { "..RR..", "KKKKKK" }
            .Concat(Enumerable.Repeat(new[] { "KM..MK", "K.MM.K", "KM..MK", "KKKKKK" }, 7).SelectMany(x => x)).ToArray();
        static readonly Dictionary<char, Color32> TOWER_COLORS = new Dictionary<char, Color32>
        {
            ['K'] = Hex("#222222"), ['M'] = Hex("#7a7a74"), ['R'] = Hex("#b0432c")
        };

        public static void PaintMap(PixelCanvas ctx, string[] rows, Dictionary<char, Color32> colors, double x, double y, double size)
        {
            for (int j = 0; j < rows.Length; j++)
            {
                string row = rows[j];
                for (int i = 0; i < row.Length; i++)
                {
                    if (!colors.TryGetValue(row[i], out var c)) continue;
                    ctx.FillRect(x + i * size, y + j * size, size, size, c);
                }
            }
        }

        static readonly Color32 GROUND = Hex("#b9b29f"), SOIL_DARK = Hex("#8a7a5a"), SOIL_LIGHT = Hex("#a3946f");

        // 地面（土）と発射台。ox は発射台の中心、oy は地表の y（どちらも整数 px）
        public static void DrawGround(PixelCanvas ctx, int W, int H, int ox, int oy)
        {
            ctx.FillRect(-10, oy, W + 20, H - oy + 10, GROUND);
            // 土の粒。ワールド座標で固定した模様にして、カメラが動いても一緒に流れるようにする
            int i0 = (int)Math.Floor(-ox / (double)DOT) - 3, i1 = (int)Math.Ceiling((W - ox) / (double)DOT) + 3;
            for (int i = i0; i <= i1; i++)
            {
                for (int j = 0; oy + j * DOT < H + 10; j++)
                {
                    Color32? c = null;
                    if (j == 0) c = SOIL_DARK;
                    else
                    {
                        double r = Math.Sin(i * 12.9898 + j * 78.233) * 43758.5453;
                        double h = r - Math.Floor(r);
                        if (h > 0.93) c = SOIL_LIGHT;
                        else if (h < 0.03) c = SOIL_DARK;
                    }
                    if (c.HasValue) ctx.FillRect(ox + i * DOT, oy + j * DOT, DOT, DOT, c.Value);
                }
            }
            // コンクリートの台座（地表と同じ高さ）。継ぎ目と、ロケットの真下に炎の逃げ溝
            for (int i = -17; i <= 11; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    string c = j == 0 ? "#a19f96" : "#85837b";
                    if (j > 0 && (i + 17) % 6 == 0) c = "#6a6862";
                    if (j > 0 && i >= -3 && i <= 2) c = "#3a3936";
                    if (i == -17 || i == 11) c = "#5e5c57";
                    ctx.FillRect(ox + i * DOT, oy + j * DOT, DOT, DOT, HexCached(c));
                }
            }
            PaintMap(ctx, TOWER_MAP, TOWER_COLORS, ox - 16 * DOT, oy - TOWER_MAP.Length * DOT, DOT);
            // ロケットへ伸びる腕
            PaintMap(ctx, new[] { "KKK", "M.." }, TOWER_COLORS, ox - 10 * DOT, oy - 15 * DOT, DOT);
        }

        static readonly Dictionary<string, Color32> hexCache = new Dictionary<string, Color32>();
        static Color32 HexCached(string h)
        {
            if (!hexCache.TryGetValue(h, out var c)) hexCache[h] = c = Hex(h);
            return c;
        }

        // 噴射炎（ドット単位）。中心ほど明るく、行ごとに幅が揺らぐ
        public static void PaintFlame(PixelCanvas octx, int top, double flame, double t)
        {
            int len = (int)Math.Min(FLAME_ROWS, JsRound((5 + 2 * Math.Sin(t * 40)) * flame + 1.5));
            for (int r = 0; r < len; r++)
            {
                int wob = Math.Sin(t * 31 + r * 1.7) > 0.4 ? 1 : 0;
                int hw = (int)Math.Max(1, JsRound(3 * (1 - (double)r / len) + 0.4) - (r > 0 ? wob : 0));
                for (int dx = -hw; dx < hw; dx++)
                {
                    bool edge = dx == -hw || dx == hw - 1;
                    string c = r < len * 0.45 ? "#fff3c4" : "#f6c453";
                    if (edge) c = "#e08a3c";
                    if (r == len - 1) c = "#b0432c";
                    octx.FillRect(6 + dx, top + r, 1, 1, HexCached(c));
                }
            }
        }

        public sealed class RocketFx
        {
            public bool White;
            public double Scale, Cx, Cy;
        }

        static PixelCanvas rocketCanvas;

        // ロケットの小さな画像（1ドット = 1px）。flame > 0 なら噴射炎も描く
        public static PixelCanvas RocketImage(double flame, double t, bool white)
        {
            if (rocketCanvas == null) rocketCanvas = new PixelCanvas(COLS, ROWS + FLAME_ROWS);
            rocketCanvas.Clear();
            PaintMap(rocketCanvas, ROCKET_MAP, white ? ROCKET_WHITE : ROCKET_COLORS, 0, 0, 1);
            if (flame > 0) PaintFlame(rocketCanvas, ROWS, flame, t);
            return rocketCanvas;
        }

        // ドット絵のロケット（原点 = 機体の底、上向き）
        // 1ドット = 1px の小さな画像に描いてから、補間なしで拡大・回転して貼るので傾いてもにじまない
        // fx: 爆発直前用。white で白塗り、(cx, cy) を中心に scale 倍に膨らませる
        public static void DrawRocket(PixelCanvas ctx, double x, double y, double angle, double flame, double t, RocketFx fx)
        {
            var img = RocketImage(flame, t, fx != null && fx.White);
            ctx.Save();
            if (fx != null)
            {
                ctx.Translate(fx.Cx, fx.Cy);
                ctx.Scale(fx.Scale, fx.Scale);
                ctx.Translate(-fx.Cx, -fx.Cy);
            }
            ctx.Translate(x, y);
            ctx.Rotate(angle * Math.PI / 180);
            ctx.DrawImage(img, -COLS / 2.0 * DOT, -ROWS * DOT, COLS * DOT, img.Height * DOT);
            ctx.Restore();
        }

        // ---------- 爆発（四角い粒のブロック調） ----------
        public const double FUSE = 0.45;

        // 固定シードの疑似乱数（mulberry32）。毎回同じ粒の配置になる
        public static Func<double> Rng(uint seed)
        {
            uint a = seed;
            return () =>
            {
                unchecked
                {
                    a = a + 0x6D2B79F5;
                    uint r = (a ^ (a >> 15)) * (1 | a);
                    r = (r + ((r ^ (r >> 7)) * (61 | r))) ^ r;
                    return (r ^ (r >> 14)) / 4294967296.0;
                }
            };
        }

        sealed class Fire { public double vx, vy, size, life; public Color32 color; }
        sealed class Smoke { public double ox, oy, vx, vy, delay, life, size; public int shade; }
        sealed class Debris { public double vx, vy, size, life; public Color32 color; }

        static readonly string[] FIRE_COLORS = { "#fff3c4", "#f6c453", "#e08a3c", "#b0432c" };

        static readonly (Fire[] fire, Smoke[] smoke, Debris[] debris) PARTICLES = MakeParticles();

        static (Fire[], Smoke[], Debris[]) MakeParticles()
        {
            var rand = Rng(20261027);
            (double, double) Dir(double spread, double up)
            {
                double a = rand() * Math.PI * 2;
                return (Math.Cos(a) * spread, Math.Sin(a) * spread * 0.8 - up);
            }
            var fire = Enumerable.Range(0, 22).Select(_ =>
            {
                var (vx, vy) = Dir(160 + rand() * 220, 40);
                var f = new Fire { vx = vx, vy = vy };
                f.size = 6 + Math.Floor(rand() * 3) * 3;
                f.life = 0.35 + rand() * 0.3;
                f.color = Hex(FIRE_COLORS[(int)Math.Floor(rand() * 4)]);
                return f;
            }).ToArray();
            var smoke = Enumerable.Range(0, 30).Select(_ =>
            {
                var (vx, vy) = Dir(40 + rand() * 110, 25);
                var p = new Smoke();
                p.ox = (rand() - 0.5) * 50; p.oy = (rand() - 0.5) * 40; p.vx = vx; p.vy = vy;
                p.delay = rand() * 0.15; p.life = 0.6 + rand() * 0.25; p.size = 10 + Math.Floor(rand() * 4) * 4;
                p.shade = 200 + (int)Math.Floor(rand() * 5) * 12;
                return p;
            }).ToArray();
            var debris = Enumerable.Range(0, 16).Select(i =>
            {
                var d = new Debris();
                d.vx = (rand() - 0.5) * 420; d.vy = -(220 + rand() * 260); d.size = 5 + Math.Floor(rand() * 3) * 2;
                d.color = i % 4 == 3 ? Hex(new[] { "#fafaf5", "#b0432c" }[(int)Math.Floor(rand() * 2)])
                    : Hex(new[] { "#8a7a5a", "#6b5d43", "#a3946f" }[(int)Math.Floor(rand() * 3)]);
                return d;
            }).ToArray();
            return (fire, smoke, debris);
        }

        static (double, double) ShakeOffset(double et)
        {
            double u = et - FUSE;
            if (u < 0 || u > 0.5) return (0, 0);
            double amp = 6 * (1 - u / 0.5);
            return (JsRound(Math.Sin(u * 90) * amp), JsRound(Math.Cos(u * 70) * amp * 0.7));
        }

        // 画素格子にそろえた四角。下と右に影を付けてドット絵風にする
        static void Block(PixelCanvas ctx, double x, double y, double size, Color32 color, double alpha, Color32? shade = null)
        {
            double sz = Math.Max(2, JsRound(size / 2) * 2);
            double px = JsRound((x - sz / 2) / 2) * 2, py = JsRound((y - sz / 2) / 2) * 2;
            ctx.GlobalAlpha = alpha;
            ctx.FillRect(px, py, sz, sz, color);
            if (shade.HasValue && sz >= 8)
            {
                double e = Math.Max(2, JsRound(sz / 8) * 2);
                ctx.FillRect(px, py + sz - e, sz, e, shade.Value);
                ctx.FillRect(px + sz - e, py, e, sz - e, shade.Value);
            }
        }

        static void DrawExplosion(PixelCanvas ctx, double x, double y, double gy, double et)
        {
            double u = et - FUSE;
            if (u < 0) return;
            ctx.Save();

            // 地面の破片（土・機体のかけら）。放物線で飛び、地面で止まる
            if (gy - y < 60)
            {
                const double G = 900;
                foreach (var d in PARTICLES.debris)
                {
                    double tLand = (-d.vy + Math.Sqrt(d.vy * d.vy + 2 * G * (gy - y))) / G;
                    double tt = Math.Min(u, tLand);
                    double px = x + d.vx * tt;
                    double py = Math.Min(y + d.vy * tt + 0.5 * G * tt * tt, gy - d.size / 2);
                    Block(ctx, px, py, d.size, d.color, 1 - Rocket.Clamp01((u - 0.65) / 0.35));
                }
            }

            // 白〜灰色の四角い煙。膨らみながら漂い、薄れて消える
            foreach (var p in PARTICLES.smoke)
            {
                double v = u - p.delay;
                if (v < 0 || v > p.life) continue;
                double q = v / p.life;
                double drift = Rocket.EaseOut(q);
                double px = x + p.ox + p.vx * drift;
                double sz = p.size * (0.6 + 1.1 * drift);
                double py = Math.Min(y + p.oy + p.vy * drift - 30 * q, gy - sz / 2);
                int c = p.shade;
                Block(ctx, px, py, sz, Rgb(c, c, c), 0.95 * (1 - q * q), Rgb(c - 40, c - 40, c - 40));
            }

            // 火の粉。勢いよく四方へ飛んで小さくなる
            foreach (var p in PARTICLES.fire)
            {
                if (u > p.life) continue;
                double q = u / p.life;
                double drift = Rocket.EaseOut(q) * p.life;
                Block(ctx, x + p.vx * drift, Math.Min(y + p.vy * drift, gy - 3), p.size * (1 - 0.6 * q), p.color, 1);
            }

            ctx.Restore();
        }

        // 宇宙用の粒。上向きの偏りをなくして四方へ均等に広げ、土の代わりに機体の破片を飛ばす
        static readonly (Fire[] fire, Smoke[] smoke, Debris[] hull) SPACE_PARTICLES = MakeSpaceParticles();

        static (Fire[], Smoke[], Debris[]) MakeSpaceParticles()
        {
            var rand = Rng(20261028);
            (double, double) Dir(double speed)
            {
                double a = rand() * Math.PI * 2;
                return (Math.Cos(a) * speed, Math.Sin(a) * speed);
            }
            var fire = Enumerable.Range(0, 22).Select(_ =>
            {
                var (vx, vy) = Dir(160 + rand() * 220);
                var f = new Fire { vx = vx, vy = vy };
                f.size = 6 + Math.Floor(rand() * 3) * 3;
                f.life = 0.35 + rand() * 0.3;
                f.color = Hex(FIRE_COLORS[(int)Math.Floor(rand() * 4)]);
                return f;
            }).ToArray();
            var smoke = Enumerable.Range(0, 30).Select(_ =>
            {
                var (vx, vy) = Dir(50 + rand() * 100);
                var p = new Smoke();
                p.ox = (rand() - 0.5) * 40; p.oy = (rand() - 0.5) * 40; p.vx = vx; p.vy = vy;
                p.delay = rand() * 0.15; p.life = 0.8 + rand() * 0.3; p.size = 10 + Math.Floor(rand() * 4) * 4;
                p.shade = 170 + (int)Math.Floor(rand() * 5) * 12;
                return p;
            }).ToArray();
            string[] hullColors = { "#fafaf5", "#d6d3c7", "#b0432c", "#7e2f1f", "#5d7a8c", "#6b6b6b" };
            var hull = Enumerable.Range(0, 14).Select(_ =>
            {
                var (vx, vy) = Dir(70 + rand() * 190);
                var d = new Debris { vx = vx, vy = vy };
                d.size = DOT * (1 + Math.Floor(rand() * 2));
                d.life = 1.0 + rand() * 0.3;
                d.color = Hex(hullColors[(int)Math.Floor(rand() * 6)]);
                return d;
            }).ToArray();
            return (fire, smoke, hull);
        }

        static void DrawSpaceExplosion(PixelCanvas ctx, double x, double y, double et)
        {
            double u = et - FUSE;
            if (u < 0) return;
            ctx.Save();

            // 煙はゆっくり膨らみながら漂って薄れる（浮き上がらない）
            foreach (var p in SPACE_PARTICLES.smoke)
            {
                double v = u - p.delay;
                if (v < 0 || v > p.life) continue;
                double q = v / p.life;
                double drift = Rocket.EaseOut(q);
                int c = p.shade;
                Block(ctx, x + p.ox + p.vx * drift, y + p.oy + p.vy * drift, p.size * (0.6 + 1.1 * drift),
                    Rgb(c, c, c), 0.9 * (1 - q * q), Rgb(c - 40, c - 40, c - 40));
            }

            // 機体の破片。落ちずにまっすぐ流れていき、最後に消える
            foreach (var d in SPACE_PARTICLES.hull)
            {
                if (u > d.life) continue;
                double q = u / d.life;
                double drift = q * (1 - 0.3 * q) * d.life;
                Block(ctx, x + d.vx * drift, y + d.vy * drift, d.size, d.color, 1 - Rocket.Clamp01((q - 0.7) / 0.3));
            }

            // 火の粉。勢いよく四方へ飛んで小さくなる
            foreach (var p in SPACE_PARTICLES.fire)
            {
                if (u > p.life) continue;
                double q = u / p.life;
                double drift = Rocket.EaseOut(q) * p.life;
                Block(ctx, x + p.vx * drift, y + p.vy * drift, p.size * (1 - 0.6 * q), p.color, 1);
            }

            ctx.Restore();
        }
    }
}
