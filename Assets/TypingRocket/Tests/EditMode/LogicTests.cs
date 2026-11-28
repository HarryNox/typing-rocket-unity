// Web 版 tests/logic.test.js の移植（表記ゆれ・判定・軌道）
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TypingRocket.Core;

namespace TypingRocket.Tests
{
    public class LogicTests
    {
        static (bool done, int miss) TypeAll(string reading, string keys)
        {
            var m = new RomajiMatcher(reading);
            int miss = 0;
            foreach (char k in keys) if (!m.Input(k)) miss++;
            return (m.Done, miss);
        }

        static void AssertTyped(string reading, string keys)
        {
            Assert.AreEqual((true, 0), TypeAll(reading, keys), $"{reading} = {keys}");
        }

        [Test]
        public void 表記ゆれ_shi_si_tsu_tu_chi_ti_fu_hu_ji_zi_がすべて受理される()
        {
            var cases = new (string, string[])[]
            {
                ("し", new[] { "shi", "si", "ci" }),
                ("つ", new[] { "tsu", "tu" }),
                ("ち", new[] { "chi", "ti" }),
                ("ふ", new[] { "fu", "hu" }),
                ("じ", new[] { "ji", "zi" }),
                ("しゃ", new[] { "sha", "sya", "shixya", "silya" }),
                ("ちょ", new[] { "cho", "tyo", "cyo" }),
                ("じゅ", new[] { "ju", "zyu", "jyu" })
            };
            foreach (var (reading, variants) in cases)
                foreach (var v in variants) AssertTyped(reading, v);
        }

        [Test]
        public void ん_nn_アポストロフィ_子音前の単独n()
        {
            AssertTyped("ほんを", "honnwo");
            AssertTyped("ほんを", "hon'wo");
            AssertTyped("ほんを", "honwo");
            // 母音・y の前の単独 n は不可（honya は ほにゃ になってしまう）
            Assert.IsFalse(TypeAll("ほんや", "honya").done);
            AssertTyped("ほんや", "honnya");
            Assert.IsFalse(TypeAll("こんい", "koni").done);
            AssertTyped("こんい", "konni");
            AssertTyped("てんき", "tenki");
            AssertTyped("てんき", "tennki");
            // 文末の ん は nn が必要
            Assert.IsFalse(TypeAll("ぱん", "pan").done);
            AssertTyped("ぱん", "pann");
        }

        [Test]
        public void ん_xn_も受理される()
        {
            AssertTyped("ぱん", "paxn");
            AssertTyped("てんき", "texnki");
        }

        [Test]
        public void っ_子音の重ね_xtu_tchi()
        {
            AssertTyped("いって", "itte");
            AssertTyped("いって", "ixtute");
            AssertTyped("まっちゃ", "maccha");
            AssertTyped("まっちゃ", "matcha");
            AssertTyped("まっちゃ", "mattya");
        }

        [Test]
        public void っ_ltu_ltsu_xtsu_と_ちゃ_の別解()
        {
            AssertTyped("いって", "iltute");
            AssertTyped("いって", "iltsute");
            AssertTyped("いって", "ixtsute");
            AssertTyped("ちゃ", "cha");
            AssertTyped("ちゃ", "tya");
            AssertTyped("ちゃ", "cya");
            AssertTyped("ちゃ", "chixya");
            AssertTyped("ちゃ", "tilya");
        }

        [Test]
        public void ミス打鍵は進まずカウントされる()
        {
            var m = new RomajiMatcher("か");
            Assert.IsFalse(m.Input('x'));
            Assert.AreEqual("", m.Guide().Typed);
            Assert.IsTrue(m.Input('k'));
            Assert.IsTrue(m.Input('a'));
            Assert.IsTrue(m.Done);
        }

        [Test]
        public void 文の最後でのミスは進まず_正しい打鍵で打ち切れる()
        {
            var m = new RomajiMatcher("ぱん");
            foreach (char k in "pan") Assert.IsTrue(m.Input(k));
            Assert.IsFalse(m.Done);
            Assert.IsFalse(m.Input('a'));
            Assert.IsFalse(m.Done);
            Assert.AreEqual("pan", m.Guide().Typed);
            Assert.AreEqual("n", m.Guide().Rest);
            Assert.IsTrue(m.Input('n'));
            Assert.IsTrue(m.Done);
            Assert.IsFalse(m.Input('x')); // 打ち終えた後の打鍵はミス
        }

        [Test]
        public void 全課題文がガイド通りに打ち切れる_打鍵数はガイド長()
        {
            foreach (var s in Sentences.All)
            {
                string guide = new RomajiMatcher(s.Reading).Guide().Rest;
                Assert.AreEqual((true, 0), TypeAll(s.Reading, guide), s.Reading);
            }
        }

        [Test]
        public void 目標文字数は50x分()
        {
            CollectionAssert.AreEqual(new[] { 50, 100, 150, 200, 250 }, new[] { 1, 2, 3, 4, 5 }.Select(Rocket.TargetChars));
        }

        [Test]
        public void 判定_4パターンと境界値()
        {
            var zero = Rocket.Judge(0, 0, 1);
            Assert.AreEqual(Outcome.NoLaunch, zero.Outcome);
            Assert.AreEqual(0, zero.Rate);
            Assert.AreEqual(Outcome.Clear, Rocket.Judge(150, 0, 3).Outcome);
            Assert.AreEqual(Outcome.NoLaunch, Rocket.Judge(149, 0, 3).Outcome);
            Assert.AreEqual(Outcome.Clear, Rocket.Judge(190, 10, 3).Outcome);
            Assert.AreEqual(Outcome.Tilted, Rocket.Judge(189, 10, 3).Outcome); // 94.97%
            Assert.AreEqual(Outcome.Tilted, Rocket.Judge(200, 50, 3).Outcome);
            Assert.AreEqual(Outcome.Crash, Rocket.Judge(200, 51, 3).Outcome); // 79.68%
            Assert.AreEqual(Outcome.NoLaunch, Rocket.Judge(100, 100, 3).Outcome);
            Assert.AreEqual(Outcome.Clear, Rocket.Judge(57, 3, 1).Outcome);
        }

        [Test]
        public void 傾きは正タイプ率に対して連続_単調減少()
        {
            double prev = double.PositiveInfinity;
            for (double r = 0; r <= 1.00001; r += 0.001)
            {
                double d = Rocket.TiltDeg(r);
                Assert.IsTrue(d <= prev + 1e-9, $"rate {r}");
                if (!double.IsInfinity(prev)) Assert.IsTrue(prev - d < 0.3, $"jump at {r}");
                prev = d;
            }
            Assert.AreEqual(0, Rocket.TiltDeg(1));
            Assert.IsTrue(Math.Abs(Rocket.TiltDeg(0.95) - 5) < 1e-9);
            Assert.IsTrue(Math.Abs(Rocket.TiltDeg(0.80) - 35) < 1e-9);
        }

        sealed class Sim
        {
            public Judge J;
            public FlightPlan Plan;
            public List<RocketPose> Poses;
            public RocketPose Last => Poses[Poses.Count - 1];
            public double MaxY => Poses.Max(p => p.Y);
            public double MaxAngle => Poses.Max(p => Math.Abs(p.Angle));
        }

        static Sim Simulate(int correct, int miss, int min)
        {
            var j = Rocket.Judge(correct, miss, min);
            var plan = Rocket.MakeFlightPlan(j);
            var poses = new List<RocketPose>();
            for (double t = 0; t <= plan.Duration + 0.5; t += 0.05) poses.Add(Rocket.GetPose(plan, t));
            return new Sim { J = j, Plan = plan, Poses = poses };
        }

        [Test]
        public void 軌道_文字数不足は少し浮いて倒れて爆発()
        {
            var s = Simulate(100, 2, 3);
            Assert.AreEqual(Outcome.NoLaunch, s.Plan.Outcome);
            Assert.IsTrue(s.MaxY > 0 && s.Plan.PeakAltM <= 20, $"hop {s.Plan.PeakAltM}m");
            Assert.IsTrue(s.Last.Exploded);
            Assert.AreEqual(90, s.Last.Angle);
            var z = Simulate(0, 0, 3);
            Assert.AreEqual(0, z.MaxY);
            Assert.IsTrue(z.Last.Exploded);
        }

        [Test]
        public void 軌道_80未満は上昇後に横へそれて墜落()
        {
            var s = Simulate(200, 86, 3);
            Assert.AreEqual(Outcome.Crash, s.Plan.Outcome);
            Assert.IsTrue(s.MaxY > 100);
            Assert.IsTrue(s.MaxAngle > 90);
            Assert.IsTrue(s.Last.X > 100);
            Assert.AreEqual(0, s.Last.Y);
            Assert.IsTrue(s.Last.Exploded);
        }

        [Test]
        public void 軌道_80から95は傾いて上昇し宇宙で爆発()
        {
            var s = Simulate(200, 27, 3);
            Assert.AreEqual(Outcome.Tilted, s.Plan.Outcome);
            Assert.IsTrue(s.Last.Exploded);
            Assert.IsTrue(s.Last.InSpace);
            Assert.IsTrue(s.Last.Angle > 5 && s.Last.Angle <= 35, $"angle {s.Last.Angle}");
            int boom = s.Poses.FindIndex(p => p.Exploded);
            Assert.IsTrue(boom > 0);
            for (int i = 1; i < boom; i++) Assert.IsTrue(s.Poses[i].Y >= s.Poses[i - 1].Y);
            Assert.AreEqual(1, s.Poses[boom - 1].Flame);
            foreach (var p in s.Poses.Skip(boom))
            {
                Assert.AreEqual(200 * 2000, p.Alt);
                Assert.AreEqual(s.MaxY, p.Y);
                Assert.AreEqual(0, p.Flame);
            }
            Assert.IsTrue(s.Poses[boom].Alt >= 100 * 1000);
            var a81 = Simulate(200, 47, 3);
            var a94 = Simulate(200, 13, 3);
            Assert.AreEqual(Outcome.Tilted, a81.Plan.Outcome);
            Assert.AreEqual(Outcome.Tilted, a94.Plan.Outcome);
            Assert.IsTrue(a81.Last.Angle > a94.Last.Angle + 20, $"{a81.Last.Angle} vs {a94.Last.Angle}");
            Assert.IsTrue(a81.Last.X > a94.Last.X);
            Assert.AreEqual("宇宙で爆発", Rocket.MessageFor(s.J).Title);
        }

        [Test]
        public void 軌道_95以上はほぼ真上に到達()
        {
            var s = Simulate(220, 4, 3);
            Assert.AreEqual(Outcome.Clear, s.Plan.Outcome);
            Assert.IsFalse(s.Last.Exploded);
            Assert.IsTrue(s.Last.Angle <= 5);
            Assert.AreEqual(220 * 2000, s.Last.Alt);
        }

        [Test]
        public void 到達高度は文字数に比例()
        {
            double a = Rocket.MakeFlightPlan(Rocket.Judge(150, 0, 3)).PeakAltM;
            double b = Rocket.MakeFlightPlan(Rocket.Judge(300, 0, 3)).PeakAltM;
            Assert.AreEqual(a * 2, b);
        }

        [Test]
        public void 最高高度_墜落と発射失敗では爆発後も結果表の値を保つ()
        {
            foreach (var (c, m) in new[] { (200, 86), (100, 2), (220, 4), (200, 27), (0, 0) })
            {
                var s = Simulate(c, m, 3);
                for (int i = 1; i < s.Poses.Count; i++)
                {
                    Assert.IsTrue(s.Poses[i].MaxAlt >= s.Poses[i - 1].MaxAlt - 1e-6, $"{s.Plan.Outcome} maxAlt 単調増加");
                    Assert.IsTrue(s.Poses[i].MaxAlt >= s.Poses[i].Alt - 1e-6);
                }
                Assert.AreEqual(Rocket.FormatAlt(s.Plan.PeakAltM), Rocket.FormatAlt(s.Last.MaxAlt), s.Plan.Outcome.ToString());
            }
            var crash = Simulate(200, 86, 3);
            Assert.AreEqual(0, crash.Last.Alt);
            Assert.AreEqual(crash.Plan.PeakAltM, crash.Last.MaxAlt);
        }

        [Test]
        public void 結果の文言はWeb版と同じ()
        {
            var nl = Rocket.MessageFor(Rocket.Judge(100, 3, 3));
            Assert.AreEqual("発射失敗", nl.Title);
            Assert.AreEqual("文字数が足りません（あと 50 文字）。", nl.Detail);
            Assert.AreEqual("正タイプ率が 80% 未満のため、途中でコースを外れました。", Rocket.MessageFor(Rocket.Judge(200, 86, 3)).Detail);
            Assert.AreEqual("クリア", Rocket.MessageFor(Rocket.Judge(220, 4, 3)).Title);
        }

        [Test]
        public void 書式はJavaScriptのtoFixedと同じ()
        {
            Assert.AreEqual("0.3", JsFormat.ToFixed(0.25, 1));   // ちょうど中間は大きい方
            Assert.AreEqual("1.00", JsFormat.ToFixed(1.005, 2)); // 1.005 は実際には 1.00499…
            Assert.AreEqual("400.0", JsFormat.ToFixed(400, 1));
            Assert.AreEqual("0.0", JsFormat.ToFixed(0, 1));
            Assert.AreEqual("88.1%", Rocket.FormatRate(200, 227));
            Assert.AreEqual("—", Rocket.FormatRate(0, 0));
            Assert.AreEqual("95.0%", Rocket.FormatRate(57, 60));
            Assert.AreEqual("400.0 km", Rocket.FormatAlt(400000));
            Assert.AreEqual("20.0 m", Rocket.FormatAlt(20));
            Assert.AreEqual("3:00", Rocket.FormatTime(180000));
            Assert.AreEqual("2:59", Rocket.FormatTime(179000));
            Assert.AreEqual("3:00", Rocket.FormatTime(179001));
            Assert.AreEqual("0:00", Rocket.FormatTime(-5));
        }
    }
}
