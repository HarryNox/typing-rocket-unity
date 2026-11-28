// PlayMode テスト用: 偽の時計でゲームを動かし、キーを流し、画面を PNG に保存する
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TypingRocket.Game;
using UnityEngine;

namespace TypingRocket.Tests
{
    public sealed class FakeSender : IRankingSender
    {
        public bool Available { get; set; } = true;
        public readonly List<(int board, float score)> Sent = new List<(int, float)>();
        public void Send(int board, float score) => Sent.Add((board, score));
    }

    public sealed class AppHarness : IDisposable
    {
        public double Now = 100000;
        public TypingRocketApp App;
        public RenderTexture Rt;
        readonly IRankingSender savedSender;
        public readonly FakeSender Sender = new FakeSender();

        public static string ShotDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "unity"));

        public AppHarness()
        {
            GameClock.Override = () => Now;
            savedSender = Ranking.Sender;
            Ranking.Sender = Sender;
            var go = new GameObject("TypingRocket(Test)");
            App = go.AddComponent<TypingRocketApp>();
            Rt = new RenderTexture(TypingRocketApp.STAGE_W, TypingRocketApp.STAGE_H, 24, RenderTextureFormat.ARGB32);
            Rt.Create();
            App.TargetTexture = Rt;
        }

        public void Dispose()
        {
            if (App != null)
            {
                App.TargetTexture = null;
                UnityEngine.Object.Destroy(App.gameObject);
            }
            if (Rt != null) { Rt.Release(); UnityEngine.Object.Destroy(Rt); }
            GameClock.Override = null;
            Ranking.Sender = savedSender;
        }

        // 時間を進めてタイマーを動かす（ブラウザの clock.runFor のように、細かい刻みで進める）
        public void Advance(double ms, double step = 50)
        {
            double end = Now + ms;
            while (Now < end)
            {
                Now = Math.Min(end, Now + step);
                App.Pump();
            }
        }

        public void Key(string key, bool repeat = false, bool composing = false)
        {
            App.OnKeyDown(new KeyEvent { Key = key, Repeat = repeat, IsComposing = composing });
            App.Pump();
        }

        public void Type(string keys)
        {
            foreach (char c in keys) Key(c.ToString());
        }

        // 起動ロゴを飛ばしてタイトルから始める
        public IEnumerator Boot()
        {
            yield return null; // Start（起動ロゴ）
            App.Pump();
            Key("x");          // 何かのキーでロゴを飛ばす（このキーではゲームは始まらない）
            yield return null;
        }

        public IEnumerator Shot(string name)
        {
            App.Pump();
            yield return null;
            yield return null;
            Directory.CreateDirectory(ShotDir);
            var prev = RenderTexture.active;
            RenderTexture.active = Rt;
            var tex = new Texture2D(Rt.width, Rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Rt.width, Rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(ShotDir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
        }

        // ガイドを表記ゆれ側（si / ti / tu / hu）に置き換える（Web 版 tests/e2e.js の variant と同じ）
        public static string Variant(string guide) => guide
            .Replace("cchi", "tti").Replace("chi", "ti")
            .Replace("sshi", "ssi").Replace("shi", "si")
            .Replace("ttsu", "ttu").Replace("tsu", "tu")
            .Replace("ffu", "hhu").Replace("fu", "hu");
    }
}
