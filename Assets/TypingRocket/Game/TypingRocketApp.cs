// 画面遷移・タイピング処理。Web 版 js/app.js（と splash.js / title.js / drift.js / status.js の描画部分）の移植
// 画面は 960×600 固定。中身が 600px を超える画面（プレイ画面）は、Web 版の配置のまま全体を縮めて収める
using System;
using System.Collections.Generic;
using System.Linq;
using TypingRocket.Core;
using TypingRocket.Game.Render;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using static TypingRocket.Game.Ui;

namespace TypingRocket.Game
{
    public enum Phase { Splash, Start, Countdown, Play, Result }

    public sealed class TypingRocketApp : MonoBehaviour
    {
        public const int STAGE_W = 960, STAGE_H = 600;

        // デバッグ用: ?demo=<名前> で結果演出だけを再生する（Web 版と同じ）
        static readonly Dictionary<string, (int min, int correct, int miss)> DEMOS = new Dictionary<string, (int, int, int)>
        {
            ["nolaunch"] = (3, 100, 3),  // 文字数不足
            ["crash80"] = (3, 200, 86),  // 正タイプ率 約70%
            ["tilt"] = (3, 200, 27),     // 正タイプ率 約88%
            ["clear"] = (3, 220, 4)      // 正タイプ率 約98%
        };

        public static TypingRocketApp Instance { get; private set; }

        // ---------- 状態（app.js の state） ----------
        public int Minutes { get; private set; } = 3;
        public int Correct { get; private set; }
        public int Miss { get; private set; }
        public Phase Phase { get; private set; } = Phase.Start;
        public RomajiMatcher Matcher { get; private set; }
        public int SentenceNo { get; private set; }
        public Sentence CurrentSentence { get; private set; }
        double endAt;
        int timer, countdownTimer;
        List<Sentence> order = new List<Sentence>();
        public Func<double> Random = Order.DefaultRandom;

        public readonly Timers Timers = new Timers();

        // ---------- UI ----------
        UIDocument doc;
        PanelSettings panelSettings;
        VisualElement stage, main, header, screenStart, screenPlay, screenResult;
        readonly Dictionary<int, Btn> timeButtons = new Dictionary<int, Btn>();
        Label goalChars;
        Label hudTime, hudChars, hudRate;
        VisualElement hud, playActions, sentenceBox, countdownBox;
        Label countdownLabel, sText, sKana, sRomaji, imeWarn;
        KeyboardView keyboard;
        int missTimer;
        VisualElement resultPanel, resultEntry, skyFrame, skyFlash;
        Label rTitle, rDetail, rChars, rTarget, rRate, rMiss, rAlt;
        readonly List<Label> skyLines = new List<Label>();
        Btn retryBtn, startBtn, finishBtn, quitBtn;
        VisualElement splash;
        Image splashLogo;

        // 描画面
        PixelCanvas skyCanvas, titleCanvas, statusCanvas;
        Texture2D skyTex, titleTex, statusTex, driftTex;
        Color32[] skyScratch, titleScratch, statusScratch, driftScratch;
        Image titleImage, statusImage;
        VisualElement driftLayer;

        public bool ResultPanelVisible => resultPanel != null && resultPanel.style.visibility == Visibility.Visible;
        public string HudTime => hudTime.text;
        public string HudChars => hudChars.text;
        public string HudRate => hudRate.text;
        public string ResultTitle => rTitle.text;
        public string ResultDetail => rDetail.text;
        public string ResultChars => rChars.text;
        public string ResultTarget => rTarget.text;
        public string ResultRate => rRate.text;
        public string ResultMiss => rMiss.text;
        public string ResultAlt => rAlt.text;
        public string ResultEntryText => resultEntry.childCount > 0 ? ((Label)resultEntry[0]).text : "";
        public string GoalChars => goalChars.text;
        public string RomajiGuideRest => Matcher != null ? Matcher.Guide().Rest : "";
        public string SentenceText => sText.text;
        public bool CountdownVisible => countdownBox.style.display == DisplayStyle.Flex;
        public string CountdownText => countdownLabel.text;
        public bool ImeWarnVisible => imeWarn.style.display == DisplayStyle.Flex;
        public string StatusShown => statusTrack?.Shown ?? PlayStatusLogic.Neutral;
        public bool StatusVisible => statusImage.style.visibility != Visibility.Hidden;
        public KeyboardView Keyboard => keyboard;
        public bool SplashVisible => splash.style.display == DisplayStyle.Flex;
        public RenderTexture TargetTexture { get => panelSettings.targetTexture; set => panelSettings.targetTexture = value; }
        public float MainScale { get; private set; } = 1;
        public string FocusedName => focused?.name;
        public bool FocusVisible => focused != null && focusVisible;
        public Btn TimeButton(int min) => timeButtons[min];

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
            BuildUi();
            KeyInput.Install();
        }

        void Start()
        {
            // デバッグ用URLパラメータ（WebGL のみ）
            var p = ParseQuery(Application.absoluteURL);
            e2e = p.ContainsKey("e2e");
            if (p.TryGetValue("demo", out var name) && DEMOS.TryGetValue(name, out var demo))
            {
                int Num(string key, int def) => p.TryGetValue(key, out var v) && int.TryParse(v, out var n) ? n : def;
                int min = Num("min", demo.min);
                StartDemo(min, Num("correct", demo.correct), Num("miss", demo.miss));
            }
            else
            {
                // タイトルを裏で用意しておき、ロゴが消えたらそのまま操作できるようにする
                SetPhase(Phase.Splash);
                Show(screenStart);
                StartSplash();
            }
        }

        public void StartDemo(int min, int correct, int miss)
        {
            SelectMinutes(min);
            HideSplash();
            SetPhase(Phase.Result);
            ShowResult(correct, miss, min, true);
        }

        static Dictionary<string, string> ParseQuery(string url)
        {
            var d = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(url)) return d;
            int q = url.IndexOf('?');
            if (q < 0) return d;
            string query = url.Substring(q + 1);
            int hash = query.IndexOf('#');
            if (hash >= 0) query = query.Substring(0, hash);
            foreach (var part in query.Split('&'))
            {
                if (part.Length == 0) continue;
                int eq = part.IndexOf('=');
                string k = Uri.UnescapeDataString(eq < 0 ? part : part.Substring(0, eq));
                string v = eq < 0 ? "" : Uri.UnescapeDataString(part.Substring(eq + 1).Replace('+', ' '));
                if (!d.ContainsKey(k)) d[k] = v;
            }
            return d;
        }

        void Update()
        {
            KeyInput.Poll();
            KeyInput.Drain(OnKeyDown);
            Pump();
            if (e2e) E2EState.Publish(this);
        }

        bool e2e;

        // タイマーと毎フレームの描画を進める（テストからも呼ぶ）
        public void Pump()
        {
            Timers.Pump();
            double now = GameClock.NowMs;
            UpdateSplash(now);
            UpdateDrift(now);
            UpdateStatus(now);
            UpdateFlash(now);
            UpdateResultAnimation(now);
            UpdateFocusRing();
        }

        // ---------- UI の組み立て ----------
        void BuildUi()
        {
            var jp = Resources.Load<FontAsset>("Fonts/NotoSansJP-Regular SDF");
            var mono = Resources.Load<FontAsset>("Fonts/NotoSansMono-Regular SDF");
            Fonts = new FontDefinitions { Sans = new StyleFontDefinition(FontDefinition.FromSDFFont(jp)), Mono = new StyleFontDefinition(FontDefinition.FromSDFFont(mono)) };

            panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            panelSettings.name = "TypingRocketPanel";
            panelSettings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("UI/TypingRocketTheme");
            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panelSettings.referenceResolution = new Vector2Int(STAGE_W, STAGE_H);
            panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panelSettings.match = 0.5f;
            panelSettings.clearColor = true;
            panelSettings.colorClearValue = C("#f3f1ea");
            doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = panelSettings;

            var root = doc.rootVisualElement;
            root.style.backgroundColor = C("#f3f1ea");
            root.style.justifyContent = Justify.Center;
            root.style.alignItems = Align.Center;

            stage = Div("stage");
            stage.style.width = STAGE_W;
            stage.style.height = STAGE_H;
            stage.style.backgroundColor = C("#f3f1ea");
            stage.style.overflow = Overflow.Hidden;
            stage.style.unityFontDefinition = Fonts.Sans;
            stage.style.color = C("#222");
            root.Add(stage);

            // 開始画面の背景で漂う小さなロケット（UIの後ろ）
            driftLayer = Div("title-drift");
            driftLayer.style.position = Position.Absolute;
            driftLayer.style.left = driftLayer.style.top = 0;
            driftLayer.style.width = STAGE_W;
            driftLayer.style.height = STAGE_H;
            stage.Add(driftLayer);

            main = Div("main");
            main.style.position = Position.Absolute;
            main.style.left = (STAGE_W - 880) / 2f;
            main.style.width = 880;
            main.style.transformOrigin = new TransformOrigin(Length.Percent(50), 0);
            main.RegisterCallback<GeometryChangedEvent>(_ => FitMain());
            stage.Add(main);

            header = Div("header");
            BorderBottom(header, 2, C("#222"));
            var h1 = Line("タイピング・ロケット", 30.4f, 39.52f, bold: true);
            var hp = Line("ローマ字入力の練習。時間内に打った量と正確さでロケットの飛び方が決まります。", 16, 25.6f, "#666");
            Margin(hp, 6, 0, 12, 0);
            header.Add(h1);
            header.Add(hp);
            main.Add(header);

            BuildStart();
            BuildPlay();
            BuildResult();
            BuildFocusRing();
            BuildSplash();
            Btn.PointerFocused = b => SetFocus(b, false);
        }

        void BuildStart()
        {
            screenStart = Div("start");
            var layout = Div("start-layout", FlexDirection.Row);
            layout.style.alignItems = Align.FlexEnd;
            var startMain = Div("start-main");
            startMain.style.flexGrow = 1;
            startMain.style.flexShrink = 1;

            var settings = Div("settings");
            VisualElement Row(string dt, float dtTop, VisualElement dd, float rowTop)
            {
                var row = Div(null, FlexDirection.Row);
                row.style.marginTop = rowTop;
                row.style.alignItems = Align.FlexStart;
                var dtl = Line(dt, 16, 25.6f, "#666");
                dtl.style.width = 134.4f; // grid-template-columns: 7em（.settings は 1.2rem）
                dtl.style.marginRight = 16;
                dtl.style.marginTop = dtTop; // baseline 揃え
                row.Add(dtl);
                row.Add(dd);
                return row;
            }
            var tb = Div("time-buttons", FlexDirection.Row);
            for (int m = 1; m <= 5; m++)
            {
                int min = m;
                var b = new Btn(C("#fff"), C("#e6e3da"), () => { if (Phase == Phase.Start) SelectMinutes(min); });
                b.name = $"time-{m}";
                Border(b, 1, C("#222"));
                Padding(b, 10, 24, 10, 24);
                if (m > 1) b.style.marginLeft = -1;
                b.Add(Line($"{m}分", 19.2f, 30.72f));
                timeButtons[m] = b;
                tb.Add(b);
            }
            settings.Add(Row("制限時間", 15, tb, 0));
            goalChars = Line("", 19.2f, 30.72f);
            settings.Add(Row("クリア条件", 4, goalChars, 22));
            var input = Para("表示されたひらがなをローマ字で打つ。半角英数モードで。", 19.2f, 30.72f);
            input.style.width = 465.6f;
            settings.Add(Row("入力", 4, input, 22));
            startMain.Add(settings);
            layout.Add(startMain);

            // 右の列。飾り（Web 版の「ランキング」ボタンは unityroom のランキングに置き換えたので置かない）
            var side = Div("start-side");
            side.style.width = 200;
            side.style.marginLeft = 32;
            titleCanvas = new PixelCanvas(198, 218); // CSS 200×220（box-sizing: border-box で枠 1px を含む）
            titleTex = NewTex(198, 218, FilterMode.Point);
            titleScratch = new Color32[198 * 218];
            titleImage = new Image { image = titleTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            titleImage.style.width = 200;
            titleImage.style.height = 220;
            Border(titleImage, 1, C("#222"));
            side.Add(titleImage);
            layout.Add(side);
            screenStart.Add(layout);

            var hint = startBtn = new Btn(new Color(0, 0, 0, 0), C("#e6e3da"), StartCountdown) { name = "start-btn" };
            hint.style.marginTop = 36;
            hint.style.height = 79.28f;
            Border(hint, 0, C("#222"), 2);
            hint.Add(new DashedBorder(C("#222")));
            hint.Add(Kbd("スペース", 17.68f));
            hint.Add(Line(" キーで開始", 20.8f, 33.28f, "#444"));
            screenStart.Add(hint);
            main.Add(screenStart);
            SelectMinutes(3);
        }

        void BuildPlay()
        {
            screenPlay = Div("play");
            var top = Div("play-top", FlexDirection.Row);
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.alignItems = Align.FlexStart;
            top.style.paddingBottom = 12;
            top.style.marginBottom = 20;
            BorderBottom(top, 1, C("#bbb"));

            hud = Div("hud", FlexDirection.Row);
            hud.style.alignSelf = Align.FlexStart;
            Label HudItem(string dt, bool first)
            {
                var d = Div();
                if (!first) d.style.marginLeft = 44;
                d.Add(Line(dt, 16, 25.6f, "#666"));
                var dd = Line("", 36.8f, 47.84f);
                d.Add(dd);
                hud.Add(d);
                return dd;
            }
            hudTime = HudItem("残り", true);
            hudChars = HudItem("文字数", false);
            hudRate = HudItem("正タイプ率", false);
            top.Add(hud);

            playActions = Div("play-actions");
            playActions.style.alignItems = Align.Stretch;
            Btn ActionBtn(string text, string kbd, string color, Action fn)
            {
                var b = new Btn(C("#fff"), C("#e6e3da"), fn);
                Border(b, 1, C("#222"), 2);
                Padding(b, 8, 14, 8, 14);
                b.Add(Line(text + " ", 16, 25.6f, color));
                b.Add(Kbd(kbd, 13.6f));
                return b;
            }
            var finish = finishBtn = ActionBtn("集計する", "Enter", "#222", FinishGame);
            finish.name = "finish-btn";
            var quit = quitBtn = ActionBtn("タイトルへ戻る", "Esc", "#444", QuitGame);
            quit.name = "quit-btn";
            quit.style.marginTop = 8;
            playActions.Add(finish);
            playActions.Add(quit);

            // 調子の表示（飾り）。ボタン列のすぐ左に重ねて置く
            statusCanvas = new PixelCanvas(StatusArt.W, StatusArt.H);
            statusTex = NewTex(StatusArt.W, StatusArt.H, FilterMode.Point);
            statusScratch = new Color32[StatusArt.W * StatusArt.H];
            statusImage = new Image { image = statusTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore, name = "play-status" };
            statusImage.style.position = Position.Absolute;
            statusImage.style.width = StatusArt.W;
            statusImage.style.height = StatusArt.H;
            statusImage.style.right = Length.Percent(100);
            statusImage.style.marginRight = 8;
            statusImage.style.top = Length.Percent(50);
            statusImage.style.translate = new Translate(0, Length.Percent(-50));
            playActions.Add(statusImage);
            top.Add(playActions);
            screenPlay.Add(top);

            sentenceBox = Div("sentence");
            sentenceBox.style.backgroundColor = C("#fff");
            Border(sentenceBox, 1, C("#bbb"));
            Padding(sentenceBox, 24, 32, 24, 32);
            sText = Para("", 41.6f, 58.24f);
            sKana = Para("", 25.6f, 40.96f, "#444");
            sKana.style.marginTop = 12;
            sRomaji = Para("", 30.4f, 48.64f, mono: true);
            sRomaji.style.marginTop = 12;
            sentenceBox.Add(sText);
            sentenceBox.Add(sKana);
            sentenceBox.Add(sRomaji);
            countdownBox = Div("countdown");
            countdownBox.style.position = Position.Absolute;
            countdownBox.style.left = countdownBox.style.top = countdownBox.style.right = countdownBox.style.bottom = 0;
            countdownBox.style.backgroundColor = C("#fff");
            countdownBox.style.justifyContent = Justify.Center;
            countdownBox.style.alignItems = Align.Center;
            countdownLabel = Line("", 112, 112);
            countdownLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            countdownBox.Add(countdownLabel);
            countdownBox.style.display = DisplayStyle.None;
            sentenceBox.Add(countdownBox);
            screenPlay.Add(sentenceBox);

            imeWarn = Para("日本語入力がオンです。半角英数に切り替えてください。", 19.8f, 31.68f, "#b0432c");
            Margin(imeWarn, 19.8f, 0, 19.8f, 0);
            imeWarn.style.display = DisplayStyle.None;
            screenPlay.Add(imeWarn);

            var kb = Div("kb");
            kb.style.marginTop = 16;
            keyboard = new KeyboardView(Fonts);
            kb.Add(keyboard);
            screenPlay.Add(kb);
            main.Add(screenPlay);
        }

        void BuildResult()
        {
            screenResult = Div("result", FlexDirection.Row);
            screenResult.style.justifyContent = Justify.Center;
            screenResult.style.alignItems = Align.Center;

            // canvas: width = min(100%, 440px, (100vh - 200px) * 480 / 520)。枠 1px を含む
            const float frameW = (STAGE_H - 200) * 480f / 520f;
            float innerW = frameW - 2, innerH = innerW * 520f / 480f;
            skyFrame = Div("sky");
            skyFrame.style.width = frameW;
            skyFrame.style.height = innerH + 2;
            Border(skyFrame, 1, C("#222"));
            skyCanvas = new PixelCanvas(480, 520);
            skyTex = NewTex(480, 520, FilterMode.Bilinear);
            skyScratch = new Color32[480 * 520];
            var skyImg = new Image { image = skyTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            skyImg.style.width = innerW;
            skyImg.style.height = innerH;
            skyFrame.Add(skyImg);
            float k = innerW / 480f;
            for (int i = 0; i < 2; i++)
            {
                // ctx.font = '16px ui-monospace'; fillText(line, 14, 28 + 22 * i)（y は文字のベースライン）
                var l = Line("", 16 * k, 20 * k, "#222", mono: true);
                l.style.position = Position.Absolute;
                l.style.left = 14 * k;
                l.style.top = (28 + 22 * i - 15.5f) * k;
                skyLines.Add(l);
                skyFrame.Add(l);
            }
            skyFlash = Div("sky-flash");
            skyFlash.style.position = Position.Absolute;
            skyFlash.style.left = skyFlash.style.top = 0;
            skyFlash.style.width = innerW;
            skyFlash.style.height = innerH;
            skyFlash.style.backgroundColor = Color.white;
            skyFlash.style.opacity = 0;
            skyFrame.Add(skyFlash);
            screenResult.Add(skyFrame);

            resultPanel = Div("result-panel");
            resultPanel.style.width = 380;
            resultPanel.style.marginLeft = 40;
            rTitle = Line("", 32, 41.6f, bold: true);
            rDetail = Para("", 17.6f, 28.16f);
            rDetail.style.marginTop = 6;
            resultPanel.Add(rTitle);
            resultPanel.Add(rDetail);

            var table = Div("table");
            table.style.marginTop = 20;
            Label Td(VisualElement row, float w, float fs, string color)
            {
                var cell = Div();
                cell.style.width = w;
                cell.style.justifyContent = Justify.Center;
                var l = Line("", fs, fs * 1.6f, color);
                cell.Add(l);
                row.Add(cell);
                return l;
            }
            Label[] TableRow(string th, bool colspan)
            {
                var row = Div(null, FlexDirection.Row);
                row.style.height = 53;
                BorderBottom(row, 1, C("#ddd"));
                row.style.alignItems = Align.Stretch;
                var thl = Td(row, 123.5f, 16, "#666");
                thl.text = th;
                if (colspan) return new[] { Td(row, 256.5f, 20, "#222") };
                return new[] { Td(row, 113.3f, 20, "#222"), Td(row, 143.1f, 14.4f, "#888") };
            }
            var r1 = TableRow("文字数", false); rChars = r1[0]; rTarget = r1[1];
            var r2 = TableRow("正タイプ率", false); rRate = r2[0]; r2[1].text = "目標 95% 以上";
            var r3 = TableRow("ミス", false); rMiss = r3[0];
            var r4 = TableRow("最高到達高度", true); rAlt = r4[0];
            foreach (var r in new[] { r1[0].parent.parent, r2[0].parent.parent, r3[0].parent.parent, r4[0].parent.parent }) table.Add(r);
            resultPanel.Add(table);

            resultEntry = Div("r-entry");
            resultEntry.style.marginTop = 18;
            resultPanel.Add(resultEntry);

            retryBtn = new Btn(C("#222"), C("#444"), Retry) { name = "retry-btn" };
            retryBtn.style.alignSelf = Align.FlexStart;
            Border(retryBtn, 1, C("#222"), 2);
            Padding(retryBtn, 12, 48, 12, 48);
            retryBtn.style.marginTop = 20; // .r-entry + button.primary（登録欄が空でも要素はあるので常に 20px）
            retryBtn.Add(Line("もう一度", 18.4f, 29.44f, "#f3f1ea"));
            resultPanel.Add(retryBtn);
            screenResult.Add(resultPanel);
            main.Add(screenResult);
        }

        void BuildSplash()
        {
            splash = Div("splash");
            splash.style.position = Position.Absolute;
            splash.style.left = splash.style.top = 0;
            splash.style.width = STAGE_W;
            splash.style.height = STAGE_H;
            splash.style.backgroundColor = C("#231f20");
            splash.style.justifyContent = Justify.Center;
            splash.style.alignItems = Align.Center;
            splash.pickingMode = PickingMode.Position;
            var tex = Resources.Load<Texture2D>("Images/softmedia-logo");
            splashLogo = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            float w = Mathf.Min(STAGE_W * 0.9f, 760);
            splashLogo.style.width = w;
            splashLogo.style.height = tex != null ? w * tex.height / tex.width : w * 0.75f;
            splashLogo.style.opacity = 0;
            splash.Add(splashLogo);
            splash.RegisterCallback<PointerDownEvent>(_ => FinishSplash());
            // .splash { cursor: pointer }
            splash.RegisterCallback<PointerEnterEvent>(_ => { if (splashActive) PointerCursor.Set(true); });
            splash.RegisterCallback<PointerLeaveEvent>(_ => PointerCursor.Set(false));
            splash.style.display = DisplayStyle.None;
            stage.Add(splash);
        }

        static Texture2D NewTex(int w, int h, FilterMode filter)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = filter, wrapMode = TextureWrapMode.Clamp };
            return t;
        }

        // 中身の高さで縦の位置を決める（CSS: body の縦中央寄せ。収まらなければ上から並べる）。
        // 下の余白を除いても 600px に収まらない画面（プレイ画面）は、余白ごと全体を縮めて収める
        void FitMain()
        {
            float h = main.layout.height;
            if (float.IsNaN(h) || h <= 0) return;
            float padBottom = main.resolvedStyle.paddingBottom;
            float scale = 1, top;
            if (h <= STAGE_H) top = (STAGE_H - h) / 2;
            else if (h - padBottom <= STAGE_H) top = 0;
            else { scale = STAGE_H / h; top = 0; }
            if (Mathf.Abs(scale - MainScale) > 1e-4f)
            {
                MainScale = scale;
                main.style.scale = new Scale(new Vector2(scale, scale));
            }
            // 端数の位置は画素への丸めで高さが 1px 変わり、それでまた位置が変わる…と繰り返すので、1px 以下の差は動かさない
            top = Mathf.Round(top);
            bool unset = main.style.top.keyword != StyleKeyword.Undefined;
            if (unset || Mathf.Abs(main.style.top.value.value - top) > 1 || (top == 0 && main.style.top.value.value != 0)) main.style.top = top;
        }

        // ---------- 画面の切り替え（app.js の show） ----------
        void Show(VisualElement screen)
        {
            foreach (var s in new[] { screenStart, screenPlay, screenResult }) s.style.display = s == screen ? DisplayStyle.Flex : DisplayStyle.None;
            bool play = screen == screenPlay;
            // body[data-screen="play"] main { padding-top/bottom: 16px }, header { margin-bottom: 20px }
            Padding(main, play ? 16 : 32, 16, play ? 16 : 32, 16);
            header.style.marginBottom = play ? 20 : 28;
            if (screen == screenStart) StartTitleScene(); else StopTitleScene();
            // 見えなくなったボタンの hover とフォーカスを外す（ブラウザでは隠れた要素からフォーカスが外れる）
            foreach (var b in AllButtons()) b.ClearHover();
            if (focused != null && !FocusOrder().Contains(focused)) SetFocus(null, false);
            if (screen != screenPlay) StopStatus(); // 集計・タイトルへ戻ると必ず止める
        }

        void SetPhase(Phase p) => Phase = p;

        // ---------- キーボードのフォーカス（ブラウザの button と同じ） ----------
        Btn focused;
        bool focusVisible;
        VisualElement focusRing, focusRingInner;

        IEnumerable<Btn> AllButtons() => timeButtons.Values.Concat(new[] { startBtn, finishBtn, quitBtn, retryBtn });

        // 今の画面で Tab で回るボタン（DOM の順）。結果の表は演出が終わるまで visibility: hidden なので入らない
        List<Btn> FocusOrder()
        {
            if (screenStart.style.display == DisplayStyle.Flex) return timeButtons.OrderBy(kv => kv.Key).Select(kv => kv.Value).Append(startBtn).ToList();
            if (screenPlay.style.display == DisplayStyle.Flex) return new List<Btn> { finishBtn, quitBtn };
            if (screenResult.style.display == DisplayStyle.Flex && ResultPanelVisible) return new List<Btn> { retryBtn };
            return new List<Btn>();
        }

        void MoveFocus(int dir)
        {
            var order = FocusOrder();
            if (order.Count == 0) return;
            int i = focused != null ? order.IndexOf(focused) : -1;
            // ページの外（ブラウザの UI）へは出さず、最後の次は最初へ戻す
            i = i < 0 ? (dir > 0 ? 0 : order.Count - 1) : ((i + dir) % order.Count + order.Count) % order.Count;
            SetFocus(order[i], true);
        }

        // visible: キーボードで移したとき（:focus-visible）だけ枠を出す。マウスで押したときは出さない
        void SetFocus(Btn b, bool visible)
        {
            focused = b;
            focusVisible = b != null && visible;
            UpdateFocusRing();
        }

        // Chrome の既定のフォーカスの枠: ボタンの外形に重ねて 2px の #005fcc、その外側に 1px の白。ほかの要素より手前に描く
        void BuildFocusRing()
        {
            focusRing = Div("focus-ring");
            focusRing.style.position = Position.Absolute;
            Border(focusRing, 1, Color.white, 4);
            focusRingInner = Div();
            focusRingInner.style.flexGrow = 1;
            Border(focusRingInner, 2, C("#005fcc"), 3);
            focusRing.Add(focusRingInner);
            focusRing.style.display = DisplayStyle.None;
            stage.Add(focusRing);
        }

        void UpdateFocusRing()
        {
            if (focusRing == null) return;
            if (focused == null || !focusVisible || float.IsNaN(focused.worldBound.width) || focused.worldBound.width <= 0)
            {
                focusRing.style.display = DisplayStyle.None;
                return;
            }
            var r = stage.WorldToLocal(focused.worldBound);
            focusRing.style.display = DisplayStyle.Flex;
            focusRing.style.left = r.xMin - 1;
            focusRing.style.top = r.yMin - 1;
            focusRing.style.width = r.width + 2;
            focusRing.style.height = r.height + 2;
        }

        // ---------- 開始画面 ----------
        public void SelectMinutes(int min)
        {
            Minutes = min;
            foreach (var kv in timeButtons)
            {
                bool sel = kv.Key == min;
                // .time-buttons button.selected は :hover より強いので、選択中は hover でも色が変わらない
                kv.Value.SetColors(sel ? C("#222") : C("#fff"), sel ? C("#222") : C("#e6e3da"));
                ((Label)kv.Value[0]).style.color = sel ? C("#f3f1ea") : C("#222");
            }
            goalChars.text = $"<b>{Rocket.TargetChars(min)}</b> 文字以上、正タイプ率 <b>95%</b> 以上";
        }

        // 開始画面の飾り: 発射台で待機するロケット。標識灯を 0.9 秒ごとに点滅
        bool lampOn = true;
        int lampTimer;
        bool titleRunning;

        void StartTitleScene()
        {
            StopTitleScene();
            titleRunning = true;
            lampOn = true;
            DrawTitle();
            StartDrift();
            lampTimer = Timers.SetInterval(900, () => { lampOn = !lampOn; DrawTitle(); });
        }

        void StopTitleScene()
        {
            Timers.Clear(lampTimer);
            lampTimer = 0;
            StopDrift();
            titleRunning = false;
        }

        public bool TitleRunning => titleRunning;

        void DrawTitle()
        {
            TitleArt.Draw(titleCanvas, lampOn);
            titleCanvas.Upload(titleTex, titleScratch);
        }

        // ---------- 背景で漂うロケット（drift.js） ----------
        sealed class Ship
        {
            public double x, y, dir, speed, wobble, phase, period;
            public Image el;
        }
        readonly List<Ship> ships = new List<Ship>();
        double driftT, driftLast;
        bool driftRunning;
        PixelCanvas driftRocket;

        void StartDrift()
        {
            StopDrift();
            if (ships.Count == 0)
            {
                // drift.js の makeShips（固定シードの擬似乱数）
                uint s = 7;
                double Rand() { s = unchecked(s * 1664525u + 1013904223u); return s / 4294967296.0; }
                int n = Math.Max(4, Math.Min(9, (int)RocketArt.JsRound(STAGE_W * STAGE_H / 130000.0)));
                driftTex = NewTex(RocketArt.COLS, RocketArt.ROWS + RocketArt.FLAME_ROWS, FilterMode.Point);
                driftScratch = new Color32[driftTex.width * driftTex.height];
                for (int i = 0; i < n; i++)
                {
                    var sh = new Ship
                    {
                        x = Rand() * STAGE_W,
                        y = Rand() * STAGE_H,
                        dir = -90 + (Rand() - 0.5) * 100,
                        speed = 10 + Rand() * 12,
                        wobble = 6 + Rand() * 8,
                        phase = Rand() * Math.PI * 2,
                        period = 6 + Rand() * 6
                    };
                    // drawRocket の画像（12×32 ドット）を 1ドット 2px（0.5倍）で、機体の底を中心に回す
                    sh.el = new Image { image = driftTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
                    sh.el.style.position = Position.Absolute;
                    sh.el.style.width = RocketArt.COLS * RocketArt.DOT * 0.5f;
                    sh.el.style.height = (RocketArt.ROWS + RocketArt.FLAME_ROWS) * RocketArt.DOT * 0.5f;
                    sh.el.style.transformOrigin = new TransformOrigin(RocketArt.COLS * RocketArt.DOT * 0.25f, RocketArt.ROWS * RocketArt.DOT * 0.5f);
                    sh.el.style.opacity = 0.2f;
                    ships.Add(sh);
                    driftLayer.Add(sh.el);
                }
            }
            driftLayer.style.display = DisplayStyle.Flex;
            driftRunning = true;
            driftLast = 0;
            DrawDrift();
        }

        void StopDrift()
        {
            driftRunning = false;
            driftLayer.style.display = DisplayStyle.None;
        }

        double Heading(Ship s) => s.dir + s.wobble * Math.Sin(driftT * 2 * Math.PI / s.period + s.phase);

        void UpdateDrift(double now)
        {
            if (!driftRunning) return;
            double dt = driftLast > 0 ? Math.Min(0.1, (now - driftLast) / 1000) : 0;
            driftLast = now;
            driftT += dt;
            const double MARGIN = 60;
            foreach (var s in ships)
            {
                double a = Heading(s) * Math.PI / 180;
                s.x += Math.Cos(a) * s.speed * dt;
                s.y += Math.Sin(a) * s.speed * dt;
                if (s.y < -MARGIN) s.y = STAGE_H + MARGIN;
                else if (s.y > STAGE_H + MARGIN) s.y = -MARGIN;
                if (s.x < -MARGIN) s.x = STAGE_W + MARGIN;
                else if (s.x > STAGE_W + MARGIN) s.x = -MARGIN;
            }
            DrawDrift();
        }

        void DrawDrift()
        {
            driftRocket = RocketArt.RocketImage(0.35, driftT, false);
            driftRocket.Upload(driftTex, driftScratch);
            foreach (var s in ships)
            {
                s.el.style.left = (float)(s.x - RocketArt.COLS * RocketArt.DOT * 0.25);
                s.el.style.top = (float)(s.y - RocketArt.ROWS * RocketArt.DOT * 0.5);
                s.el.style.rotate = new Rotate((float)(Heading(s) + 90));
            }
        }

        // ---------- 起動時のサークルロゴ（splash.js） ----------
        const double FADE_IN = 800, HOLD = 1000, FADE_OUT = 900;
        double splashStart = -1;
        bool splashActive;

        void StartSplash()
        {
            splash.style.display = DisplayStyle.Flex;
            splash.style.opacity = 1;
            splashLogo.style.opacity = 0;
            splashActive = true;
            splashStart = GameClock.NowMs;
        }

        void UpdateSplash(double now)
        {
            if (!splashActive) return;
            double e = now - splashStart;
            if (e < FADE_IN)
            {
                // .splash.in img { opacity: 1; transition: opacity 0.8s ease-out }
                splashLogo.style.opacity = EaseOut((float)(e / 800));
            }
            else if (e < FADE_IN + HOLD)
            {
                splashLogo.style.opacity = 1;
            }
            else if (e < FADE_IN + HOLD + FADE_OUT)
            {
                // .splash.out img { transition: opacity 0.5s ease-in }、.splash.out { transition: opacity 0.4s ease-in 0.5s }
                double u = e - FADE_IN - HOLD;
                splashLogo.style.opacity = 1 - EaseIn((float)Math.Min(1, u / 500));
                splash.style.opacity = 1 - EaseIn((float)Math.Max(0, Math.Min(1, (u - 500) / 400)));
            }
            else FinishSplash();
        }

        void FinishSplash()
        {
            if (!splashActive) return;
            HideSplash();
            SetPhase(Phase.Start);
        }

        void HideSplash()
        {
            splashActive = false;
            splash.style.display = DisplayStyle.None;
            PointerCursor.Set(false);
        }

        // ---------- プレイ画面 ----------
        void NextSentence()
        {
            var all = Sentences.All;
            if (SentenceNo % all.Length == 0) order = Order.ShuffleRound(all, order.Count >= all.Length ? order[all.Length - 1] : null, Random);
            var s = order[SentenceNo % all.Length];
            SentenceNo++;
            CurrentSentence = s;
            Matcher = new RomajiMatcher(s.Reading);
            SetPara(sText, Escape(s.Text));
            RenderSentence();
        }

        static string Escape(string s) => s.Replace("<", "<noparse><</noparse>");

        void RenderSentence()
        {
            var m = Matcher;
            int k = m.KanaDone();
            var g = m.Guide();
            SetPara(sKana, $"<color=#aaa>{m.Reading.Substring(0, k)}</color>{m.Reading.Substring(k)}");
            SetPara(sRomaji, $"<color=#aaa>{Escape(g.Typed)}</color>{Escape(g.Rest)}");
            RenderKeyboard();
        }

        // ガイドに出ている綴りの次の1文字を光らせる。プレイ中以外は光らせない
        void RenderKeyboard()
        {
            string rest = Phase == Phase.Play && Matcher != null ? Matcher.Guide().Rest : "";
            keyboard.Show(rest.Length > 0 ? rest[0].ToString() : null);
        }

        void RenderHud()
        {
            hudTime.text = Rocket.FormatTime(endAt - GameClock.NowMs);
            hudChars.text = $"{Correct} / {Rocket.TargetChars(Minutes)}";
            hudRate.text = $"{Rocket.FormatRate(Correct, Correct + Miss)} <size=16><color=#666>(目標 95%)</color></size>";
        }

        // 3, 2, 1 と1秒ずつ表示してから開始する。カウント中の打鍵は数えない
        public void StartCountdown()
        {
            if (Phase != Phase.Start) return;
            Correct = 0;
            Miss = 0;
            SentenceNo = 0;
            endAt = GameClock.NowMs + Minutes * 60 * 1000;
            imeWarn.style.display = DisplayStyle.None;
            SetPhase(Phase.Countdown);
            Show(screenPlay);
            SetFocus(null, false); // 隠れたボタンがキーで押されないように（app.js の blur）
            StartStatus();
            NextSentence();
            RenderHud();
            int n = 3;
            void Step()
            {
                if (n == 0)
                {
                    countdownBox.style.display = DisplayStyle.None;
                    StartGame();
                    return;
                }
                countdownLabel.text = (n--).ToString();
                countdownTimer = Timers.SetTimeout(1000, Step);
            }
            countdownBox.style.display = DisplayStyle.Flex;
            Step();
        }

        void StartGame()
        {
            SetPhase(Phase.Play);
            endAt = GameClock.NowMs + Minutes * 60 * 1000;
            RenderHud();
            RenderKeyboard();
            timer = Timers.SetInterval(100, Tick);
        }

        // カウント中・プレイ中にタイトルへ戻る。記録は破棄し、結果は出さない
        public void QuitGame()
        {
            if (Phase != Phase.Countdown && Phase != Phase.Play) return;
            Timers.Clear(countdownTimer);
            Timers.Clear(timer);
            countdownBox.style.display = DisplayStyle.None;
            SetPhase(Phase.Start);
            RenderKeyboard();
            Show(screenStart);
        }

        void Tick()
        {
            RenderHud();
            double totalMs = Minutes * 60 * 1000;
            UpdateStatusStats(new PlayStatusLogic.Stats
            {
                Correct = Correct, Miss = Miss, ElapsedMs = totalMs - (endAt - GameClock.NowMs), TotalMs = totalMs, Target = Rocket.TargetChars(Minutes)
            });
            if (GameClock.NowMs >= endAt) FinishGame();
        }

        // 時間切れ、またはプレイ中の「集計する」で結果へ。目標文字数は選んだ時間のまま
        public void FinishGame()
        {
            if (Phase != Phase.Play) return;
            Timers.Clear(timer);
            SetPhase(Phase.Result);
            RenderKeyboard();
            ShowResult(Correct, Miss, Minutes, false);
        }

        // document の keydown（app.js と同じ順で判定する）
        public void OnKeyDown(KeyEvent e)
        {
            if (Phase == Phase.Splash)
            {
                // ロゴ表示中のキーはスキップだけに使う（スペースで開始しない）
                if (e.Key == "Shift" || e.Key == "Control" || e.Key == "Alt" || e.Key == "Meta") return;
                FinishSplash();
                return;
            }
            if (e.Key == "Tab")
            {
                // ブラウザの Tab と同じく、画面のボタンを順にフォーカスする（Shift+Tab で逆順）
                if (!e.Ctrl && !e.Meta && !e.Alt) MoveFocus(e.Shift ? -1 : 1);
                return;
            }
            if (e.Key == " " && Phase == Phase.Result)
            {
                // 結果画面ではスペースは止めないので、フォーカスのあるボタン（もう一度）が押される
                if (!e.Repeat && focused != null && FocusOrder().Contains(focused)) focused.OnClick?.Invoke();
                return;
            }
            if (e.Key == " " && Phase != Phase.Result)
            {
                // プレイ中のスペースは課題文に含まれないので無視
                if (Phase == Phase.Start && !e.Repeat) StartCountdown();
                return;
            }
            if (e.Key == "Escape")
            {
                // タイトルで Esc を押してタブを閉じる機能は外した（unityroom では閉じられないため）
                if (Phase != Phase.Start) QuitGame();
                return;
            }
            if (e.Key == "Enter" && !e.IsComposing && (Phase == Phase.Countdown || Phase == Phase.Play))
            {
                // カウント中は何もしない
                if (!e.Repeat) FinishGame();
                return;
            }
            if (e.Key == "Enter" && (Phase == Phase.Start || Phase == Phase.Result))
            {
                // タイトル・結果では Enter を止めないので、フォーカスのあるボタンが押される
                if (focused != null && FocusOrder().Contains(focused)) focused.OnClick?.Invoke();
                return;
            }
            if (Phase != Phase.Play) return;
            if (e.IsComposing || e.Key == "Process")
            {
                imeWarn.style.display = DisplayStyle.Flex;
                return;
            }
            if (e.Ctrl || e.Meta || e.Alt || e.Key == null || e.Key.Length != 1) return;
            bool ok = Matcher.Input(char.ToLowerInvariant(e.Key[0]));
            if (ok)
            {
                Correct++;
            }
            else
            {
                Miss++;
                keyboard.SetMiss(e.Key);
                Timers.Clear(missTimer);
                missTimer = Timers.SetTimeout(250, () => keyboard.SetMiss(null));
                flashStart = GameClock.NowMs; // .sentence の flash アニメーションを再生し直す
            }
            if (Matcher.Done) NextSentence();
            else RenderSentence();
            RenderHud();
        }

        // .flash { animation: flash 0.2s }（#f3d6cf → #fff、ease）
        double flashStart = -1;

        void UpdateFlash(double now)
        {
            if (flashStart < 0) return;
            double u = (now - flashStart) / 200;
            if (u >= 1) { sentenceBox.style.backgroundColor = C("#fff"); flashStart = -1; return; }
            sentenceBox.style.backgroundColor = Color.Lerp(C("#f3d6cf"), C("#fff"), Ease((float)u));
        }

        // ---------- 調子の表示（status.js） ----------
        PlayStatusLogic.Track statusTrack;
        double aura, smoke, heavy, statusLast, statusT0;
        bool statusRunning;
        const double FRAME_MS = 80;

        void StartStatus()
        {
            StopStatus();
            statusRunning = true;
            statusTrack = null;
            aura = smoke = heavy = 0;
            statusLast = 0;
            statusT0 = GameClock.NowMs;
            statusImage.style.visibility = Visibility.Visible;
            DrawStatus(0);
        }

        void StopStatus() => statusRunning = false;

        void UpdateStatusStats(PlayStatusLogic.Stats stats)
        {
            if (!statusRunning) return;
            statusTrack = PlayStatusLogic.Smooth(statusTrack, PlayStatusLogic.Classify(stats), GameClock.NowMs);
            // 数字が伸びて HUD と重なりそうなら出さない（タイピングの邪魔をしない）
            // まだ一度もレイアウトされていない（大きさ 0）ときは判定しない
            var hb = hud.worldBound;
            var sb = statusImage.worldBound;
            bool laidOut = !float.IsNaN(hb.xMax) && !float.IsNaN(sb.xMin) && hb.width > 0 && sb.width > 0;
            bool clear = !laidOut || hb.xMax + 8 * MainScale <= sb.xMin;
            statusImage.style.visibility = clear ? Visibility.Visible : Visibility.Hidden;
        }

        void UpdateStatus(double now)
        {
            if (!statusRunning) return;
            if (now - statusLast < FRAME_MS) return;
            double dt = statusLast > 0 ? Math.Min(0.2, (now - statusLast) / 1000) : 0;
            statusLast = now;
            string shown = statusTrack?.Shown ?? PlayStatusLogic.Neutral;
            double ga = shown == PlayStatusLogic.Aura ? 1 : 0, gs = shown.StartsWith("smoke") ? 1 : 0, gh = shown == PlayStatusLogic.SmokeHeavy ? 1 : 0;
            double Ease(double v, double to) => v + (to - v) * Math.Min(1, dt * 2); // 0.5秒ほどでなじむ
            aura = Ease(aura, ga); smoke = Ease(smoke, gs); heavy = Ease(heavy, gh);
            DrawStatus((now - statusT0) / 1000);
        }

        void DrawStatus(double t)
        {
            StatusArt.Draw(statusCanvas, t, aura, smoke, heavy);
            statusCanvas.Upload(statusTex, statusScratch);
        }

        // ---------- 結果画面 ----------
        FlightPlan plan;
        double resultT0 = -1;

        void ShowResult(int correct, int miss, int minutes, bool demo)
        {
            var j = Rocket.Judge(correct, miss, minutes);
            plan = Rocket.MakeFlightPlan(j);
            var msg = Rocket.MessageFor(j);
            Show(screenResult);
            resultPanel.style.visibility = Visibility.Hidden; // 演出中も場所を確保しておく
            rTitle.text = msg.Title;
            rTitle.style.color = j.Cleared ? C("#222") : C("#b0432c");
            SetPara(rDetail, msg.Detail);
            rChars.text = $"{j.Correct} 文字";
            rTarget.text = $"目標 {j.Target} 文字以上";
            rRate.text = Rocket.FormatRate(j.Correct, j.Total);
            rMiss.text = $"{j.Miss} 回";
            rAlt.text = Rocket.FormatAlt(plan.PeakAltM);
            MountEntry(minutes, j.Correct, j.Miss, demo);
            resultT0 = GameClock.NowMs;
            DrawSky(0);
        }

        // 結果画面の登録欄。unityroom のランキングへ送る（ニックネームと順位の表示は unityroom のページに任せる）
        void MountEntry(int minutes, int correct, int miss, bool demo)
        {
            resultEntry.Clear();
            var r = Ranking.Submit(minutes, correct, miss, demo);
            resultEntry.style.display = r.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (!r.HasValue) return;
            var (text, done) = r.Value;
            var l = done ? Para(text, 17.6f, 28.16f, "#222") : Para(text, 16, 25.6f, "#666");
            l.style.marginTop = 6;
            resultEntry.Add(l);
        }

        void UpdateResultAnimation(double now)
        {
            if (resultT0 < 0) return;
            var s = DrawSky((now - resultT0) / 1000);
            if (s.Done)
            {
                resultPanel.style.visibility = Visibility.Visible;
                resultT0 = -1;
            }
        }

        RocketPose DrawSky(double t)
        {
            var f = RocketArt.Draw(skyCanvas, plan, t);
            skyCanvas.Upload(skyTex, skyScratch);
            var color = f.SkyK > 0.5 ? C("#eee") : C("#222");
            for (int i = 0; i < skyLines.Count; i++)
            {
                skyLines[i].text = i < f.Lines.Count ? f.Lines[i] : "";
                skyLines[i].style.color = color;
            }
            skyFlash.style.opacity = (float)f.FlashAlpha;
            return f.RocketPose;
        }

        public bool ResultAnimating => resultT0 >= 0;

        void Retry()
        {
            if (Phase != Phase.Result) return;
            resultT0 = -1;
            SetPhase(Phase.Start);
            Show(screenStart);
        }

        public void ClickRetry() => Retry();
        public void ClickStart() => StartCountdown();
        public void ClickFinish() => FinishGame();
        public void ClickQuit() => QuitGame();
        public void ClickSplash() => FinishSplash();
    }
}
