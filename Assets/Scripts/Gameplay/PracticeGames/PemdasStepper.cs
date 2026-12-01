using System.Collections.Generic;
using System.Text;

namespace ImagineQuest.Gameplay.PracticeGames
{
    /// <summary>
    /// Step-by-step order-of-operations engine for the teaching portal's "solve it one step at a time" puzzles.
    /// Source syntax is plain ASCII: whole numbers, + - * / ^ and ( ). The student picks which operation to do
    /// next; <see cref="NextOperators"/> says which picks follow PEMDAS and <see cref="Apply"/> collapses one.
    /// </summary>
    public static class PemdasStepper
    {
        public enum Kind { Number, Operator, Open, Close }

        public sealed class Token
        {
            public Kind Type;
            public int Value;
            public char Op;

            public static Token Number(int value) => new Token { Type = Kind.Number, Value = value };
        }

        /// <summary>Parses and test-solves an expression. Returns null when it is malformed or not whole-number friendly.</summary>
        public static List<Token> Tokenize(string source)
        {
            if (string.IsNullOrWhiteSpace(source)) return null;
            var tokens = new List<Token>();
            for (int i = 0; i < source.Length; i++)
            {
                char c = source[i];
                if (char.IsWhiteSpace(c)) continue;
                if (char.IsDigit(c))
                {
                    int value = 0;
                    while (i < source.Length && char.IsDigit(source[i]))
                    {
                        value = value * 10 + (source[i] - '0');
                        if (value > 100000) return null;
                        i++;
                    }
                    i--;
                    tokens.Add(Token.Number(value));
                    continue;
                }
                switch (c)
                {
                    case '+': tokens.Add(Operator('+')); break;
                    case '-': case '−': case '–': tokens.Add(Operator('-')); break;
                    case '*': case '×': case 'x': tokens.Add(Operator('*')); break;
                    case '/': case '÷': case ':': tokens.Add(Operator('/')); break;
                    case '^': tokens.Add(Operator('^')); break;
                    case '(': case '[': tokens.Add(new Token { Type = Kind.Open }); break;
                    case ')': case ']': tokens.Add(new Token { Type = Kind.Close }); break;
                    default: return null;
                }
            }
            // Exponents must be a plain number (the step view draws them as superscripts).
            for (int i = 0; i < tokens.Count; i++)
                if (tokens[i].Type == Kind.Operator && tokens[i].Op == '^' &&
                    (i + 1 >= tokens.Count || tokens[i + 1].Type != Kind.Number)) return null;
            UnwrapAll(tokens);
            // Make sure the puzzle can actually be solved one whole-number step at a time.
            var trial = Copy(tokens);
            for (int guard = 0; guard < 64 && !IsSolved(trial); guard++)
            {
                var next = NextOperators(trial);
                if (next.Count == 0 || !TryApply(trial, next[0], out _, out _)) return null;
            }
            return IsSolved(trial) ? tokens : null;
        }

        public static bool IsSolved(List<Token> tokens) => tokens != null && tokens.Count == 1 && tokens[0].Type == Kind.Number;

        public static List<Token> Copy(List<Token> tokens)
        {
            var copy = new List<Token>(tokens.Count);
            foreach (var token in tokens) copy.Add(new Token { Type = token.Type, Value = token.Value, Op = token.Op });
            return copy;
        }

        /// <summary>Operator indices that may be done next: the top-priority, left-most operation of each innermost bracket group.</summary>
        public static List<int> NextOperators(List<Token> tokens)
        {
            var result = new List<int>();
            foreach (var group in InnermostGroups(tokens))
            {
                int best = Preferred(tokens, group.x, group.y);
                if (best >= 0) result.Add(best);
            }
            return result;
        }

        /// <summary>Collapses "a op b" at <paramref name="op"/>. Returns the index of the result token.</summary>
        public static int Apply(List<Token> tokens, int op, out string worked)
        {
            if (!TryApply(tokens, op, out int at, out worked)) throw new System.InvalidOperationException("Invalid step.");
            return at;
        }

        /// <summary>Short name of the rule that makes <paramref name="op"/> the right next step.</summary>
        public static string RuleName(List<Token> tokens, int op)
        {
            if (Depth(tokens, op) > 0) return "brackets first";
            switch (tokens[op].Op)
            {
                case '^': return "exponent";
                case '*': case '/': return "× and ÷, left to right";
                default: return "+ and −, left to right";
            }
        }

        /// <summary>A gentle hint explaining why <paramref name="clicked"/> is not the next step.</summary>
        public static string Hint(List<Token> tokens, int clicked)
        {
            if (clicked < 0 || clicked >= tokens.Count || tokens[clicked].Type != Kind.Operator)
                return "Click one of the operation signs.";
            foreach (var group in InnermostGroups(tokens))
            {
                if (clicked < group.x || clicked >= group.y) continue;
                int expected = Preferred(tokens, group.x, group.y);
                if (expected < 0) break;
                int wanted = Level(tokens[expected].Op), picked = Level(tokens[clicked].Op);
                if (wanted > picked)
                    return wanted == 3
                        ? "Not yet! Exponents come before × ÷ + and −. Look for the little raised number."
                        : "Not yet! × and ÷ come before + and −.";
                if (wanted == picked && expected < clicked)
                    return "Same team! When two operations have equal power, go from LEFT to RIGHT.";
                return "Hmm, try another one. Remember: brackets, exponents, × ÷, then + −.";
            }
            return "Brackets first! Solve what is inside the ( ) before anything else.";
        }

        /// <summary>Rich-text rendering, e.g. "3 + 4 × (6 − 2)&lt;sup&gt;2&lt;/sup&gt;".</summary>
        public static string Display(List<Token> tokens)
        {
            var builder = new StringBuilder();
            for (int i = 0; i < tokens.Count; i++)
            {
                var token = tokens[i];
                switch (token.Type)
                {
                    case Kind.Number: builder.Append(token.Value); break;
                    case Kind.Open: builder.Append('('); break;
                    case Kind.Close: builder.Append(')'); break;
                    default:
                        if (token.Op == '^' && i + 1 < tokens.Count && tokens[i + 1].Type == Kind.Number)
                        {
                            builder.Append("<sup>").Append(tokens[i + 1].Value).Append("</sup>");
                            i++;
                        }
                        else builder.Append(' ').Append(Symbol(token.Op)).Append(' ');
                        break;
                }
            }
            return builder.ToString();
        }

        public static string Symbol(char op) => op == '*' ? "×" : op == '/' ? "÷" : op == '-' ? "−" : op.ToString();

        private static Token Operator(char op) => new Token { Type = Kind.Operator, Op = op };

        private static int Level(char op) => op == '^' ? 3 : op == '*' || op == '/' ? 2 : 1;

        private static int Depth(List<Token> tokens, int index)
        {
            int depth = 0;
            for (int i = 0; i < index; i++)
            {
                if (tokens[i].Type == Kind.Open) depth++;
                else if (tokens[i].Type == Kind.Close) depth--;
            }
            return depth;
        }

        /// <summary>Interiors [x, y) of bracket groups that contain no other brackets; the whole list when there are none.</summary>
        private static List<UnityEngine.Vector2Int> InnermostGroups(List<Token> tokens)
        {
            var groups = new List<UnityEngine.Vector2Int>();
            bool brackets = false;
            for (int i = 0; i < tokens.Count; i++)
            {
                if (tokens[i].Type != Kind.Open) continue;
                brackets = true;
                for (int j = i + 1; j < tokens.Count; j++)
                {
                    if (tokens[j].Type == Kind.Open) break;
                    if (tokens[j].Type == Kind.Close) { groups.Add(new UnityEngine.Vector2Int(i + 1, j)); break; }
                }
            }
            if (!brackets) groups.Add(new UnityEngine.Vector2Int(0, tokens.Count));
            return groups;
        }

        private static int Preferred(List<Token> tokens, int start, int end)
        {
            for (int level = 3; level >= 1; level--)
                for (int n = start; n < end; n++)
                {
                    // Stacked exponents evaluate right to left (2^3^2 = 2^9), like the answer checker.
                    int i = level == 3 ? end - 1 - (n - start) : n;
                    var token = tokens[i];
                    if (token.Type != Kind.Operator || Level(token.Op) != level) continue;
                    if (i - 1 >= start && i + 1 < end && tokens[i - 1].Type == Kind.Number && tokens[i + 1].Type == Kind.Number)
                        return i;
                }
            return -1;
        }

        private static bool TryApply(List<Token> tokens, int op, out int at, out string worked)
        {
            at = -1;
            worked = null;
            if (op <= 0 || op + 1 >= tokens.Count || tokens[op].Type != Kind.Operator ||
                tokens[op - 1].Type != Kind.Number || tokens[op + 1].Type != Kind.Number) return false;
            int a = tokens[op - 1].Value, b = tokens[op + 1].Value;
            long result;
            switch (tokens[op].Op)
            {
                case '+': result = (long)a + b; break;
                case '-': result = (long)a - b; break;
                case '*': result = (long)a * b; break;
                case '/':
                    if (b == 0 || a % b != 0) return false;
                    result = a / b;
                    break;
                default:
                    if (b < 0 || b > 12) return false;
                    result = 1;
                    for (int i = 0; i < b; i++) result *= a;
                    break;
            }
            if (result < 0 || result > 1000000) return false;
            if (tokens[op].Op == '^')
            {
                var expanded = new StringBuilder();
                for (int i = 0; i < b && b <= 5; i++) expanded.Append(i == 0 ? "" : " × ").Append(a);
                worked = a + "<sup>" + b + "</sup> = " + (b >= 2 && b <= 5 ? expanded + " = " : "") + result;
            }
            else worked = a + " " + Symbol(tokens[op].Op) + " " + b + " = " + result;
            tokens[op - 1] = Token.Number((int)result);
            tokens.RemoveRange(op, 2);
            at = op - 1;
            // "( 4 )" is just 4: drop brackets that only hold the answer.
            while (at > 0 && at + 1 < tokens.Count && tokens[at - 1].Type == Kind.Open && tokens[at + 1].Type == Kind.Close)
            {
                tokens.RemoveAt(at + 1);
                tokens.RemoveAt(at - 1);
                at--;
            }
            return true;
        }

        private static void UnwrapAll(List<Token> tokens)
        {
            for (int i = 1; i + 1 < tokens.Count; i++)
            {
                if (tokens[i].Type != Kind.Number || tokens[i - 1].Type != Kind.Open || tokens[i + 1].Type != Kind.Close) continue;
                tokens.RemoveAt(i + 1);
                tokens.RemoveAt(i - 1);
                i = 0;
            }
        }
    }
}
