// JavaScript の数値の書式と同じ結果を返す小さなヘルパー
using System;
using System.Numerics;

namespace TypingRocket.Core
{
    public static class JsFormat
    {
        // Number.prototype.toFixed(digits) と同じ（0 以上の有限値）。
        // double の正確な値で丸め、ちょうど中間なら大きい方を取る（ECMAScript の規定どおり）
        public static string ToFixed(double x, int digits)
        {
            if (double.IsNaN(x)) return "NaN";
            if (x < 0) return "-" + ToFixed(-x, digits);
            long bits = BitConverter.DoubleToInt64Bits(x);
            int exp = (int)((bits >> 52) & 0x7FF);
            long mant = bits & 0xFFFFFFFFFFFFFL;
            if (exp == 0) exp++; else mant |= 1L << 52;
            exp -= 1075; // x = mant * 2^exp
            BigInteger num = new BigInteger(mant) * BigInteger.Pow(10, digits);
            BigInteger n;
            if (exp >= 0) n = num << exp;
            else
            {
                BigInteger den = BigInteger.One << -exp;
                n = BigInteger.DivRem(num, den, out var rem);
                if (rem * 2 >= den) n += 1;
            }
            string s = n.ToString().PadLeft(digits + 1, '0');
            if (digits == 0) return s;
            return s.Substring(0, s.Length - digits) + "." + s.Substring(s.Length - digits);
        }
    }
}
