// 時計・タイマー（setTimeout / setInterval 相当）・キーイベント
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TypingRocket.Game
{
    // 経過時間 (ms)。テストでは差し替えて時間を進める
    public static class GameClock
    {
        public static Func<double> Override;
        public static double NowMs => Override != null ? Override() : Time.realtimeSinceStartupAsDouble * 1000;
    }

    // ブラウザの setTimeout / setInterval と同じ使い方をするための簡単なスケジューラ。Update から Pump する
    public sealed class Timers
    {
        sealed class Entry { public int Id; public double Due, Interval; public Action Fn; }
        readonly List<Entry> entries = new List<Entry>();
        int nextId = 1;

        public int SetTimeout(double ms, Action fn) => Add(ms, 0, fn);
        public int SetInterval(double ms, Action fn) => Add(ms, ms, fn);

        int Add(double ms, double interval, Action fn)
        {
            var e = new Entry { Id = nextId++, Due = GameClock.NowMs + Math.Max(0, ms), Interval = interval, Fn = fn };
            entries.Add(e);
            return e.Id;
        }

        public void Clear(int id)
        {
            if (id != 0) entries.RemoveAll(e => e.Id == id);
        }

        // 期限の来たものを期限順に実行する（実行中に増えたものも、期限が来ていれば続けて実行する）
        public void Pump()
        {
            double now = GameClock.NowMs;
            for (int guard = 0; guard < 100000; guard++)
            {
                Entry next = null;
                foreach (var e in entries) if (e.Due <= now && (next == null || e.Due < next.Due)) next = e;
                if (next == null) return;
                if (next.Interval > 0) next.Due += next.Interval;
                else entries.Remove(next);
                next.Fn();
            }
        }
    }

    // ブラウザの KeyboardEvent のうち、ゲームが見る部分
    public struct KeyEvent
    {
        public string Key;        // e.key（"a", "A", " ", "Escape", "Enter", "Process" など）
        public bool Repeat, Ctrl, Meta, Alt, Shift, IsComposing;

        public static KeyEvent Of(string key) => new KeyEvent { Key = key };
    }
}

namespace TypingRocket.Game
{
    // マウスカーソル（WebGL では canvas の CSS cursor を切り替える）
    public static class PointerCursor
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void TR_SetPointerCursor(int on);
#else
        static void TR_SetPointerCursor(int on) { }
#endif
        public static bool IsPointer { get; private set; }

        public static void Set(bool pointer)
        {
            if (IsPointer == pointer) return;
            IsPointer = pointer;
            TR_SetPointerCursor(pointer ? 1 : 0);
        }
    }
}
