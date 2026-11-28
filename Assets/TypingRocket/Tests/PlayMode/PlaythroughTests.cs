// 実際にキーを流して遊ぶテスト（Web 版 tests/e2e.js の通し確認に相当）
using System.Collections;
using NUnit.Framework;
using TypingRocket.Core;
using TypingRocket.Game;
using UnityEngine.TestTools;

namespace TypingRocket.Tests
{
    public class PlaythroughTests
    {
        AppHarness h;

        [SetUp] public void SetUp() => h = new AppHarness();
        [TearDown] public void TearDown() => h.Dispose();

        TypingRocketApp App => h.App;

        IEnumerator StartGame(int minutes)
        {
            yield return h.Boot();
            Assert.AreEqual(Phase.Start, App.Phase);
            App.SelectMinutes(minutes);
            h.Key(" ");
            Assert.AreEqual(Phase.Countdown, App.Phase);
            h.Advance(3000);
            Assert.AreEqual(Phase.Play, App.Phase);
        }

        [UnityTest]
        public IEnumerator 起動ロゴはキーで飛ばせて_そのキーでは始まらない()
        {
            yield return null;
            App.Pump();
            Assert.AreEqual(Phase.Splash, App.Phase);
            Assert.IsTrue(App.SplashVisible);
            h.Key("Shift"); // 修飾キーだけでは飛ばさない
            Assert.AreEqual(Phase.Splash, App.Phase);
            h.Key(" ");
            Assert.AreEqual(Phase.Start, App.Phase);
            Assert.IsFalse(App.SplashVisible);
        }

        [UnityTest]
        public IEnumerator 起動ロゴは約2秒半で自動で消える()
        {
            yield return null;
            App.Pump();
            h.Advance(2600);
            Assert.AreEqual(Phase.Splash, App.Phase);
            h.Advance(200);
            Assert.AreEqual(Phase.Start, App.Phase);
        }

        [UnityTest]
        public IEnumerator 目標文字数は50x分で変わる()
        {
            yield return h.Boot();
            for (int m = 1; m <= 5; m++)
            {
                App.SelectMinutes(m);
                StringAssert.Contains($"<b>{50 * m}</b> 文字以上", App.GoalChars);
            }
        }

        [UnityTest]
        public IEnumerator 文を打ち切ると次の文へ進み_ミスが数えられ_Enterで集計される()
        {
            yield return StartGame(1);
            Assert.AreEqual("1:00", App.HudTime);
            Assert.AreEqual("0 / 50", App.HudChars);
            int correct = 0, miss = 0;
            for (int n = 0; n < 4; n++)
            {
                string before = App.SentenceText;
                int no = App.SentenceNo;
                string keys = AppHarness.Variant(App.RomajiGuideRest);
                h.Type(keys);
                correct += keys.Length;
                Assert.AreEqual(no + 1, App.SentenceNo, "次の文へ進む");
                Assert.AreNotEqual(before, App.SentenceText, "周の中で同じ文は続かない");
                h.Type("vv"); // v はどの表記にも出てこない
                miss += 2;
                Assert.AreEqual(correct, App.Correct);
                Assert.AreEqual(miss, App.Miss);
                Assert.AreEqual($"{correct} / 50", App.HudChars);
            }
            // 途中まで打った状態
            string g = App.RomajiGuideRest;
            h.Type(g.Substring(0, 3));
            correct += 3;
            h.Advance(1000);
            Assert.AreEqual("0:59", App.HudTime);
            StringAssert.StartsWith(Rocket.FormatRate(correct, correct + miss), App.HudRate);
            h.Key("Enter");
            Assert.AreEqual(Phase.Result, App.Phase);
            var j = Rocket.Judge(correct, miss, 1);
            Assert.AreEqual(Rocket.MessageFor(j).Title, App.ResultTitle);
            Assert.AreEqual($"{correct} 文字", App.ResultChars);
            Assert.AreEqual("目標 50 文字以上", App.ResultTarget);
            Assert.AreEqual($"{miss} 回", App.ResultMiss);
            Assert.AreEqual(Rocket.FormatRate(correct, correct + miss), App.ResultRate);
            Assert.AreEqual(Rocket.FormatAlt(Rocket.MakeFlightPlan(j).PeakAltM), App.ResultAlt);
            // 演出が終わるまで表は出ない
            Assert.IsFalse(App.ResultPanelVisible);
            h.Advance(7000);
            Assert.IsTrue(App.ResultPanelVisible);
        }

        // 目標を超えるまで正しく打つ（ミス数を指定）。打った文字数を返す
        int TypeAtLeast(int chars, int misses)
        {
            int typed = 0;
            while (typed < chars)
            {
                string keys = App.RomajiGuideRest;
                h.Type(keys);
                typed += keys.Length;
            }
            for (int i = 0; i < misses; i++) h.Key("v");
            return typed;
        }

        [UnityTest]
        public IEnumerator 時間切れで集計され_クリア判定がWeb版と同じ数値になる_1分()
        {
            yield return StartGame(1);
            int typed = TypeAtLeast(50, 2);
            h.Advance(60000 + 200);
            Assert.AreEqual(Phase.Result, App.Phase);
            var j = Rocket.Judge(typed, 2, 1);
            Assert.AreEqual(Outcome.Clear, j.Outcome, $"{typed}/2");
            Assert.AreEqual("クリア", App.ResultTitle);
            Assert.AreEqual("ほぼまっすぐ上昇しました。", App.ResultDetail.Substring(App.ResultDetail.IndexOf('>') + 1));
            Assert.AreEqual($"{typed} 文字", App.ResultChars);
            // クリアは unityroom のボード1へ送る（スコア = 文字数 + 正タイプ率 × 0.1）
            Assert.AreEqual(1, h.Sender.Sent.Count);
            Assert.AreEqual(1, h.Sender.Sent[0].board);
            Assert.AreEqual(RankingScore.ScoreFor(typed, 2), h.Sender.Sent[0].score);
            StringAssert.Contains("1分ランキングに送信しました", App.ResultEntryText);
        }

        [UnityTest]
        public IEnumerator 制限時間5分_目標250文字_未達は発射失敗()
        {
            yield return StartGame(5);
            Assert.AreEqual("5:00", App.HudTime);
            Assert.AreEqual("0 / 250", App.HudChars);
            int typed = TypeAtLeast(100, 0);
            h.Advance(5 * 60000 + 200);
            Assert.AreEqual(Phase.Result, App.Phase);
            Assert.AreEqual("発射失敗", App.ResultTitle);
            StringAssert.Contains($"あと {250 - typed} 文字", App.ResultDetail);
            Assert.AreEqual("目標 250 文字以上", App.ResultTarget);
            Assert.AreEqual(0, h.Sender.Sent.Count, "クリアしていない記録は送らない");
            StringAssert.Contains(Ranking.NO_BOARD, App.ResultEntryText); // 5分はランキング対象外
        }

        [UnityTest]
        public IEnumerator 制限時間3分のクリアはボード2へ送る()
        {
            yield return StartGame(3);
            int typed = TypeAtLeast(150, 1);
            h.Key("Enter");
            Assert.AreEqual("クリア", App.ResultTitle);
            Assert.AreEqual(1, h.Sender.Sent.Count);
            Assert.AreEqual(2, h.Sender.Sent[0].board);
            Assert.AreEqual(RankingScore.ScoreFor(typed, 1), h.Sender.Sent[0].score);
            StringAssert.Contains("3分ランキングに送信しました", App.ResultEntryText);
        }

        [UnityTest]
        public IEnumerator 制限時間2分はクリアしても送らず_対象外の案内を出す()
        {
            yield return StartGame(2);
            TypeAtLeast(100, 0);
            h.Key("Enter");
            Assert.AreEqual("クリア", App.ResultTitle);
            Assert.AreEqual(0, h.Sender.Sent.Count);
            StringAssert.Contains(Ranking.NO_BOARD, App.ResultEntryText);
        }

        [Test]
        public void 送信は1分と3分のクリアだけ_他の時間は対象外の案内()
        {
            for (int m = 1; m <= 5; m++)
            {
                var r = Ranking.Submit(m, 60 * m, 0, false); // どの時間でもクリアの記録
                if (m == 1 || m == 3)
                    Assert.AreEqual(($"{m}分ランキングに送信しました", true), r.Value, $"{m}分");
                else
                {
                    Assert.AreEqual((Ranking.NO_BOARD, false), r.Value, $"{m}分");
                    Assert.AreEqual((Ranking.NO_BOARD, false), Ranking.Submit(m, 10, 0, false).Value, $"{m}分（未クリアも同じ案内）");
                }
            }
            CollectionAssert.AreEqual(new[] { (1, RankingScore.ScoreFor(60, 0)), (2, RankingScore.ScoreFor(180, 0)) }, h.Sender.Sent);
            Assert.AreEqual((Ranking.NOT_CLEARED, false), Ranking.Submit(3, 149, 0, false).Value);
            Assert.IsNull(Ranking.Submit(2, 120, 0, true), "デモ再生は何も出さない");
            Assert.AreEqual(2, h.Sender.Sent.Count);
        }

        [UnityTest]
        public IEnumerator 正タイプ率80から95は宇宙で爆発_80未満は墜落()
        {
            yield return StartGame(1);
            int typed = TypeAtLeast(60, 0);
            int miss = (int)System.Math.Ceiling(typed * 0.1); // 約 90%
            for (int i = 0; i < miss; i++) h.Key("v");
            h.Key("Enter");
            Assert.AreEqual(Rocket.Judge(typed, miss, 1).Outcome, Outcome.Tilted);
            Assert.AreEqual("宇宙で爆発", App.ResultTitle);
            StringAssert.Contains(Ranking.NOT_CLEARED, App.ResultEntryText); // 1分（対象）でクリアしていない
            h.Advance(8000);
            App.ClickRetry();
            Assert.AreEqual(Phase.Start, App.Phase);

            h.Key(" ");
            h.Advance(3000);
            typed = TypeAtLeast(60, 0);
            miss = typed / 2; // 約 67%
            for (int i = 0; i < miss; i++) h.Key("v");
            h.Key("Enter");
            Assert.AreEqual(Outcome.Crash, Rocket.Judge(typed, miss, 1).Outcome);
            Assert.AreEqual("墜落", App.ResultTitle);
            StringAssert.Contains("正タイプ率が 80% 未満のため", App.ResultDetail);
        }

        [UnityTest]
        public IEnumerator 文字0で集計すると発射失敗_正タイプ率はダッシュ()
        {
            yield return StartGame(1);
            h.Key("Enter");
            Assert.AreEqual(Phase.Result, App.Phase);
            Assert.AreEqual("発射失敗", App.ResultTitle);
            StringAssert.Contains("あと 50 文字", App.ResultDetail);
            Assert.AreEqual("0 文字", App.ResultChars);
            Assert.AreEqual("—", App.ResultRate);
            Assert.AreEqual("0 回", App.ResultMiss);
            Assert.AreEqual("0.0 m", App.ResultAlt);
        }

        [UnityTest]
        public IEnumerator カウント中の打鍵は数えず_Enterも効かない_Escでタイトルへ()
        {
            yield return h.Boot();
            h.Key(" ");
            h.Advance(500);
            Assert.IsTrue(App.CountdownVisible);
            Assert.AreEqual("3", App.CountdownText);
            h.Type("abc");
            h.Key("Enter");
            Assert.AreEqual(Phase.Countdown, App.Phase);
            Assert.AreEqual(0, App.Correct + App.Miss);
            h.Advance(1000);
            Assert.AreEqual("2", App.CountdownText);
            h.Key("Escape");
            Assert.AreEqual(Phase.Start, App.Phase);
            h.Advance(5000);
            Assert.AreEqual(Phase.Start, App.Phase, "カウントの続きで始まらない");
        }

        [UnityTest]
        public IEnumerator プレイ中にEscでタイトルへ戻ると記録は残らない()
        {
            yield return StartGame(1);
            h.Type(App.RomajiGuideRest.Substring(0, 2));
            h.Key("Escape");
            Assert.AreEqual(Phase.Start, App.Phase);
            Assert.AreEqual(0, h.Sender.Sent.Count);
            h.Advance(70000);
            Assert.AreEqual(Phase.Start, App.Phase);
        }

        [UnityTest]
        public IEnumerator タイトルでEscを押しても何も起きない()
        {
            yield return h.Boot();
            h.Key("Escape");
            Assert.AreEqual(Phase.Start, App.Phase);
            h.Key(" ", repeat: true); // 押しっぱなしのスペースでは始まらない
            Assert.AreEqual(Phase.Start, App.Phase);
        }

        [UnityTest]
        public IEnumerator ShiftやCapsLockの大文字も受け付け_修飾キーだけの打鍵は数えない()
        {
            yield return StartGame(1);
            string g = App.RomajiGuideRest;
            h.Key("Shift");
            h.Key(g.Substring(0, 1).ToUpperInvariant());
            h.Key(g.Substring(1, 1).ToUpperInvariant());
            Assert.AreEqual(2, App.Correct);
            Assert.AreEqual(0, App.Miss);
            App.OnKeyDown(new KeyEvent { Key = g.Substring(2, 1), Ctrl = true }); // Ctrl+文字は無視
            Assert.AreEqual(2, App.Correct + App.Miss);
            h.Key("Unidentified");
            Assert.AreEqual(2, App.Correct + App.Miss);
        }

        [UnityTest]
        public IEnumerator 文の最後でのミスは進まずカウントされ_正しく打つと次の文へ()
        {
            yield return StartGame(1);
            string g = App.RomajiGuideRest;
            int no = App.SentenceNo;
            h.Type(g.Substring(0, g.Length - 1));
            h.Key("v");
            Assert.AreEqual(1, App.Miss);
            Assert.AreEqual(no, App.SentenceNo);
            h.Key(g.Substring(g.Length - 1));
            Assert.AreEqual(no + 1, App.SentenceNo);
            Assert.AreEqual(g.Length, App.Correct);
        }

        [UnityTest]
        public IEnumerator 日本語入力オンの打鍵は数えず案内を出す()
        {
            yield return StartGame(1);
            Assert.IsFalse(App.ImeWarnVisible);
            h.Key("Process");
            Assert.IsTrue(App.ImeWarnVisible);
            h.Key("k", composing: true);
            Assert.AreEqual(0, App.Correct + App.Miss);
            App.QuitGame();
            h.Key(" ");
            Assert.IsFalse(App.ImeWarnVisible, "次のゲームでは消える");
        }

        [UnityTest]
        public IEnumerator キーボード図は次のキーを光らせ_ミスしたキーを一瞬赤くする()
        {
            yield return h.Boot();
            h.Key(" ");
            CollectionAssert.IsEmpty(App.Keyboard.OnKeys, "カウント中は光らない");
            h.Advance(3000);
            string next = App.RomajiGuideRest.Substring(0, 1);
            CollectionAssert.AreEquivalent(KeyboardLayout.KeysFor(next), App.Keyboard.OnKeys);
            h.Key("q");
            if (App.Miss == 1)
            {
                CollectionAssert.AreEquivalent(new[] { "q" }, App.Keyboard.MissKeys);
                h.Advance(300);
                CollectionAssert.IsEmpty(App.Keyboard.MissKeys);
            }
        }

        [UnityTest]
        public IEnumerator 調子表示_正確で速いとオーラ_ミスが多いと煙()
        {
            yield return StartGame(1);
            for (int i = 0; i < 4; i++) { h.Type(App.RomajiGuideRest); h.Advance(1000); }
            h.Advance(4000);
            Assert.AreEqual(PlayStatusLogic.Aura, App.StatusShown);
            Assert.IsTrue(App.StatusVisible);
            for (int i = 0; i < 30; i++) h.Key("v");
            h.Advance(2000);
            Assert.AreEqual(PlayStatusLogic.Smoke, App.StatusShown);
        }

        [UnityTest]
        public IEnumerator HMACキーが未設定ならスコアは送らず案内を出す()
        {
            h.Sender.Available = false;
            yield return StartGame(1);
            int typed = TypeAtLeast(50, 0);
            h.Key("Enter");
            Assert.AreEqual("クリア", App.ResultTitle);
            Assert.AreEqual(0, h.Sender.Sent.Count);
            StringAssert.Contains(Ranking.OFFLINE, App.ResultEntryText);
            Assert.Greater(typed, 49);
        }

        [UnityTest]
        public IEnumerator デモ再生では登録欄を出さない()
        {
            yield return null;
            App.StartDemo(3, 220, 4);
            Assert.AreEqual(Phase.Result, App.Phase);
            Assert.AreEqual("クリア", App.ResultTitle);
            Assert.AreEqual("", App.ResultEntryText);
            Assert.AreEqual(0, h.Sender.Sent.Count);
        }

        [UnityTest]
        public IEnumerator Tabでボタンを順にフォーカスし_Enterで押せる()
        {
            yield return h.Boot();
            Assert.IsNull(App.FocusedName);
            h.Key("Tab");
            Assert.AreEqual("time-1", App.FocusedName);
            Assert.IsTrue(App.FocusVisible);
            h.Key("Tab"); h.Key("Tab");
            Assert.AreEqual("time-3", App.FocusedName);
            App.SelectMinutes(5);
            h.Key("Enter"); // Web 版と同じく、フォーカスのあるボタンが押される
            Assert.AreEqual(3, App.Minutes);
            h.Key("Tab"); h.Key("Tab"); h.Key("Tab");
            Assert.AreEqual("start-btn", App.FocusedName);
            h.Key("Tab");
            Assert.AreEqual("time-1", App.FocusedName, "最後の次は最初へ戻る");
            App.OnKeyDown(new KeyEvent { Key = "Tab", Shift = true });
            Assert.AreEqual("start-btn", App.FocusedName, "Shift+Tab で逆順");
            h.Key("Enter");
            Assert.AreEqual(Phase.Countdown, App.Phase);
            Assert.IsNull(App.FocusedName, "開始するとフォーカスは外れる（app.js の blur）");
        }

        [UnityTest]
        public IEnumerator プレイ中のEnterはフォーカスに関係なく集計_結果のもう一度はTabとスペースで押せる()
        {
            yield return StartGame(1);
            h.Key("Tab");
            Assert.AreEqual("finish-btn", App.FocusedName);
            h.Key("Tab");
            Assert.AreEqual("quit-btn", App.FocusedName);
            h.Key("Enter"); // プレイ中の Enter は止めて集計（タイトルへ戻るボタンは押されない）
            Assert.AreEqual(Phase.Result, App.Phase);
            Assert.IsNull(App.FocusedName, "隠れたボタンからはフォーカスが外れる");
            h.Key("Tab");
            Assert.IsNull(App.FocusedName, "演出中は表が隠れているのでフォーカスできない");
            h.Advance(7000);
            h.Key("Tab");
            Assert.AreEqual("retry-btn", App.FocusedName);
            h.Key(" ");
            Assert.AreEqual(Phase.Start, App.Phase);
        }

        [UnityTest]
        public IEnumerator hoverで色とカーソルが変わり_画面が変わると戻る()
        {
            yield return h.Boot();
            var b = App.TimeButton(1);
            var normal = b.resolvedStyle.backgroundColor;
            b.SetHover(true);
            yield return null;
            Assert.AreNotEqual(normal, b.resolvedStyle.backgroundColor);
            Assert.IsTrue(PointerCursor.IsPointer);
            h.Key(" ");
            Assert.IsFalse(PointerCursor.IsPointer);
            App.QuitGame();
            yield return null;
            Assert.AreEqual(normal, b.resolvedStyle.backgroundColor);
        }
    }
}
