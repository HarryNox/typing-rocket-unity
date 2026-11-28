// ★ unityroom の HMAC 認証用キーはここだけで設定する ★
// unityroom のゲーム編集画面「スコアボード設定」→「HMAC認証用キー」の値を、下の HmacKey に貼り付けてから WebGL ビルドする。
// 仮の値（Placeholder）のままだとスコアは送らず、結果画面には「ランキングに接続できません」と出る
namespace TypingRocket.Game
{
    public static class UnityroomConfig
    {
        public const string Placeholder = "PASTE_UNITYROOM_HMAC_KEY_HERE";

        public const string HmacKey = Placeholder;

        public static bool Configured => !string.IsNullOrEmpty(HmacKey) && HmacKey != Placeholder;
    }
}
