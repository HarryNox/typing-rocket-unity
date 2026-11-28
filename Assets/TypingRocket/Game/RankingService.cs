// unityroom のランキングへのスコア送信（unityroom-client-library を使う）
// 1分 → ボード1、3分 → ボード2（2・4・5分は送らない）。スコアの決め方は TypingRocket.Core.RankingScore を参照
using System.Reflection;
using TypingRocket.Core;
using unityroom.Api;
using UnityEngine;

namespace TypingRocket.Game
{
    public interface IRankingSender
    {
        bool Available { get; }
        void Send(int board, float score);
    }

    public sealed class UnityroomRankingSender : IRankingSender
    {
        UnityroomApiClient client;

        public bool Available => UnityroomConfig.Configured;

        public void Send(int board, float score)
        {
            if (!Available) return;
            if (client == null) client = CreateClient();
            client.SendScore(board, score, ScoreboardWriteMode.HighScoreDesc);
        }

        // ライブラリのプレハブと同じく UnityroomApiClient を1つ置く。キーは UnityroomConfig から入れる
        // （Awake でキーが空だとエラーになるので、無効の状態で作ってキーを入れてから有効にする）
        static UnityroomApiClient CreateClient()
        {
            var go = new GameObject("UnityroomApiClient");
            go.SetActive(false);
            var c = go.AddComponent<UnityroomApiClient>();
            var field = typeof(UnityroomApiClient).GetField("HmacKey", BindingFlags.NonPublic | BindingFlags.Instance);
            field.SetValue(c, UnityroomConfig.HmacKey);
            go.SetActive(true);
            return c;
        }
    }

    public static class Ranking
    {
        public static IRankingSender Sender = new UnityroomRankingSender();

        public const string OFFLINE = "ランキングに接続できません";
        public const string NOT_CLEARED = "打ち上げに成功すると登録できます";
        public const string NO_BOARD = "ランキングは1分・3分のみです";

        // 結果画面の登録欄に出す文。null なら何も出さない（デモ再生）。done = 送信した
        public static (string text, bool done)? Submit(int minutes, int correct, int miss, bool demo)
        {
            if (demo) return null;
            if (!RankingScore.HasBoard(minutes)) return (NO_BOARD, false); // クリアしてもしなくても登録できない時間
            if (!RankingScore.CanRegister(correct, miss, minutes)) return (NOT_CLEARED, false);
            if (Sender == null || !Sender.Available) return (OFFLINE, false);
            Sender.Send(RankingScore.BoardFor(minutes), RankingScore.ScoreFor(correct, miss));
            return ($"{minutes}分ランキングに送信しました", true);
        }
    }
}
