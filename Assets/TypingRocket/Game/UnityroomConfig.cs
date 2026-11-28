// ★ unityroom の HMAC 認証用キーはここだけで設定する ★
// unityroom のゲーム編集画面「スコアボード設定」→「HMAC認証用キー」の値を、下の HmacKey に貼り付けてから WebGL ビルドする。
// 仮の値（Placeholder）のままだとスコアは送らず、結果画面には「ランキングに接続できません」と出る
namespace TypingRocket.Game
{
    public static class UnityroomConfig
    {
        public const string Placeholder = "PASTE_UNITYROOM_HMAC_KEY_HERE";

        public const string HmacKey = "1en0rngq0uY3zZ6A3tqeyym7LDpJY8USxgb12JOANicGA06mV9Dehv6O8SC/mXper+u83N1pF/zDtrbd2ZjYEw==";

        public static bool Configured => !string.IsNullOrEmpty(HmacKey) && HmacKey != Placeholder;
    }
}
