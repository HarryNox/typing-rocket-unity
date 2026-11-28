# タイピング・ロケット（Unity 版）

Web 版「タイピング・ロケット」（`~/Documents/typing-rocket`）を Unity で作り直したものです。unityroom での公開用に、960×600 の WebGL ビルドを出します。
遊び方・判定・画面は Web 版と同じです（違いは下の「Web 版との違い」）。

- Unity: **6000.3.18f1**（Web Build Support モジュールが必要）
- 画面: UI Toolkit（Web 版の style.css の値をそのまま C# で組んでいる）
- ロケット・発射台・爆発のドット絵: Web 版の Canvas 描画コードを、そのまま動く小さなソフトウェア描画（`PixelCanvas`）へ移植
- ランキング: unityroom 標準のランキング（[unityroom-client-library](https://github.com/naichilab/unityroom-client-library) v0.9.6 を UPM で導入）

## unityroom へのアップロード

### 1. HMAC 認証用キーを入れる（ここ 1 か所だけ）

`Assets/TypingRocket/Game/UnityroomConfig.cs` の `HmacKey` を、unityroom のゲーム編集画面で発行される「HMAC認証用キー」に書き換えます。

```csharp
public const string HmacKey = Placeholder;            // ← 変更前
public const string HmacKey = "xxxxxxxxxxxxxxxxxxxx"; // ← 変更後（unityroom のキーを貼る）
```

仮の値（`PASTE_UNITYROOM_HMAC_KEY_HERE`）のままだとスコアは送らず、クリアしても結果画面に「ランキングに接続できません」と出ます（Web 版でサーバーにつながらないときと同じ表示）。

### 2. unityroom 側のスコアボードを 2 つ作る

unityroom のスコアボードは 1 ゲーム 2 つまでなので、ランキングは **1分と3分だけ** です。2・4・5分も遊べますが、スコアは送りません（結果画面の登録欄に「ランキングは1分・3分のみです」と出ます）。

| ボード番号 | タイトル | 制限時間 | 並び順 |
| --- | --- | --- | --- |
| 1 | 1分 | 1分 | 降順（大きいほど上） |
| 2 | 3分 | 3分 | 降順 |

- 送るスコア = **文字数 + 正タイプ率 × 0.1**（例: 190 文字・95.0% → 190.095）。小数部は 0.1 以下なので、並びは Web 版のランキングと同じ「文字数の多い順 → 同じなら正タイプ率の高い順」になります。
- ボードの表示は **小数点以下 0 桁**（単位「文字」など）にすると、文字数がそのまま表示されます（四捨五入でも切り捨てでも文字数になります）。
- 送るのは Web 版で登録できた記録と同じもの: 打ち上げ成功（クリア: 文字数 ≥ 50 × 分 かつ 正タイプ率 ≥ 95%）で、打鍵数が 1 分あたり 600 以下の記録だけ。書き込みモードは `HighScoreDesc`（自己ベストを更新したときだけ送る）。
- ニックネームの入力と、ランキングの表示（今週・過去・歴代の代わり）は unityroom のページ側の機能に任せます。

### 3. ビルドする

Unity でプロジェクトを開き、メニュー **Tools > Typing Rocket > Build WebGL**（または下のコマンド）。`Build/WebGL/` に出力されます。

```sh
/Applications/Unity/Hub/Editor/6000.3.18f1/Unity.app/Contents/MacOS/Unity -batchmode -quit \
  -projectPath "$PWD" -buildTarget WebGL \
  -executeMethod TypingRocket.EditorTools.ProjectSetup.BuildWebGL -logFile Logs/build-webgl.log
```

設定（`ProjectSetup.PlayerSettingsSetup` で入れている）: 圧縮 **Gzip** + **Decompression Fallback 有効**（サーバーの Content-Encoding 設定に頼らずに展開できる）、解像度 960×600、色空間 Gamma（ブラウザと同じ sRGB のまま合成）。

### 4. アップロードするファイル

`Build/WebGL/Build/` の中の 4 つをアップロードします（`index.html` と `TemplateData/` はローカル確認用なので不要）。

- `WebGL.loader.js`
- `WebGL.data.unityweb`
- `WebGL.framework.js.unityweb`
- `WebGL.wasm.unityweb`

unityroom のゲーム設定では、画面サイズを **960 × 600** にしてください。

## 遊び方と判定

Web 版の README と同じです。要点だけ:

- 起動時にサークルロゴ（フェードイン → 約1秒 → フェードアウト）。クリックか何かのキーで飛ばせる（飛ばしたキーではゲームは始まらない）
- タイトルで制限時間（1〜5分）を選び、スペースキー（または「スペース キーで開始」をクリック）。3, 2, 1 のあとに開始。カウント中の打鍵は数えない
- ひらがなをローマ字で打つ。`shi/si/ci`、`chi/ti`、`tsu/tu`、`fu/hu`、`ji/zi`、`sha/sya`、`cha/tya/cya`、`ん = nn / n' / xn /（子音の前なら）n`、`っ = 子音の重ね / xtu / ltu / xtsu / ltsu / tch` などの表記ゆれに対応。大文字（Shift・CapsLock）も受け付ける
- プレイ中は Enter か「集計する」で集計、Esc か「タイトルへ戻る」でやめる（記録は残らない）
- ボタンはマウスを乗せると色が変わり、カーソルが指の形になる。Tab / Shift+Tab でボタンにフォーカスを移し（青い枠）、タイトル・結果では Enter（結果ではスペースも）で押せる（ブラウザの button と同じ。最後のボタンの次は最初に戻る）
- 文字数 = 正しく打てたキー数、正タイプ率 = 正打鍵 ÷ (正打鍵 + ミス)、クリア = 文字数 ≥ 50 × 分 かつ 正タイプ率 ≥ 95%
- 結果のロケット: 文字数不足 → 発射失敗、80% 未満 → 墜落、80〜95% → 宇宙で爆発、95% 以上 → クリア

キー入力は、WebGL ではブラウザの `keydown` の `e.key`（OS のキー配列で決まった文字）を jslib で直接受け取っています（`Assets/TypingRocket/Plugins/WebGL/TypingRocketKeys.jslib`）。物理キーの位置ではなく打った文字で判定するので、日本語配列（JIS）でも英語配列（US）でも正しく動きます。日本語入力がオンのとき（`isComposing` / `Process`）は Web 版と同じく打鍵を数えず、「日本語入力がオンです。半角英数に切り替えてください。」と出します。

### デバッグ用 URL パラメータ（Web 版と同じ）

| URL | 内容 |
| --- | --- |
| `index.html?demo=nolaunch` | 文字数不足（3分・100文字） |
| `index.html?demo=crash80` | 正タイプ率 80%未満（約70%） |
| `index.html?demo=tilt` | 正タイプ率 80〜95%（約88%） |
| `index.html?demo=clear` | クリア（約98%） |

`&min=3&correct=190&miss=10` で値を指定できます。デモ再生ではスコアを送りません。
`?e2e=1` を付けると、自動テスト用にゲームの状態を `window.__typingRocket` に出します（画面には何も出ません）。

## Web 版との違い

- **ランキング**: Cloudflare Worker のランキングの代わりに unityroom のランキングへ送る（上記）。タイトルの「ランキング」ボタンとランキング画面（今週・過去の記録・歴代）は、unityroom のページに表示されるランキングで代わるので置いていない。ランキングは 1分（ボード1）と 3分（ボード2）だけ（unityroom のボードは 1 ゲーム 2 つまで）。結果画面の登録欄は、1分・3分でクリアなら「◯分ランキングに送信しました」、クリアしていなければ Web 版と同じ「打ち上げに成功すると登録できます」、2・4・5分ならクリアしてもしなくても「ランキングは1分・3分のみです」
- **タイトルで Esc**: タブを閉じる機能と「閉じられません」の案内は外した（Esc は何もしない）
- **画面サイズ**: 960×600 固定。プレイ画面は Web 版だと 600px に収まらずスクロールするので（高さ 764px）、Web 版の配置のまま全体を縮めて（約 0.79 倍）収めている。他の画面は Web 版と同じ大きさ・配置
- **フォント**: Hiragino の代わりに Noto Sans JP、等幅（ui-monospace）の代わりに Noto Sans Mono（どちらも SIL OFL 1.1。ライセンスは `Assets/TypingRocket/Fonts/`）。数字の幅などが少し違う
- **動きを減らす設定（prefers-reduced-motion）**: Unity からは OS の設定を読めないので対応していない（常にアニメーションする）

## テスト

```sh
UNITY=/Applications/Unity/Hub/Editor/6000.3.18f1/Unity.app/Contents/MacOS/Unity
# ロジック（Web 版 tests/*.test.js の移植: 表記ゆれ・判定・軌道・調子・キーボード・課題文・出題順・ランキングの値）
$UNITY -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode -testResults "$PWD/TestResults/editmode.xml"
# 通しプレイ（キーを流して遊ぶ）と各画面のスクリーンショット（Screenshots/unity/ に保存。-nographics を付けない）
$UNITY -batchmode -projectPath "$PWD" -runTests -testPlatform PlayMode -testResults "$PWD/TestResults/playmode.xml"
# WebGL ビルドをヘッドレス Chromium で確認（playwright-core が必要。Screenshots/webgl/ に保存）
python3 -m http.server 8765 --directory Build/WebGL &
NODE_PATH=/path/to/node_modules PLAYWRIGHT_CHROMIUM=/path/to/chrome node Tools/webgl-check.js http://127.0.0.1:8765/ Screenshots/webgl
```

## ファイル構成

- `Assets/TypingRocket/Core/` — ゲームのロジック（Unity に依存しない C#）
  - `Romaji.cs` — かな → ローマ字入力の判定（js/romaji.js）
  - `Sentences.cs` — 課題文 200 文（js/sentences.js から生成）
  - `Order.cs` — 出題順（js/order.js）
  - `Rocket.cs` — 判定・軌道計算・書式（js/rocket.js の前半、app.js の formatRate / formatTime）
  - `PlayStatusLogic.cs` — 調子表示の判定（js/status.js）
  - `KeyboardLayout.cs` — キーボード図の指の割り当て（js/keyboard.js）
  - `RankingScore.cs` — unityroom に送る値と送れる条件（worker/rules.js に合わせる）
  - `JsFormat.cs` — JavaScript の `toFixed` と同じ丸め
- `Assets/TypingRocket/Game/` — 画面と入力
  - `TypingRocketApp.cs` — 画面遷移・タイピング処理（js/app.js、splash.js、title.js、drift.js、status.js）
  - `KeyboardView.cs` — キーボード図と指ガイド
  - `Render/` — ドット絵の描画（js/rocket.js の描画部分、title.js、status.js）
  - `KeyInput.cs` / `Plugins/WebGL/TypingRocketKeys.jslib` — キー入力
  - `RankingService.cs` — unityroom へのスコア送信
  - `UnityroomConfig.cs` — **HMAC 認証用キー**
- `Assets/TypingRocket/Editor/ProjectSetup.cs` — フォントアセット・シーン・Player Settings の作成と WebGL ビルド
- `Assets/TypingRocket/Tests/` — EditMode / PlayMode テスト
- `Assets/TypingRocket/Fonts/` — フォント（ゲームで使う文字だけに絞ったもの）と OFL ライセンス
- `Tools/make_fonts.py` — フォントを絞り直す（文言を変えたら実行し、Tools > Typing Rocket > Setup Project）
- `Tools/webgl-check.js` — WebGL ビルドのヘッドレスブラウザ確認
- `Tools/web-reference.js` — Web 版（のコピー）を同じ乱数・同じ打鍵で開き、比較用のスクリーンショットを撮る
- `Screenshots/` — 確認時のスクリーンショット（`unity/` = PlayMode テスト、`webgl/` = ブラウザ、`web/` = Web 版の同じ状態、`compare/` = 左 Web 版・右 Unity 版。`same-*` は同じ文・同じ打鍵・同じ時刻どうし）

## ライセンス

- フォント: Noto Sans JP / Noto Sans Mono — SIL Open Font License 1.1（`Assets/TypingRocket/Fonts/OFL-*.txt`）
- unityroom-client-library — MIT（UPM で取得）
- サークルロゴ（`Assets/TypingRocket/Resources/Images/softmedia-logo.png`）は Web 版の images/ から流用
