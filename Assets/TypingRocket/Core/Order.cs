// 出題順: 1周ごとに全文をシャッフルし、周の変わり目で同じ文が続かないようにする。Web 版 js/order.js の移植
using System;
using System.Collections.Generic;

namespace TypingRocket.Core
{
    public static class Order
    {
        static readonly Random shared = new Random();
        public static double DefaultRandom() => shared.NextDouble();

        // items をシャッフルした新しい配列を返す。先頭が prev（直前に出した文）なら別の位置と入れ替える
        public static List<T> ShuffleRound<T>(IReadOnlyList<T> items, T prev, Func<double> random = null) where T : class
        {
            random = random ?? DefaultRandom;
            var a = new List<T>(items);
            for (int i = a.Count - 1; i > 0; i--)
            {
                int j = (int)Math.Floor(random() * (i + 1));
                (a[i], a[j]) = (a[j], a[i]);
            }
            if (a.Count > 1 && ReferenceEquals(a[0], prev))
            {
                int j = 1 + (int)Math.Floor(random() * (a.Count - 1));
                (a[0], a[j]) = (a[j], a[0]);
            }
            return a;
        }
    }
}
