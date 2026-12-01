using System;
using System.Globalization;
using System.Text;
using TMPro;

namespace ImagineQuest.Gameplay.PracticeGames
{
    /// <summary>
    /// Evaluates and pretty-prints the small order-of-operations expressions used by the practice games.
    /// Source syntax is plain ASCII so teachers can edit it: + - * / ^ ( ) and sqrt(...), e.g.
    /// "4+5(7-4)^2" or "sqrt(2*8)+10". The glyphs × ÷ : √ − and "x" are accepted too.
    /// Display output uses × and ÷, &lt;sup&gt; for exponents and √ (or "sqrt" when the font lacks it).
    /// </summary>
    public static class PemdasExpression
    {
        private const char Root = '√';

        public static bool TryParse(string source, bool rootGlyph, out double value, out string display, out string error)
        {
            value = 0;
            display = source ?? string.Empty;
            error = null;
            try
            {
                var parser = new Parser(Prepare(source), rootGlyph);
                var node = parser.Run();
                value = node.Value;
                display = node.Display;
                return true;
            }
            catch (FormatException exception)
            {
                error = exception.Message;
                return false;
            }
        }

        /// <summary>Evaluates to the nearest whole number. Returns false for invalid or non-integer results.</summary>
        public static bool TryEvaluateInteger(string source, out int answer, out string display, bool rootGlyph = true)
        {
            answer = 0;
            if (!TryParse(source, rootGlyph, out double value, out display, out _)) return false;
            double rounded = Math.Round(value);
            if (Math.Abs(value - rounded) > 1e-6 || rounded > int.MaxValue || rounded < int.MinValue) return false;
            answer = (int)rounded;
            return true;
        }

        /// <summary>Whether the TMP font (or its fallbacks) can draw √.</summary>
        public static bool FontHasRoot(TMP_FontAsset font)
        {
            if (font == null) return false;
            try { return font.HasCharacter(Root, true, true); }
            catch (Exception) { return false; }
        }

        /// <summary>Parses a student's typed answer ("49", " 49 ", "49,0").</summary>
        public static bool TryReadNumber(string typed, out double value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(typed)) return false;
            string clean = typed.Trim().Replace(',', '.').Replace('−', '-').Replace(" ", "");
            return double.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        public static string FormatNumber(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string Prepare(string source)
        {
            if (string.IsNullOrWhiteSpace(source)) throw new FormatException("Empty expression.");
            var builder = new StringBuilder(source.Length);
            string lower = source.ToLowerInvariant().Replace("sqrt", Root.ToString());
            foreach (char c in lower)
            {
                switch (c)
                {
                    case ' ': case '\t': break;
                    case '×': case 'x': builder.Append('*'); break;
                    case '÷': case ':': builder.Append('/'); break;
                    case '−': case '–': builder.Append('-'); break;
                    case '²': builder.Append("^2"); break;
                    case '³': builder.Append("^3"); break;
                    case '[': case '{': builder.Append('('); break;
                    case ']': case '}': builder.Append(')'); break;
                    default: builder.Append(c); break;
                }
            }
            return builder.ToString();
        }

        private struct Node
        {
            public double Value;
            public string Display;
            public Node(double value, string display) { Value = value; Display = display; }
        }

        private sealed class Parser
        {
            private readonly string s;
            private readonly bool glyph;
            private int i;

            public Parser(string source, bool rootGlyph) { s = source; glyph = rootGlyph; }

            private char Peek => i < s.Length ? s[i] : '\0';

            public Node Run()
            {
                var node = Expression();
                if (i != s.Length) throw new FormatException("Unexpected '" + s[i] + "' at " + i + ".");
                return node;
            }

            private Node Expression()
            {
                var left = Term();
                while (Peek == '+' || Peek == '-')
                {
                    char op = s[i++];
                    var right = Term();
                    left = new Node(op == '+' ? left.Value + right.Value : left.Value - right.Value,
                        left.Display + (op == '+' ? " + " : " - ") + right.Display);
                }
                return left;
            }

            private Node Term()
            {
                var left = Signed();
                while (true)
                {
                    if (Peek == '*' || Peek == '/')
                    {
                        char op = s[i++];
                        var right = Signed();
                        if (op == '/' && Math.Abs(right.Value) < 1e-12) throw new FormatException("Division by zero.");
                        left = new Node(op == '*' ? left.Value * right.Value : left.Value / right.Value,
                            left.Display + (op == '*' ? " × " : " ÷ ") + right.Display);
                    }
                    else if (Peek == '(' || Peek == Root)
                    {
                        // Implicit multiplication: 5(7-4) means 5 × (7-4).
                        var right = Power();
                        left = new Node(left.Value * right.Value, left.Display + right.Display);
                    }
                    else return left;
                }
            }

            private Node Signed()
            {
                if (Peek == '-') { i++; var inner = Signed(); return new Node(-inner.Value, "-" + inner.Display); }
                if (Peek == '+') { i++; return Signed(); }
                return Power();
            }

            private Node Power()
            {
                var baseNode = Primary();
                if (Peek != '^') return baseNode;
                i++;
                var exponent = Signed(); // right-associative: 2^3^2 = 2^(3^2)
                return new Node(Math.Pow(baseNode.Value, exponent.Value),
                    baseNode.Display + "<sup>" + exponent.Display + "</sup>");
            }

            private Node Primary()
            {
                char c = Peek;
                if (char.IsDigit(c) || c == '.')
                {
                    int start = i;
                    while (char.IsDigit(Peek) || Peek == '.') i++;
                    string token = s.Substring(start, i - start);
                    if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
                        throw new FormatException("Bad number '" + token + "'.");
                    return new Node(number, token);
                }
                if (c == '(')
                {
                    i++;
                    var inner = Expression();
                    if (Peek != ')') throw new FormatException("Missing ')'.");
                    i++;
                    return new Node(inner.Value, "(" + inner.Display + ")");
                }
                if (c == Root)
                {
                    i++;
                    Node argument;
                    string inside;
                    if (Peek == '(')
                    {
                        i++;
                        argument = Expression();
                        if (Peek != ')') throw new FormatException("Missing ')'.");
                        i++;
                        inside = argument.Display;
                    }
                    else
                    {
                        argument = Primary();
                        inside = argument.Display;
                    }
                    if (argument.Value < 0) throw new FormatException("Square root of a negative number.");
                    bool bare = inside.Length > 0 && IsDigits(inside);
                    string shown = glyph ? Root + (bare ? inside : "(" + inside + ")") : "sqrt(" + inside + ")";
                    return new Node(Math.Sqrt(argument.Value), shown);
                }
                throw new FormatException(c == '\0' ? "Expression ends too early." : "Unexpected '" + c + "' at " + i + ".");
            }

            private static bool IsDigits(string text)
            {
                foreach (char ch in text) if (!char.IsDigit(ch) && ch != '.') return false;
                return true;
            }
        }
    }
}
