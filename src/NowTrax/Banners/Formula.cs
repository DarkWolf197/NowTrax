using System;
using System.Collections.Generic;
using System.Globalization;

namespace NowTrax
{
    /// <summary>
    /// I calcoli nei file degli stili, come "right ? wide - 80 : 0". Vero vale 1, falso 0.
    /// In ordine: ? :   or   and   &lt; &gt; &lt;= &gt;= == !=   + -   * / %   ! e il meno, poi min(a, b), max(a, b) e le parentesi.
    /// </summary>
    public sealed class Formula
    {
        readonly string text;
        readonly Func<string, double> find;
        int at;

        Formula(string text, Func<string, double> find) { this.text = text; this.find = find; }

        public static double Of(string text, Func<string, double> find)
        {
            var f = new Formula(text, find);
            var value = f.Choice();
            if (f.Peek() != '\0') throw f.Error();
            return value;
        }

        FormatException Error() => new FormatException($"non capisco il calcolo \"{text}\"");

        char Peek()
        {
            while (at < text.Length && text[at] == ' ') at++;
            return at < text.Length ? text[at] : '\0';
        }

        bool Take(string sign)
        {
            Peek();
            if (string.CompareOrdinal(text, at, sign, 0, sign.Length) != 0) return false;
            if (char.IsLetter(sign[0]) && at + sign.Length < text.Length && char.IsLetterOrDigit(text[at + sign.Length])) return false;
            at += sign.Length;
            return true;
        }

        void Need(string sign) { if (!Take(sign)) throw Error(); }

        double Choice()
        {
            var test = Or();
            if (!Take("?")) return test;
            var yes = Choice();
            Need(":");
            var no = Choice();
            return test != 0 ? yes : no;
        }

        static double Bit(bool yes) => yes ? 1 : 0;

        double Or() { var a = And(); while (Take("or")) { var b = And(); a = Bit(a != 0 || b != 0); } return a; }
        double And() { var a = Compare(); while (Take("and")) { var b = Compare(); a = Bit(a != 0 && b != 0); } return a; }

        double Compare()
        {
            var a = Sum();
            if (Take("<=")) return Bit(a <= Sum());
            if (Take(">=")) return Bit(a >= Sum());
            if (Take("==")) return Bit(a == Sum());
            if (Take("!=")) return Bit(a != Sum());
            if (Take("<")) return Bit(a < Sum());
            if (Take(">")) return Bit(a > Sum());
            return a;
        }

        double Sum()
        {
            var a = Product();
            while (true)
                if (Take("+")) a += Product();
                else if (Take("-")) a -= Product();
                else return a;
        }

        double Product()
        {
            var a = Single();
            while (true)
                if (Take("*")) a *= Single();
                else if (Take("/")) a /= Single();
                else if (Take("%")) a %= Single();
                else return a;
        }

        double Single()
        {
            if (Take("-")) return -Single();
            if (Take("!")) return Bit(Single() == 0);
            if (Take("(")) { var inside = Choice(); Need(")"); return inside; }
            var c = Peek();
            int start = at;
            if (char.IsDigit(c) || c == '.')
            {
                while (at < text.Length && (char.IsDigit(text[at]) || text[at] == '.')) at++;
                if (!double.TryParse(text.Substring(start, at - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) throw Error();
                return number;
            }
            if (!char.IsLetter(c)) throw Error();
            while (at < text.Length && (char.IsLetterOrDigit(text[at]) || text[at] == '.' || text[at] == '_')) at++;
            var name = text.Substring(start, at - start);
            if (!Take("(")) return find(name);
            var values = new List<double> { Choice() };
            while (Take(",")) values.Add(Choice());
            Need(")");
            var result = values[0];
            foreach (var v in values)
                switch (name)
                {
                    case "min": result = Math.Min(result, v); break;
                    case "max": result = Math.Max(result, v); break;
                    default: throw new FormatException($"\"{name}\" non è min o max, in \"{text}\"");
                }
            return result;
        }
    }
}
