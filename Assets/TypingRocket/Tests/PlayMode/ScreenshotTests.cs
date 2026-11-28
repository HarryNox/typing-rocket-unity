// 各画面を Screenshots/unity/ に PNG で保存する（Web 版の同じ画面と見比べる用。グラフィックス付きの batchmode で動かす）
using System.Collections;
using NUnit.Framework;
using TypingRocket.Game;
using TypingRocket.Game.Render;
using UnityEngine;
using UnityEngine.TestTools;

namespace TypingRocket.Tests
{
    public class ScreenshotTests
    {
        AppHarness h;

        [SetUp] public void SetUp() => h = new AppHarness();
        [TearDown] public void TearDown() => h.Dispose();

        [UnityTest]
        public IEnumerator 各画面を撮る()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("-nographics では撮れない");
            var app = h.App;
            yield return null;
            app.Pump();
            h.Advance(1200);
            yield return h.Shot("splash");
            h.Advance(3000);
            Assert.AreEqual(Phase.Start, app.Phase);
            yield return h.Shot("title");
            h.Advance(5000);
            yield return h.Shot("title-later");

            app.SelectMinutes(1);
            h.Key(" ");
            h.Advance(100);
            yield return h.Shot("countdown3");
            h.Advance(2950);
            string guide = app.RomajiGuideRest;
            h.Type(guide.Substring(0, 5));
            h.Key("v");
            h.Advance(100);
            yield return h.Shot("play");
            for (int n = 0; n < 6; n++)
            {
                foreach (char c in app.RomajiGuideRest) { h.Key(c.ToString()); h.Advance(120); }
            }
            h.Advance(2000);
            yield return h.Shot("play-aura");
            h.Key("Enter");
            h.Advance(8000);
            yield return h.Shot("result-play");
            app.ClickRetry();

            foreach (var (demo, min, correct, miss) in new[] { ("nolaunch", 3, 100, 3), ("crash80", 3, 200, 86), ("tilt", 3, 200, 27), ("clear", 3, 220, 4) })
            {
                app.StartDemo(min, correct, miss);
                double prev = 0;
                foreach (var t in new[] { 800, 2000, 3000, 4200, 4700, 5400 })
                {
                    h.Advance(t - prev, 16);
                    prev = t;
                    yield return h.Shot($"demo-{demo}-{t}");
                }
                h.Advance(8000);
                yield return h.Shot($"demo-{demo}-final");
                app.ClickRetry();
            }
        }

        // 結果画面の登録欄: 1分（ボード1）・3分（ボード2）は送信、2分はランキング対象外
        [UnityTest]
        public IEnumerator 制限時間ごとのクリアの結果画面を撮る()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("-nographics では撮れない");
            var app = h.App;
            yield return h.Boot();
            foreach (int m in new[] { 1, 3, 2 })
            {
                app.SelectMinutes(m);
                h.Key(" ");
                h.Advance(3000);
                int typed = 0;
                while (typed < 50 * m)
                {
                    string keys = app.RomajiGuideRest;
                    h.Type(keys);
                    typed += keys.Length;
                }
                h.Key("Enter");
                h.Advance(8000);
                Assert.AreEqual("クリア", app.ResultTitle);
                yield return h.Shot($"result-clear-{m}min");
                app.ClickRetry();
            }
            CollectionAssert.AreEqual(new[] { 1, 2 }, h.Sender.Sent.ConvertAll(x => x.board));
        }

        // Web 版と同じ状態どうしで比べる（Tools/web-reference.js と同じ乱数・同じ打鍵・同じ時間）
        [UnityTest]
        public IEnumerator 同じ状態のタイトルとプレイ画面を撮る()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("-nographics では撮れない");
            var app = h.App;
            app.Random = RocketArt.Rng(12345); // Web 側は Math.random を同じ mulberry32(12345) に置き換える
            yield return h.Boot();
            // hover（button:hover の色）
            app.TimeButton(1).SetHover(true);
            yield return h.Shot("same-title-hover");
            app.TimeButton(1).SetHover(false);
            // Tab でフォーカス（:focus-visible の枠）
            h.Key("Tab");
            Assert.AreEqual("time-1", app.FocusedName);
            Assert.IsTrue(app.FocusVisible);
            yield return h.Shot("same-title-focus");
            // 1分を選んで開始。5文字打ってから1回ミス
            app.SelectMinutes(1);
            h.Key(" ");
            Assert.IsFalse(app.FocusVisible, "開始でフォーカスは外れる");
            h.Advance(3000);
            string g = app.RomajiGuideRest;
            h.Type(g.Substring(0, 5));
            h.Key("v");
            h.Advance(50);
            yield return h.Shot("same-play-miss");     // ミス直後（.flash の 50ms 時点、押したキーが赤い）
            h.Advance(250);
            yield return h.Shot("same-play-normal");   // フラッシュとキーの赤が消えた後
        }
    }
}
