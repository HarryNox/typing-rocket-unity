// 判定・軌道計算（純粋関数）。Web 版 js/rocket.js の前半の移植
using System;

namespace TypingRocket.Core
{
    public enum Outcome { NoLaunch, Crash, Tilted, Clear }

    public struct Judge
    {
        public int Correct, Miss, Total, Target, Minutes;
        public double Rate;
        public Outcome Outcome;
        public bool Cleared => Outcome == Outcome.Clear;
    }

    public struct FlightPlan
    {
        public Outcome Outcome;
        public double Tilt;
        public double PeakAltM;
        public double Duration;
    }

    public struct RocketPose
    {
        public double X, Y, Angle, Flame, Alt, MaxAlt, ExplodeT;
        public bool Exploded, InSpace, Done;
    }

    public struct ResultMessage
    {
        public string Title, Detail;
    }

    public static class Rocket
    {
        public const int CHARS_PER_MIN = 50;
        public const int CLEAR_RATE = 95;  // %
        public const int CRASH_RATE = 80;  // %
        public const int KM_PER_CHAR = 2;  // 到達高度 = 文字数 × 2km
        public const double HOP_MAX_M = 20; // 発射失敗時に浮く最大高さ (m)

        public static int TargetChars(int minutes) => CHARS_PER_MIN * minutes;

        // 正タイプ率に応じた傾き(度)。100%で0度、95%で5度、80%で35度、0%で90度（連続・単調）
        public static double TiltDeg(double rate)
        {
            double r = Math.Max(0, Math.Min(1, rate));
            if (r >= 0.95) return (1 - r) * 100;
            if (r >= 0.80) return 5 + (0.95 - r) * 200;
            return 35 + (0.80 - r) * (55 / 0.80);
        }

        // correct=正打鍵数（=文字数）, miss=ミス打鍵数
        public static Judge Judge(int correct, int miss, int minutes)
        {
            int target = TargetChars(minutes);
            int total = correct + miss;
            double rate = total > 0 ? (double)correct / total : 0;
            Outcome outcome;
            // 浮動小数の誤差を避けるため整数で比較
            if (correct < target) outcome = Outcome.NoLaunch;
            else if ((long)correct * 100 < (long)CRASH_RATE * total) outcome = Outcome.Crash;
            else if ((long)correct * 100 < (long)CLEAR_RATE * total) outcome = Outcome.Tilted;
            else outcome = Outcome.Clear;
            return new Judge { Correct = correct, Miss = miss, Total = total, Rate = rate, Target = target, Minutes = minutes, Outcome = outcome };
        }

        public static ResultMessage MessageFor(Judge j)
        {
            switch (j.Outcome)
            {
                case Outcome.NoLaunch:
                    return new ResultMessage { Title = "発射失敗", Detail = $"文字数が足りません（あと {j.Target - j.Correct} 文字）。" };
                case Outcome.Crash:
                    return new ResultMessage { Title = "墜落", Detail = $"正タイプ率が {CRASH_RATE}% 未満のため、途中でコースを外れました。" };
                case Outcome.Tilted:
                    return new ResultMessage { Title = "宇宙で爆発", Detail = "打ち上げは成功しましたが、正タイプ率が足りず宇宙で爆発しました。" };
                default:
                    return new ResultMessage { Title = "クリア", Detail = "ほぼまっすぐ上昇しました。" };
            }
        }

        // 高度(m) ⇔ 画面上の高さ(px)。大きな高度も収まるよう対数で圧縮
        public static double AltToPx(double m) => 200 * Math.Log10(1 + m / 10);
        public static double PxToAlt(double px) => 10 * (Math.Pow(10, px / 200) - 1);

        public static FlightPlan MakeFlightPlan(Judge j)
        {
            double tilt = TiltDeg(j.Rate);
            double fullAltM = (double)j.Correct * KM_PER_CHAR * 1000;
            switch (j.Outcome)
            {
                case Outcome.NoLaunch:
                    {
                        double peakAltM = HOP_MAX_M * Math.Min(1, (double)j.Correct / j.Target);
                        return new FlightPlan { Outcome = j.Outcome, Tilt = tilt, PeakAltM = peakAltM, Duration = 5.2 };
                    }
                case Outcome.Crash:
                    return new FlightPlan { Outcome = j.Outcome, Tilt = tilt, PeakAltM = fullAltM * 0.4, Duration = 6.7 };
                case Outcome.Tilted:
                    return new FlightPlan { Outcome = j.Outcome, Tilt = tilt, PeakAltM = fullAltM, Duration = 6.4 };
                default:
                    return new FlightPlan { Outcome = j.Outcome, Tilt = tilt, PeakAltM = fullAltM, Duration = 6.0 };
            }
        }

        public static double EaseInOut(double p) => p * p * (3 - 2 * p);
        public static double EaseOut(double p) => 1 - (1 - p) * (1 - p);
        public static double Clamp01(double p) => Math.Max(0, Math.Min(1, p));

        // t秒時点のロケットの姿勢。x,y は画面px（y は地面からの高さ）、angle は度（右に傾くと正）
        // alt は現在の高度、maxAlt はそこまでの最高高度 (m)
        public static RocketPose GetPose(FlightPlan plan, double t)
        {
            double peakPx = AltToPx(plan.PeakAltM);
            var s = new RocketPose { Done = t >= plan.Duration };

            if (plan.Outcome == Outcome.NoLaunch)
            {
                const double IGN0 = 1.5;
                if (t < IGN0)
                {
                    s.Flame = 0.3 + 0.3 * Math.Abs(Math.Sin(t * 25)); // 点火するが出力不足
                    return s;
                }
                const double HOP_END = 2.5, TIP_END = 3.7;
                if (t < HOP_END)
                {
                    double q = (t - IGN0) / (HOP_END - IGN0);
                    s.Y = peakPx * Math.Sin(Math.PI * q);
                    s.Flame = 0.5 * (1 - q);
                    s.Angle = 6 * Math.Sin(t * 18) * q;
                }
                else if (t < TIP_END)
                {
                    double q = (t - HOP_END) / (TIP_END - HOP_END);
                    s.Angle = 90 * q * q;
                }
                else
                {
                    s.Angle = 90;
                    s.Exploded = true;
                    s.ExplodeT = t - TIP_END;
                }
                s.Alt = PxToAlt(s.Y);
                s.MaxAlt = t >= (IGN0 + HOP_END) / 2 ? plan.PeakAltM : s.Alt;
                return s;
            }

            const double IGN = 1.0;
            if (t < IGN)
            {
                s.Flame = t / IGN;
                return s;
            }

            if (plan.Outcome == Outcome.Crash)
            {
                const double UP = 2.2, VEER = 2.0;
                double tu = t - IGN;
                s.Flame = 1;
                if (tu < UP)
                {
                    double p = tu / UP;
                    s.Y = peakPx * EaseOut(p);
                    s.Angle = 8 * Math.Sin(t * 12) * p; // ふらつきながら上昇
                }
                else if (tu < UP + VEER)
                {
                    double q = (tu - UP) / VEER;
                    s.Y = peakPx * (1 - q * q);
                    s.X = 260 * Math.Sin(q * Math.PI / 2);
                    s.Angle = 10 + 125 * q;
                    s.Flame = q < 0.6 ? 1 : 0;
                }
                else
                {
                    s.X = 260;
                    s.Angle = 135;
                    s.Flame = 0;
                    s.Exploded = true;
                    s.ExplodeT = tu - UP - VEER;
                }
                s.Alt = PxToAlt(s.Y);
                s.MaxAlt = tu >= UP ? plan.PeakAltM : s.Alt;
                return s;
            }

            // tilted: 傾いたまま加速して上昇し、到達高度（宇宙）で爆発する。破片は無重力なのでその場に残る
            if (plan.Outcome == Outcome.Tilted)
            {
                const double UP = 3.5;
                double tu = t - IGN;
                double p = Clamp01(tu / UP);
                double ramp = Clamp01(tu / 0.8);
                s.Angle = plan.Tilt * ramp;
                s.Y = peakPx * p * (0.3 + 0.7 * p);
                s.X = s.Y * Math.Tan(plan.Tilt * Math.PI / 180) * ramp;
                if (tu < UP)
                {
                    s.Flame = 1;
                    s.Alt = PxToAlt(s.Y);
                }
                else
                {
                    s.Exploded = true;
                    s.ExplodeT = tu - UP;
                    s.InSpace = true;
                    s.Alt = plan.PeakAltM;
                }
                s.MaxAlt = s.Alt;
                return s;
            }

            // clear: 傾き tilt のまま上昇し、到達高度で止まる
            {
                const double FLY = 4.5;
                double p = Clamp01((t - IGN) / FLY);
                double ramp = Clamp01((t - IGN) / 0.8);
                s.Flame = 1;
                s.Y = peakPx * EaseInOut(p);
                s.Angle = plan.Tilt * ramp;
                s.X = s.Y * Math.Tan(plan.Tilt * Math.PI / 180) * ramp;
                s.Alt = p >= 1 ? plan.PeakAltM : PxToAlt(s.Y);
                s.MaxAlt = s.Alt;
                return s;
            }
        }

        public static string FormatAlt(double m)
        {
            if (m < 1000) return $"{JsFormat.ToFixed(m, 1)} m";
            return $"{JsFormat.ToFixed(m / 1000, 1)} km";
        }

        // app.js の formatRate
        public static string FormatRate(int correct, int total)
        {
            if (total == 0) return "—";
            return JsFormat.ToFixed(Math.Floor((double)correct / total * 1000) / 10, 1) + "%";
        }

        // app.js の formatTime（残り時間 m:ss、秒は切り上げ）
        public static string FormatTime(double ms)
        {
            long sec = (long)Math.Ceiling(Math.Max(0, ms) / 1000);
            return $"{sec / 60}:{(sec % 60).ToString().PadLeft(2, '0')}";
        }
    }
}
