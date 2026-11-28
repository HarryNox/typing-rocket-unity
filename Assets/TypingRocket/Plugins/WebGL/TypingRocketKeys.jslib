// ブラウザの keydown をそのまま C# へ渡す（Web 版の document.addEventListener('keydown') と同じ情報）
// e.key は OS のキー配列で決まった文字なので、日本語配列でも英語配列でも打った文字がそのまま届く
mergeInto(LibraryManager.library, {
  TR_InstallKeyListener: function (cb) {
    if (window.__typingRocketKeys) return;
    window.__typingRocketKeys = true;
    var NAMED = { Escape: -1, Enter: -2, Process: -3, Shift: -4, Control: -5, Alt: -6, Meta: -7, Tab: -8 };
    window.addEventListener('keydown', function (e) {
      var k = e.key || '';
      var code;
      if (Object.prototype.hasOwnProperty.call(NAMED, k)) code = NAMED[k];
      else if (k.length === 1) code = k.charCodeAt(0);
      else code = -100;
      var flags = (e.repeat ? 1 : 0) | (e.ctrlKey ? 2 : 0) | (e.metaKey ? 4 : 0) | (e.altKey ? 8 : 0) | (e.isComposing ? 16 : 0) | (e.shiftKey ? 32 : 0);
      // スクロールや、ページ側のショートカットに取られないようにする（Web 版と同じく修飾キー付きは止めない）。
      // Tab はゲームの中のボタンへのフォーカス移動に使う（ブラウザのフォーカスが canvas の外へ出ないように）
      if (!e.ctrlKey && !e.metaKey && !e.altKey && (k.length === 1 || k === 'Enter' || k === 'Tab')) e.preventDefault();
      {{{ makeDynCall('vii', 'cb') }}}(code, flags);
    }, true);
  },

  // 自動テスト用（URL に ?e2e=1 を付けたときだけ呼ばれる）: ゲームの状態を window.__typingRocket に出す
  TR_PublishState: function (json) {
    try { window.__typingRocket = JSON.parse(UTF8ToString(json)); } catch (e) { }
  },

  // ボタンやロゴの上ではマウスカーソルを指の形にする（Web 版の button / .splash { cursor: pointer }）
  TR_SetPointerCursor: function (on) {
    var c = Module['canvas'] || document.querySelector('canvas');
    if (c) c.style.cursor = on ? 'pointer' : '';
  }
});
