// ひらがな読み → ローマ字入力の判定（表記ゆれ対応）。Web 版 js/romaji.js の移植
using System;
using System.Collections.Generic;
using System.Linq;

namespace TypingRocket.Core
{
    public sealed class RomajiUnit
    {
        public string Kana;
        public List<string> Alts; // 「ん」はトークン化の途中だけ null
    }

    public static class Romaji
    {
        // 先頭の候補がガイド表示に使われる
        static readonly Dictionary<char, string[]> KANA = new Dictionary<char, string[]>
        {
            ['あ'] = new[] { "a" }, ['い'] = new[] { "i", "yi" }, ['う'] = new[] { "u", "wu", "whu" }, ['え'] = new[] { "e" }, ['お'] = new[] { "o" },
            ['か'] = new[] { "ka", "ca" }, ['き'] = new[] { "ki" }, ['く'] = new[] { "ku", "cu", "qu" }, ['け'] = new[] { "ke" }, ['こ'] = new[] { "ko", "co" },
            ['さ'] = new[] { "sa" }, ['し'] = new[] { "shi", "si", "ci" }, ['す'] = new[] { "su" }, ['せ'] = new[] { "se", "ce" }, ['そ'] = new[] { "so" },
            ['た'] = new[] { "ta" }, ['ち'] = new[] { "chi", "ti" }, ['つ'] = new[] { "tsu", "tu" }, ['て'] = new[] { "te" }, ['と'] = new[] { "to" },
            ['な'] = new[] { "na" }, ['に'] = new[] { "ni" }, ['ぬ'] = new[] { "nu" }, ['ね'] = new[] { "ne" }, ['の'] = new[] { "no" },
            ['は'] = new[] { "ha" }, ['ひ'] = new[] { "hi" }, ['ふ'] = new[] { "fu", "hu" }, ['へ'] = new[] { "he" }, ['ほ'] = new[] { "ho" },
            ['ま'] = new[] { "ma" }, ['み'] = new[] { "mi" }, ['む'] = new[] { "mu" }, ['め'] = new[] { "me" }, ['も'] = new[] { "mo" },
            ['や'] = new[] { "ya" }, ['ゆ'] = new[] { "yu" }, ['よ'] = new[] { "yo" },
            ['ら'] = new[] { "ra" }, ['り'] = new[] { "ri" }, ['る'] = new[] { "ru" }, ['れ'] = new[] { "re" }, ['ろ'] = new[] { "ro" },
            ['わ'] = new[] { "wa" }, ['を'] = new[] { "wo" },
            ['が'] = new[] { "ga" }, ['ぎ'] = new[] { "gi" }, ['ぐ'] = new[] { "gu" }, ['げ'] = new[] { "ge" }, ['ご'] = new[] { "go" },
            ['ざ'] = new[] { "za" }, ['じ'] = new[] { "ji", "zi" }, ['ず'] = new[] { "zu" }, ['ぜ'] = new[] { "ze" }, ['ぞ'] = new[] { "zo" },
            ['だ'] = new[] { "da" }, ['ぢ'] = new[] { "di" }, ['づ'] = new[] { "du" }, ['で'] = new[] { "de" }, ['ど'] = new[] { "do" },
            ['ば'] = new[] { "ba" }, ['び'] = new[] { "bi" }, ['ぶ'] = new[] { "bu" }, ['べ'] = new[] { "be" }, ['ぼ'] = new[] { "bo" },
            ['ぱ'] = new[] { "pa" }, ['ぴ'] = new[] { "pi" }, ['ぷ'] = new[] { "pu" }, ['ぺ'] = new[] { "pe" }, ['ぽ'] = new[] { "po" },
            ['ぁ'] = new[] { "xa", "la" }, ['ぃ'] = new[] { "xi", "li" }, ['ぅ'] = new[] { "xu", "lu" }, ['ぇ'] = new[] { "xe", "le" }, ['ぉ'] = new[] { "xo", "lo" },
            ['ゃ'] = new[] { "xya", "lya" }, ['ゅ'] = new[] { "xyu", "lyu" }, ['ょ'] = new[] { "xyo", "lyo" },
            ['っ'] = new[] { "xtu", "ltu", "xtsu", "ltsu" }, ['ゎ'] = new[] { "xwa", "lwa" },
            ['ー'] = new[] { "-" }, ['、'] = new[] { "," }, ['。'] = new[] { "." }, ['？'] = new[] { "?" }, ['！'] = new[] { "!" }
        };

        static readonly Dictionary<string, string[]> COMBO = new Dictionary<string, string[]>
        {
            ["きゃ"] = new[] { "kya" }, ["きゅ"] = new[] { "kyu" }, ["きょ"] = new[] { "kyo" },
            ["しゃ"] = new[] { "sha", "sya" }, ["しゅ"] = new[] { "shu", "syu" }, ["しょ"] = new[] { "sho", "syo" }, ["しぇ"] = new[] { "she", "sye" },
            ["ちゃ"] = new[] { "cha", "tya", "cya" }, ["ちゅ"] = new[] { "chu", "tyu", "cyu" }, ["ちょ"] = new[] { "cho", "tyo", "cyo" }, ["ちぇ"] = new[] { "che", "tye" },
            ["にゃ"] = new[] { "nya" }, ["にゅ"] = new[] { "nyu" }, ["にょ"] = new[] { "nyo" },
            ["ひゃ"] = new[] { "hya" }, ["ひゅ"] = new[] { "hyu" }, ["ひょ"] = new[] { "hyo" },
            ["みゃ"] = new[] { "mya" }, ["みゅ"] = new[] { "myu" }, ["みょ"] = new[] { "myo" },
            ["りゃ"] = new[] { "rya" }, ["りゅ"] = new[] { "ryu" }, ["りょ"] = new[] { "ryo" },
            ["ぎゃ"] = new[] { "gya" }, ["ぎゅ"] = new[] { "gyu" }, ["ぎょ"] = new[] { "gyo" },
            ["じゃ"] = new[] { "ja", "zya", "jya" }, ["じゅ"] = new[] { "ju", "zyu", "jyu" }, ["じょ"] = new[] { "jo", "zyo", "jyo" }, ["じぇ"] = new[] { "je", "zye" },
            ["ぢゃ"] = new[] { "dya" }, ["ぢゅ"] = new[] { "dyu" }, ["ぢょ"] = new[] { "dyo" },
            ["びゃ"] = new[] { "bya" }, ["びゅ"] = new[] { "byu" }, ["びょ"] = new[] { "byo" },
            ["ぴゃ"] = new[] { "pya" }, ["ぴゅ"] = new[] { "pyu" }, ["ぴょ"] = new[] { "pyo" },
            ["ふぁ"] = new[] { "fa" }, ["ふぃ"] = new[] { "fi" }, ["ふぇ"] = new[] { "fe" }, ["ふぉ"] = new[] { "fo" },
            ["てぃ"] = new[] { "thi" }, ["でぃ"] = new[] { "dhi" }, ["うぃ"] = new[] { "wi" }, ["うぇ"] = new[] { "we" }
        };

        const string SMALL = "ぁぃぅぇぉゃゅょ";
        const string VOWELS = "aiueo";

        static List<string> Uniq(IEnumerable<string> list) => list.Distinct().ToList(); // Distinct は最初の出現順を保つ

        static List<string> Product(IEnumerable<string> a, IEnumerable<string> b)
        {
            var output = new List<string>();
            foreach (var x in a) foreach (var y in b) output.Add(x + y);
            return output;
        }

        // 1文字（拗音は2文字）単位の候補を作る
        static RomajiUnit BasicUnit(string reading, int i)
        {
            char c = reading[i];
            if (i + 1 < reading.Length && SMALL.IndexOf(reading[i + 1]) >= 0 && KANA.ContainsKey(c))
            {
                string pair = reading.Substring(i, 2);
                var alts = (COMBO.TryGetValue(pair, out var combo) ? combo : new string[0])
                    .Concat(Product(KANA[c], KANA[reading[i + 1]]));
                return new RomajiUnit { Kana = pair, Alts = Uniq(alts) };
            }
            if (!KANA.ContainsKey(c)) throw new ArgumentException("未対応の文字: " + c);
            return new RomajiUnit { Kana = c.ToString(), Alts = KANA[c].ToList() };
        }

        public static List<RomajiUnit> Tokenize(string reading)
        {
            var units = new List<RomajiUnit>();
            int i = 0;
            while (i < reading.Length)
            {
                char c = reading[i];
                if (c == 'っ' && i + 1 < reading.Length && reading[i + 1] != 'っ' && reading[i + 1] != 'ん')
                {
                    // 促音は次の音と合わせて1単位にする（tte / xtute 等）
                    var next = BasicUnit(reading, i + 1);
                    var doubled = new List<string>();
                    foreach (var a in next.Alts)
                    {
                        if (VOWELS.IndexOf(a[0]) < 0 && a[0] != 'n') doubled.Add(a[0] + a);
                        if (a.StartsWith("ch", StringComparison.Ordinal)) doubled.Add("t" + a);
                    }
                    var alts = Uniq(doubled.Concat(Product(KANA['っ'], next.Alts)));
                    units.Add(new RomajiUnit { Kana = "っ" + next.Kana, Alts = alts });
                    i += 1 + next.Kana.Length;
                }
                else if (c == 'ん')
                {
                    units.Add(new RomajiUnit { Kana = "ん", Alts = null });
                    i += 1;
                }
                else
                {
                    var u = BasicUnit(reading, i);
                    units.Add(u);
                    i += u.Kana.Length;
                }
            }
            // 「ん」は次の音を見て単独 n を許すか決める（次も「ん」ならまだ null なので n は許さない。JS と同じ）
            for (int k = 0; k < units.Count; k++)
            {
                var u = units[k];
                if (u.Alts != null) continue;
                var next = k + 1 < units.Count ? units[k + 1] : null;
                var alts = new List<string> { "nn", "n'", "xn" };
                if (next != null && next.Alts != null && next.Alts.All(a => "aiueoyn".IndexOf(a[0]) < 0)) alts.Insert(0, "n");
                u.Alts = alts;
            }
            return units;
        }
    }

    public struct RomajiGuide
    {
        public string Typed;
        public string Rest;
    }

    public sealed class RomajiMatcher
    {
        public readonly string Reading;
        public readonly List<RomajiUnit> Units;
        int idx;
        string buf = "";
        readonly List<string> typed = new List<string>();

        public RomajiMatcher(string reading)
        {
            Reading = reading;
            Units = Romaji.Tokenize(reading);
        }

        public bool Done => idx >= Units.Count;

        // 正打鍵なら true、ミスなら false
        public bool Input(char ch)
        {
            if (Done) return false;
            var u = Units[idx];
            string nb = buf + ch;
            var ext = u.Alts.Where(a => a.StartsWith(nb, StringComparison.Ordinal)).ToList();
            if (ext.Count > 0)
            {
                buf = nb;
                if (ext.Contains(nb) && !ext.Any(a => a.Length > nb.Length)) Complete();
                return true;
            }
            // 「n」のように確定済みの候補で止まっている場合は次の音へ進めて判定
            var next = idx + 1 < Units.Count ? Units[idx + 1] : null;
            if (u.Alts.Contains(buf) && next != null && next.Alts.Any(a => a[0] == ch))
            {
                Complete();
                return Input(ch);
            }
            return false;
        }

        void Complete()
        {
            typed.Add(buf);
            idx++;
            buf = "";
        }

        // ガイド表示用: 入力済み部分と残り部分
        public RomajiGuide Guide()
        {
            string t = string.Concat(typed) + buf;
            string rest = "";
            if (!Done)
            {
                var u = Units[idx];
                string cur = u.Alts.FirstOrDefault(a => a.StartsWith(buf, StringComparison.Ordinal)) ?? u.Alts[0];
                rest = cur.Substring(buf.Length);
                for (int k = idx + 1; k < Units.Count; k++) rest += Units[k].Alts[0];
            }
            return new RomajiGuide { Typed = t, Rest = rest };
        }

        // 入力済みのかな文字数
        public int KanaDone()
        {
            int n = 0;
            for (int k = 0; k < idx; k++) n += Units[k].Kana.Length;
            return n;
        }
    }
}
