// 各画面を Screenshots/unity/ に PNG で保存する（Web 版の同じ画面と見比べる用。グラフィックス付きの batchmode で動かす）
using System.Collections;
using NUnit.Framework;
using TypingRocket.Game;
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
    }
}
