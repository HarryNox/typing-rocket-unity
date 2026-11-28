// プレイ画面右上の調子表示の判定（純粋関数）。Web 版 js/status.js の classify / smooth の移植
namespace TypingRocket.Core
{
    public static class PlayStatusLogic
    {
        public const int CLEAR_RATE = 95;    // %（Rocket.CLEAR_RATE と同じ）
        public const double WARMUP_MS = 5000; // 開始からこの時間は判定しない
        public const int WARMUP_KEYS = 10;    // 打鍵数がこれ未満の間も判定しない
        public const double HOLD_MS = 1500;   // 新しい状態がこの時間続いたら表示を切り替える（ちらつき防止）

        public const string Neutral = "neutral", Aura = "aura", Smoke = "smoke", SmokeHeavy = "smoke-heavy";

        public struct Stats
        {
            public int Correct, Miss, Target;
            public double ElapsedMs, TotalMs;
        }

        // ペースは「今の文字数 ÷ 経過時間」から予測した最終文字数と目標を比べる。浮動小数の誤差を避けて整数で比較
        public static string Classify(Stats s)
        {
            int total = s.Correct + s.Miss;
            if (s.ElapsedMs < WARMUP_MS || total < WARMUP_KEYS) return Neutral;
            bool lowRate = (long)s.Correct * 100 < (long)CLEAR_RATE * total;
            bool slow = s.Correct * s.TotalMs < s.Target * s.ElapsedMs;
            if (lowRate && slow) return SmokeHeavy;
            if (lowRate || slow) return Smoke;
            return Aura;
        }

        public sealed class Track
        {
            public string Shown, Pending;
            public double Since;
        }

        // 表示中の状態 shown と、切り替え待ちの状態 pending（since から続いている）
        public static Track Smooth(Track track, string raw, double now)
        {
            if (track == null) return new Track { Shown = raw, Pending = raw, Since = now };
            if (raw == track.Shown) return new Track { Shown = raw, Pending = raw, Since = now };
            if (raw != track.Pending) return new Track { Shown = track.Shown, Pending = raw, Since = now };
            if (now - track.Since >= HOLD_MS) return new Track { Shown = raw, Pending = raw, Since = now };
            return track;
        }
    }
}
