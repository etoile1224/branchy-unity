// Branchy Studio — runtime variable store + condition / effect semantics.
// Pure C# (no UnityEngine) so it can be unit-tested outside the editor.
// Semantics follow docs/ENGINE_JSON_V1.md §"실행 의미론".

using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;

namespace BranchyStudio
{
    public sealed class BranchyVariables
    {
        /// <summary>Two numbers closer than this are equal (shared/scenario-runtime.ts NUMERIC_EPSILON).</summary>
        public const double Epsilon = 1e-9;

        private readonly Dictionary<string, object> _values = new Dictionary<string, object>(StringComparer.Ordinal);

        public IReadOnlyDictionary<string, object> Values => _values;

        public void Reset(IEnumerable<BranchyVariableDef> defs)
        {
            _values.Clear();
            if (defs == null) return;
            foreach (var d in defs)
            {
                if (!string.IsNullOrEmpty(d.Name)) _values[d.Name] = d.InitialValue;
            }
        }

        public object Get(string name) => _values.TryGetValue(name, out var v) ? v : null;
        public double GetNumber(string name) => ToNumber(Get(name));
        public bool GetBool(string name) => ToBool(Get(name));
        public string GetString(string name) => Get(name)?.ToString() ?? string.Empty;
        public void Set(string name, object value) { if (!string.IsNullOrEmpty(name)) _values[name] = value; }

        /// <summary>Apply one effect. Undeclared variables are created on first write (number 0).</summary>
        public void Apply(BranchyEffect effect, Action<string> warn = null)
        {
            if (effect == null) return;
            if (effect.IsRaw) { warn?.Invoke($"Branchy: skipping unparsed effect \"{effect.Raw}\""); return; }
            var current = Get(effect.Variable);
            switch (effect.Operator)
            {
                // A boolean stays a boolean (true when the result is not 0) — same as the app's runner.
                case "+=": { var next = ToNumber(current) + effect.Value; _values[effect.Variable] = current is bool ? (object)(Math.Abs(next) > Epsilon) : next; break; }
                case "-=": { var next = ToNumber(current) - effect.Value; _values[effect.Variable] = current is bool ? (object)(Math.Abs(next) > Epsilon) : next; break; }
                case "=":
                    // `Flag=1` on a boolean keeps it boolean; otherwise numeric assignment.
                    if (current is bool) _values[effect.Variable] = Math.Abs(effect.Value) > Epsilon;
                    else _values[effect.Variable] = effect.Value;
                    break;
                default: warn?.Invoke($"Branchy: unknown effect operator \"{effect.Operator}\""); break;
            }
        }

        public void ApplyAll(IEnumerable<BranchyEffect> effects, Action<string> warn = null)
        {
            if (effects == null) return;
            foreach (var e in effects) Apply(e, warn);
        }

        /// <summary>Evaluate a single comparison against the store.</summary>
        public bool Test(BranchyCondition c)
        {
            if (c == null || string.IsNullOrEmpty(c.Variable)) return false;
            var left = Get(c.Variable);
            var right = c.Value;
            // Boolean compare
            if (left is bool lb || (right != null && right.Type == JTokenType.Boolean))
            {
                var l = ToBool(left); var r = right != null && right.Type == JTokenType.Boolean ? right.Value<bool>() : ToBool(right?.ToString());
                switch (c.Operator) { case "==": return l == r; case "!=": return l != r; default: return false; }
            }
            // Numeric compare when both sides are numeric. A variable that was never
            // declared or written reads as 0 — `score >= 0` is true, as in the app.
            if (TryNumber(left ?? 0d, out var ln) && right != null && (right.Type == JTokenType.Integer || right.Type == JTokenType.Float || TryNumber(right.ToString(), out _)))
            {
                var rn = right.Type == JTokenType.Integer || right.Type == JTokenType.Float ? right.Value<double>() : double.Parse(right.ToString(), CultureInfo.InvariantCulture);
                switch (c.Operator)
                {
                    case ">=": return ln >= rn;
                    case "<=": return ln <= rn;
                    case ">": return ln > rn;
                    case "<": return ln < rn;
                    case "==": return Math.Abs(ln - rn) < Epsilon;
                    case "!=": return Math.Abs(ln - rn) >= Epsilon;
                    default: return false;
                }
            }
            // String fallback (ordered comparisons use ordinal order)
            var ls = left?.ToString() ?? string.Empty; var rs = right?.ToString() ?? string.Empty;
            var cmp = string.CompareOrdinal(ls, rs);
            switch (c.Operator)
            {
                case "==": return cmp == 0; case "!=": return cmp != 0;
                case ">": return cmp > 0; case "<": return cmp < 0;
                case ">=": return cmp >= 0; case "<=": return cmp <= 0;
                default: return false;
            }
        }

        /// <summary>AND = all, OR = any, ELSE = true only when `previousBranchesFalse`.</summary>
        public bool TestBranch(BranchyConditionBranch b, bool previousBranchesFalse)
        {
            if (b == null) return false;
            var logic = string.IsNullOrEmpty(b.Logic) ? "AND" : b.Logic;
            if (logic == "ELSE")
            {
                if (!previousBranchesFalse) return false;
                if (b.Conditions == null || b.Conditions.Count == 0) return true;
                foreach (var c in b.Conditions) if (!Test(c)) return false;
                return true;
            }
            if (b.Conditions == null || b.Conditions.Count == 0) return logic == "AND";
            if (logic == "OR") { foreach (var c in b.Conditions) if (Test(c)) return true; return false; }
            foreach (var c in b.Conditions) if (!Test(c)) return false;
            return true;
        }

        public static double ToNumber(object v)
        {
            switch (v)
            {
                case null: return 0;
                case double d: return d;
                case float f: return f;
                case int i: return i;
                case long l: return l;
                case bool b: return b ? 1 : 0;
                case string s: return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var p) ? p : 0;
                default: return 0;
            }
        }
        public static bool TryNumber(object v, out double n)
        {
            switch (v)
            {
                case double d: n = d; return true;
                case float f: n = f; return true;
                case int i: n = i; return true;
                case long l: n = l; return true;
                case string s: return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out n);
                default: n = 0; return false;
            }
        }
        public static bool ToBool(object v)
        {
            switch (v)
            {
                case null: return false;
                case bool b: return b;
                case string s: return s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1";
                default: return Math.Abs(ToNumber(v)) > Epsilon;
            }
        }
    }
}
