// 自動テスト用: URL に ?e2e=1 を付けて開いたときだけ、ゲームの状態を window.__typingRocket に出す（画面には何も出さない）
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace TypingRocket.Game
{
    public static class E2EState
    {
        [System.Serializable]
        sealed class State
        {
            public string phase, focus, guide, text, hudTime, hudChars, hudRate, resultTitle, resultChars, resultRate, resultMiss, resultAlt, entry;
            public int minutes, sentenceNo, correct, miss;
            public bool panel, imeWarn;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void TR_PublishState(string json);
#else
        static void TR_PublishState(string json) { }
#endif

        static string last;

        public static void Publish(TypingRocketApp app)
        {
            var s = new State
            {
                phase = app.Phase.ToString(),
                focus = app.FocusVisible ? app.FocusedName : "",
                minutes = app.Minutes,
                guide = app.RomajiGuideRest,
                text = app.CurrentSentence?.Text ?? "",
                sentenceNo = app.SentenceNo,
                correct = app.Correct,
                miss = app.Miss,
                hudTime = app.HudTime,
                hudChars = app.HudChars,
                hudRate = app.HudRate,
                resultTitle = app.ResultTitle,
                resultChars = app.ResultChars,
                resultRate = app.ResultRate,
                resultMiss = app.ResultMiss,
                resultAlt = app.ResultAlt,
                entry = app.ResultEntryText,
                panel = app.ResultPanelVisible,
                imeWarn = app.ImeWarnVisible
            };
            string json = JsonUtility.ToJson(s);
            if (json == last) return;
            last = json;
            TR_PublishState(json);
        }
    }
}
