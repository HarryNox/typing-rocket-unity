// キー入力。WebGL ではブラウザの keydown（e.key）をそのまま受け取るので、日本語配列・英語配列のどちらでも
// 打った文字が正しく届く（物理キーの位置ではなく、OS の配列で決まった文字を使う）。IME の変換中も Web 版と同じく判定できる。
// エディタ・スタンドアロンでは Input System の文字入力を使う
using System;
using System.Collections.Generic;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
using AOT;
#else
using UnityEngine.InputSystem;
#endif

namespace TypingRocket.Game
{
    public static class KeyInput
    {
        static readonly Queue<KeyEvent> queue = new Queue<KeyEvent>();

        public static void Drain(Action<KeyEvent> handler)
        {
            while (queue.Count > 0) handler(queue.Dequeue());
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        delegate void KeyCallback(int code, int flags);

        [DllImport("__Internal")] static extern void TR_InstallKeyListener(KeyCallback cb);

        // code: 1文字のキーはその文字コード。負の値は名前付きのキー（jslib と同じ表）
        static readonly Dictionary<int, string> NAMED = new Dictionary<int, string>
        {
            [-1] = "Escape", [-2] = "Enter", [-3] = "Process", [-4] = "Shift", [-5] = "Control", [-6] = "Alt", [-7] = "Meta", [-8] = "Tab", [-100] = "Unidentified"
        };

        [MonoPInvokeCallback(typeof(KeyCallback))]
        static void OnKey(int code, int flags)
        {
            string key = code >= 0 ? char.ConvertFromUtf32(code) : (NAMED.TryGetValue(code, out var n) ? n : "Unidentified");
            queue.Enqueue(new KeyEvent
            {
                Key = key,
                Repeat = (flags & 1) != 0,
                Ctrl = (flags & 2) != 0,
                Meta = (flags & 4) != 0,
                Alt = (flags & 8) != 0,
                IsComposing = (flags & 16) != 0,
                Shift = (flags & 32) != 0
            });
        }

        public static void Install() => TR_InstallKeyListener(OnKey);
        public static void Poll() { }
#else
        static bool installed;
        static readonly List<char> pendingText = new List<char>();

        public static void Install()
        {
            if (installed || Keyboard.current == null) return;
            installed = true;
            Keyboard.current.onTextInput += c => pendingText.Add(c);
        }

        // Update ごとに呼ぶ。名前付きのキーは押した瞬間、文字は届いた文字をそのまま使う
        public static void Poll()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            Install();
            bool shift = kb.shiftKey.isPressed, ctrl = kb.ctrlKey.isPressed, meta = kb.leftMetaKey.isPressed || kb.rightMetaKey.isPressed, alt = kb.altKey.isPressed;
            void Named(UnityEngine.InputSystem.Controls.KeyControl k, string name)
            {
                if (k.wasPressedThisFrame) queue.Enqueue(new KeyEvent { Key = name, Ctrl = ctrl, Meta = meta, Alt = alt, Shift = shift });
            }
            Named(kb.escapeKey, "Escape");
            Named(kb.enterKey, "Enter");
            Named(kb.numpadEnterKey, "Enter");
            Named(kb.spaceKey, " ");
            Named(kb.tabKey, "Tab");
            Named(kb.leftShiftKey, "Shift");
            Named(kb.rightShiftKey, "Shift");
            foreach (char c in pendingText)
            {
                if (c < ' ' || c == ' ' || c == '\u007f') continue; // 制御文字とスペースは上で扱う
                queue.Enqueue(new KeyEvent { Key = c.ToString(), Ctrl = ctrl, Meta = meta, Alt = alt, Shift = shift });
            }
            pendingText.Clear();
        }
#endif
    }
}
