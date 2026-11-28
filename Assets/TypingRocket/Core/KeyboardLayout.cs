// プレイ画面下のキーボード図の割り当て（JIS 配列の文字キー部分）。Web 版 js/keyboard.js の keysFor / fingersFor の移植
using System.Collections.Generic;
using System.Linq;

namespace TypingRocket.Core
{
    public static class KeyboardLayout
    {
        // 段ごとの開始位置（キー幅単位）と並び
        public static readonly (double x, string keys)[] ROWS =
        {
            (0, "1234567890-^¥"),
            (0.5, "qwertyuiop@["),
            (0.75, "asdfghjkl;:]"),
            (1.25, "zxcvbnm,./_")
        };

        // 標準的なホームポジションでの担当指（L/R + 5=小指 … 2=人差し指, 1=親指）
        public static readonly (string finger, string keys)[] FINGER_KEYS =
        {
            ("L5", "1qaz"), ("L4", "2wsx"), ("L3", "3edc"), ("L2", "4rfv5tgb"),
            ("R2", "6yhn7ujm"), ("R3", "8ik,"), ("R4", "9ol."), ("R5", "0p;/-^¥@[:]_")
        };

        public static readonly Dictionary<string, string> FINGER = BuildFinger();

        static Dictionary<string, string> BuildFinger()
        {
            var d = new Dictionary<string, string>();
            foreach (var (f, keys) in FINGER_KEYS) foreach (char k in keys) d[k.ToString()] = f;
            d["ShiftL"] = "L5";
            d["ShiftR"] = "R5";
            d["Space"] = "R1";
            return d;
        }

        // シフトが要る記号は、反対側の手のシフトと組み合わせる
        static readonly Dictionary<string, string> SHIFTED = new Dictionary<string, string> { ["?"] = "/", ["!"] = "1" };

        // 文字 → 押すキー（1〜2個）。図にない文字は空配列
        public static string[] KeysFor(string ch)
        {
            ch = ch ?? "";
            if (ch == " ") return new[] { "Space" };
            string c = SHIFTED.TryGetValue(ch, out var sh) ? sh : ch.ToLowerInvariant();
            if (!FINGER.ContainsKey(c)) return new string[0];
            if (!SHIFTED.ContainsKey(ch)) return new[] { c };
            return new[] { c, FINGER[c][0] == 'L' ? "ShiftR" : "ShiftL" };
        }

        public static string[] FingersFor(string ch) => KeysFor(ch).Select(k => FINGER[k]).ToArray();
    }
}
