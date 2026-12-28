using System;
using System.Collections.Generic;

namespace Birko.Data.Text
{
    /// <summary>
    /// TASK-869 / TASK-1159 — C#'s <see cref="StringComparison.OrdinalIgnoreCase"/> case classes: the one producer every store
    /// that must match "ignoring case as C# does" expands a term with (SQL's <c>SqlStringMatch</c>, Elasticsearch's regexp).
    /// A server's own case folding is not C#'s (measured for SQL: PostgreSQL 16, MySQL 181, SQL Server 625 to 1101 characters
    /// in a different class), so the term's characters are turned into classes here and the row compared exactly against them.
    /// </summary>
    public static class OrdinalCaseClasses
    {
        /// <summary>
        /// The characters of <paramref name="term"/> (a surrogate pair as one), each with its C# <c>OrdinalIgnoreCase</c>
        /// variants when it has any besides itself, else null.
        /// </summary>
        public static IEnumerable<(string Text, IReadOnlyList<string>? Variants)> Elements(string term)
        {
            var classes = Classes.Value;
            for (var i = 0; i < term.Length; i++)
            {
                string text;
                if (char.IsHighSurrogate(term[i]) && i + 1 < term.Length && char.IsLowSurrogate(term[i + 1]))
                {
                    text = term.Substring(i, 2);
                    i++;
                }
                else
                    text = term[i].ToString();
                var codePoint = text.Length == 2 || !char.IsSurrogate(text[0]) ? char.ConvertToUtf32(text, 0) : -1;
                yield return (text, codePoint >= 0 && classes.TryGetValue(codePoint, out var variants) ? variants : null);
            }
        }

        /// <summary>
        /// Every code point with an <c>OrdinalIgnoreCase</c> twin, mapped to its whole class. C#'s comparison folds a
        /// character to its invariant upper case only where that is a simple, single-character mapping it accepts (it keeps
        /// <c>ı</c> and <c>ſ</c> apart from <c>I</c> and <c>S</c>, measured), so a character's class key is its invariant upper
        /// case when the comparison calls the two equal, else the character itself. Planes 0 and 1 hold every cased
        /// character Unicode has; built once, on first use.
        /// </summary>
        private static readonly Lazy<Dictionary<int, IReadOnlyList<string>>> Classes = new(() =>
        {
            var byKey = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            for (var codePoint = 0; codePoint <= 0x1FFFF; codePoint++)
            {
                if (codePoint is >= 0xD800 and <= 0xDFFF) continue;
                var text = char.ConvertFromUtf32(codePoint);
                var upper = text.ToUpperInvariant();
                var key = string.Equals(text, upper, StringComparison.OrdinalIgnoreCase) ? upper : text;
                if (!byKey.TryGetValue(key, out var members)) byKey[key] = members = new List<string>(2);
                members.Add(text);
            }
            var classes = new Dictionary<int, IReadOnlyList<string>>();
            foreach (var members in byKey.Values)
            {
                if (members.Count < 2) continue;
                var frozen = members.AsReadOnly();
                foreach (var member in members) classes[char.ConvertToUtf32(member, 0)] = frozen;
            }
            return classes;
        });
    }
}
