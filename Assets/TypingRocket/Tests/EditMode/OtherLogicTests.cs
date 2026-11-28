// Web 版 tests/status.test.js・keyboard.test.js・sentences.test.js・ranking.test.js（ゲーム側に残る部分）の移植
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TypingRocket.Core;

namespace TypingRocket.Tests
{
    public class StatusTests
    {
        // 3分・目標150文字。60秒経過時点で 50 文字なら予測ちょうど 150
        static string At(int correct, int miss, double elapsedMs = 60000) =>
            PlayStatusLogic.Classify(new PlayStatusLogic.Stats { Correct = correct, Miss = miss, ElapsedMs = elapsedMs, TotalMs = 180000, Target = 150 });

        [Test]
        public void 序盤はニュートラル()
        {
            Assert.AreEqual("neutral", At(40, 30, 4999));
            Assert.AreEqual("neutral", At(40, 0, 4999));
            Assert.AreEqual("neutral", At(9, 0, 5000));
            Assert.AreEqual("neutral", At(5, 4, 30000));
            Assert.AreEqual("aura", At(10, 0, 5000));
        }

        [Test]
        public void 正タイプ率_95ちょうどはオーラ_未満は煙()
        {
            Assert.AreEqual("aura", At(95, 5));
            Assert.AreEqual("smoke", At(94, 5));
            Assert.AreEqual("aura", At(190, 10));
            Assert.AreEqual("smoke", At(189, 10));
        }

        [Test]
        public void ペース_予測ちょうど目標はオーラ_足りなければ煙()
        {
            Assert.AreEqual("aura", At(50, 0));
            Assert.AreEqual("smoke", At(49, 0));
            Assert.AreEqual("smoke", At(50, 0, 60001));
            Assert.AreEqual("smoke", PlayStatusLogic.Classify(new PlayStatusLogic.Stats { Correct = 9, Miss = 1, ElapsedMs = 10000, TotalMs = 60000, Target = 50 }));
            Assert.AreEqual("aura", PlayStatusLogic.Classify(new PlayStatusLogic.Stats { Correct = 19, Miss = 1, ElapsedMs = 10000, TotalMs = 60000, Target = 50 }));
        }

        [Test]
        public void 率とペースの両方が足りないと濃い煙()
        {
            Assert.AreEqual("smoke-heavy", At(49, 5));
            Assert.AreEqual("smoke", At(50, 5));
            Assert.AreEqual("smoke", At(49, 2));
            Assert.AreEqual("smoke-heavy", At(10, 40));
        }

        [Test]
        public void smooth_新しい状態がHOLD_MS続くまで表示を変えない()
        {
            double H = PlayStatusLogic.HOLD_MS;
            var t = PlayStatusLogic.Smooth(null, "neutral", 0);
            Assert.AreEqual("neutral", t.Shown);
            t = PlayStatusLogic.Smooth(t, "aura", 1000);
            Assert.AreEqual("neutral", t.Shown);
            t = PlayStatusLogic.Smooth(t, "aura", 1000 + H - 1);
            Assert.AreEqual("neutral", t.Shown);
            t = PlayStatusLogic.Smooth(t, "aura", 1000 + H);
            Assert.AreEqual("aura", t.Shown);
            t = PlayStatusLogic.Smooth(t, "smoke", 5000);
            t = PlayStatusLogic.Smooth(t, "aura", 5000 + H);
            Assert.AreEqual("aura", t.Shown);
            t = PlayStatusLogic.Smooth(t, "smoke", 7000 + H);
            Assert.AreEqual("aura", t.Shown);
            t = PlayStatusLogic.Smooth(t, "smoke-heavy", 7000 + H + 1000);
            t = PlayStatusLogic.Smooth(t, "smoke-heavy", 7000 + 2 * H + 999);
            Assert.AreEqual("aura", t.Shown);
            t = PlayStatusLogic.Smooth(t, "smoke-heavy", 7000 + 2 * H + 1000);
            Assert.AreEqual("smoke-heavy", t.Shown);
        }
    }

    public class KeyboardTests
    {
        [Test]
        public void ホームポジションの担当指()
        {
            var want = new Dictionary<string, string>
            {
                ["L5"] = "1qaz", ["L4"] = "2wsx", ["L3"] = "3edc", ["L2"] = "4rfv5tgb",
                ["R2"] = "6yhn7ujm", ["R3"] = "8ik,", ["R4"] = "9ol.", ["R5"] = "0p;/-"
            };
            foreach (var kv in want)
                foreach (char k in kv.Value)
                {
                    CollectionAssert.AreEqual(new[] { k.ToString() }, KeyboardLayout.KeysFor(k.ToString()));
                    CollectionAssert.AreEqual(new[] { kv.Key }, KeyboardLayout.FingersFor(k.ToString()), k.ToString());
                }
            CollectionAssert.AreEqual(new[] { "L5" }, KeyboardLayout.FingersFor("A"));
            CollectionAssert.AreEqual(new[] { "R1" }, KeyboardLayout.FingersFor(" "));
        }

        [Test]
        public void シフト付きの記号は反対側のシフトと組み合わせる_図にない文字は光らない()
        {
            CollectionAssert.AreEqual(new[] { "/", "ShiftL" }, KeyboardLayout.KeysFor("?"));
            CollectionAssert.AreEqual(new[] { "R5", "L5" }, KeyboardLayout.FingersFor("?"));
            CollectionAssert.AreEqual(new[] { "1", "ShiftR" }, KeyboardLayout.KeysFor("!"));
            CollectionAssert.IsEmpty(KeyboardLayout.KeysFor(null));
            CollectionAssert.IsEmpty(KeyboardLayout.KeysFor("\t"));
        }
    }

    public class SentenceTests
    {
        [Test]
        public void 課題文は200文() => Assert.AreEqual(200, Sentences.All.Length);

        [Test]
        public void 読みはひらがなと長音だけで_すべてトークン化できる()
        {
            foreach (var s in Sentences.All)
            {
                Assert.IsTrue(Regex.IsMatch(s.Reading, "^[ぁ-ゖー]+$"), s.Text);
                Assert.DoesNotThrow(() => Romaji.Tokenize(s.Reading), s.Text);
            }
        }

        [Test]
        public void かなの長さは8から22文字()
        {
            foreach (var s in Sentences.All) Assert.IsTrue(s.Reading.Length >= 8 && s.Reading.Length <= 22, $"{s.Reading} ({s.Reading.Length})");
        }

        [Test]
        public void 表示テキストと読みに重複がない()
        {
            Assert.AreEqual(Sentences.All.Length, Sentences.All.Select(s => s.Text).Distinct().Count());
            Assert.AreEqual(Sentences.All.Length, Sentences.All.Select(s => s.Reading).Distinct().Count());
        }

        sealed class Item { public int I; public override string ToString() => I.ToString(); }

        // 周をまたいで n 周ぶん出題した列を返す（app.js の nextSentence と同じ使い方）
        static List<List<T>> Play<T>(IReadOnlyList<T> items, int rounds) where T : class
        {
            var output = new List<List<T>>();
            var order = new List<T>();
            for (int r = 0; r < rounds; r++)
            {
                order = Order.ShuffleRound(items, order.Count >= items.Count && items.Count > 0 ? order[items.Count - 1] : null);
                output.Add(order);
            }
            return output;
        }

        [Test]
        public void 出題順_各周で全文が1回ずつ出て_隣り合う2文が同じにならない()
        {
            foreach (int n in new[] { 1, 2, 3, 5, 200 })
            {
                var items = Enumerable.Range(0, n).Select(i => new Item { I = i }).ToList();
                var rounds = Play(items, n <= 5 ? 5000 : 200);
                foreach (var round in rounds)
                {
                    Assert.AreEqual(n, round.Count);
                    Assert.AreEqual(n, round.Distinct().Count());
                    Assert.IsTrue(round.All(items.Contains));
                }
                if (n == 1) continue;
                var flat = rounds.SelectMany(x => x).ToList();
                for (int k = 1; k < flat.Count; k++) Assert.AreNotSame(flat[k - 1], flat[k], $"n={n} k={k}");
            }
        }

        [Test]
        public void 出題順_先頭が直前の文と同じになる乱数でも入れ替わる_元の配列は変えない()
        {
            var items = new List<string> { "a", "b", "c" };
            Func<double> zero = () => 0;
            CollectionAssert.AreEqual(new[] { "b", "c", "a" }, Order.ShuffleRound(items, "x", zero));
            CollectionAssert.AreEqual(new[] { "c", "b", "a" }, Order.ShuffleRound(items, items[1], zero));
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, items);
            CollectionAssert.IsEmpty(Order.ShuffleRound(new List<string>(), "a"));
            CollectionAssert.AreEqual(new[] { "a" }, Order.ShuffleRound(new List<string> { "a" }, "a"));
        }

        [Test]
        public void 出題順_2周目の先頭の分布が偏りすぎない()
        {
            var items = new List<string> { "a", "b", "c", "d" };
            var count = items.ToDictionary(x => x, x => 0);
            for (int k = 0; k < 8000; k++) count[Order.ShuffleRound(items, items[0])[0]]++;
            Assert.AreEqual(0, count["a"]);
            foreach (var x in new[] { "b", "c", "d" }) Assert.IsTrue(count[x] > 2300 && count[x] < 3000, string.Join(",", count));
        }
    }

    public class RankingTests
    {
        [Test]
        public void 打ち上げ成功のときだけ登録できる_境界はクリア判定と同じ()
        {
            for (int m = 1; m <= 5; m++)
            {
                int t = 50 * m;
                Assert.IsTrue(RankingScore.CanRegister(t, 0, m), $"{m}分 {t}文字");
                Assert.IsFalse(RankingScore.CanRegister(t - 1, 0, m), $"{m}分 {t - 1}文字");
                int c = (int)Math.Ceiling(t / 19.0) * 19;
                Assert.IsTrue(RankingScore.CanRegister(c, c / 19, m), $"{m}分 {c}/{c / 19}");
                Assert.IsFalse(RankingScore.CanRegister(c, c / 19 + 1, m), $"{m}分 {c}/{c / 19 + 1}");
            }
            Assert.IsTrue(RankingScore.CanRegister(190, 10, 3));
            Assert.IsFalse(RankingScore.CanRegister(949, 51, 3));
            Assert.IsTrue(RankingScore.CanRegister(950, 50, 3));
            Assert.IsTrue(RankingScore.CanRegister(150, 7, 3));
            Assert.IsFalse(RankingScore.CanRegister(150, 8, 3));
            Assert.IsFalse(RankingScore.CanRegister(200, 27, 3));
            Assert.IsFalse(RankingScore.CanRegister(149, 0, 3));
            Assert.IsFalse(RankingScore.CanRegister(200, 100, 3));
            for (int m = 1; m <= 5; m++)
                for (int correct = 0; correct <= 400; correct += 7)
                    for (int miss = 0; miss <= 40; miss++)
                        Assert.AreEqual(Rocket.Judge(correct, miss, m).Cleared, RankingScore.CanRegister(correct, miss, m), $"{m} {correct} {miss}");
        }

        [Test]
        public void ありえない打鍵数と不正な時間は送らない()
        {
            Assert.IsTrue(RankingScore.CanRegister(600, 0, 1));    // 上限ちょうど
            Assert.IsTrue(RankingScore.CanRegister(250, 0, 5));
            Assert.IsFalse(RankingScore.CanRegister(1800, 1, 3)); // 3分で 1801 打鍵
            Assert.IsFalse(RankingScore.CanRegister(190, 10, 6));
            Assert.IsFalse(RankingScore.CanRegister(190, 10, 0));
            Assert.IsFalse(RankingScore.CanRegister(-1, 0, 3));
            Assert.IsFalse(RankingScore.CanRegister(0, 0, 3));
        }

        [Test]
        public void ボードは1分が1_3分が2_他の時間はなし()
        {
            // unityroom のスコアボードは 1 ゲーム 2 つまで。0 = 送らない
            CollectionAssert.AreEqual(new[] { 1, 0, 2, 0, 0 }, new[] { 1, 2, 3, 4, 5 }.Select(RankingScore.BoardFor));
            CollectionAssert.AreEqual(new[] { true, false, true, false, false }, new[] { 1, 2, 3, 4, 5 }.Select(RankingScore.HasBoard));
            Assert.IsFalse(RankingScore.HasBoard(0));
            Assert.IsFalse(RankingScore.HasBoard(6));
        }

        // worker/rules.js の compareScores（文字数 → 正タイプ率 → 登録順）と同じ並び
        static int Compare((int id, int correct, int miss) a, (int id, int correct, int miss) b)
        {
            if (a.correct != b.correct) return b.correct - a.correct;
            long r = (long)b.correct * (a.correct + a.miss) - (long)a.correct * (b.correct + b.miss);
            if (r != 0) return Math.Sign(r);
            return a.id - b.id;
        }

        [Test]
        public void 並び順_文字数_正タイプ率_登録順()
        {
            var rows = new[] { (1, 200, 5), (2, 210, 10), (3, 200, 2), (4, 200, 5), (5, 150, 0) };
            var web = rows.ToList();
            web.Sort(Compare);
            CollectionAssert.AreEqual(new[] { 2, 3, 1, 4, 5 }, web.Select(r => r.Item1));
            // unityroom の降順（同点は先に送った順）でも同じ並びになる
            var room = rows.OrderByDescending(r => RankingScore.ScoreFor(r.Item2, r.Item3)).ThenBy(r => r.Item1).Select(r => r.Item1);
            CollectionAssert.AreEqual(new[] { 2, 3, 1, 4, 5 }, room);
        }

        [Test]
        public void スコアの並びはWeb版の並び順と一致する_整数部は文字数()
        {
            var rows = new List<(int id, int correct, int miss)>();
            int id = 0;
            for (int m = 1; m <= 5; m++)
                for (int correct = 50 * m; correct <= 600 * m; correct += 37)
                    for (int miss = 0; miss <= correct / 19 && correct + miss <= 600 * m; miss += 1)
                        rows.Add((id++, correct, miss));
            foreach (var r in rows)
            {
                float s = RankingScore.ScoreFor(r.correct, r.miss);
                Assert.AreEqual(r.correct, (int)Math.Round(s), $"{r.correct}/{r.miss} 四捨五入");
                Assert.AreEqual(r.correct, (int)Math.Floor(s), $"{r.correct}/{r.miss} 切り捨て");
            }
            // 隣り合う組で、Web 版の並びが厳密に上なら unityroom のスコアも下回らない（float の丸めで同点になることはある）
            var sorted = rows.ToList();
            sorted.Sort(Compare);
            for (int i = 1; i < sorted.Count; i++)
                Assert.IsTrue(RankingScore.ScoreFor(sorted[i - 1].correct, sorted[i - 1].miss) >= RankingScore.ScoreFor(sorted[i].correct, sorted[i].miss),
                    $"{sorted[i - 1]} vs {sorted[i]}");
            // 現実的な範囲（3000 文字以下）でミス1回の差は区別できる
            Assert.Greater(RankingScore.ScoreFor(500, 3), RankingScore.ScoreFor(500, 4));
            Assert.Greater(RankingScore.ScoreFor(1000, 10), RankingScore.ScoreFor(1000, 11));
        }
    }
}
