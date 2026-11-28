// unityroom のランキングへ送る値。Web 版のランキング（worker/rules.js・worker/index.js）と同じ条件・同じ並び順にする
//   - 登録できるのは打ち上げ成功（クリア）の記録だけ（validateScore の not_cleared と同じ）
//   - 打鍵数が 1分あたり 600 を超える記録は送らない（impossible_count と同じ）
//   - 並び順は 文字数の多い順 → 同じなら正タイプ率の高い順。unityroom のボードは数値1つで降順に並ぶので、
//     スコア = 文字数 + 正タイプ率 × 0.1 とする。小数部は 0.1 以下なので、
//     ボードの表示を「小数点以下 0 桁」にすると文字数がそのまま出る（README 参照）
namespace TypingRocket.Core
{
    public static class RankingScore
    {
        public const int MIN_MINUTES = 1;
        public const int MAX_MINUTES = 5;
        public const int MAX_KEYS_PER_MIN = 600;

        // unityroom のスコアボードは 1 ゲーム 2 つまでなので、1分 → ボード1、3分 → ボード2 だけ送る。
        // 2・4・5分は遊べるがランキング対象外（0 を返す）
        public static int BoardFor(int minutes) => minutes == 1 ? 1 : minutes == 3 ? 2 : 0;

        public static bool HasBoard(int minutes) => BoardFor(minutes) > 0;

        public static bool CanRegister(int correct, int miss, int minutes)
        {
            if (minutes < MIN_MINUTES || minutes > MAX_MINUTES) return false;
            if (correct < 0 || miss < 0) return false;
            if ((long)correct + miss > (long)MAX_KEYS_PER_MIN * minutes) return false;
            return Rocket.Judge(correct, miss, minutes).Cleared;
        }

        public static float ScoreFor(int correct, int miss)
        {
            int total = correct + miss;
            double rate = total > 0 ? (double)correct / total : 0;
            return (float)(correct + rate * 0.1);
        }
    }
}
