using System;
using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Birko.Data.SQL.Connectors
{
    /// <summary>
    /// TASK-513 — exact <c>decimal</c> arithmetic and ordering on SQLite, which has no decimal storage class.
    /// A <c>decimal</c> is kept as TEXT (Microsoft.Data.Sqlite already binds a <c>decimal</c> parameter as
    /// TEXT), and these registrations make that TEXT behave as a number: <see cref="Collation"/> orders and
    /// compares it, <see cref="AddFunction"/> adds without passing through a double, and
    /// <see cref="SumAggregate"/> / <see cref="AvgAggregate"/> aggregate it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Every connection that touches a framework-created table must call <see cref="Register"/></b>, before
    /// or after <c>Open</c> (measured: a registration on an unopened connection survives <c>Open</c>, a
    /// <c>Close</c>/<c>Open</c> of the same object, and pooling on and off). The framework's own connections
    /// all come from <see cref="SqLiteConnector.CreateConnection"/>, which does it. A connection that did not
    /// — a consumer's raw <c>SqliteConnection</c>, the <c>sqlite3</c> CLI — can still <c>SELECT</c> the
    /// column, but <c>ORDER BY</c> on it, and any write to a table with an index on it, fail with
    /// <c>no such collation sequence: BIRKO_DECIMAL</c> (measured).
    /// </para>
    /// <para>
    /// A value that cannot be parsed refuses: the functions and aggregates throw, which SQLite surfaces as a
    /// <see cref="SqliteException"/> on the statement, and an overflow past <see cref="decimal.MaxValue"/>
    /// does the same rather than rounding. The collation alone cannot refuse — a comparison callback has no
    /// error channel — so it orders an unparseable text after every number, ordinally among themselves,
    /// which keeps the order total and the index consistent.
    /// </para>
    /// </remarks>
    public static class SqLiteDecimal
    {
        public const string Collation = "BIRKO_DECIMAL";
        public const string AddFunction = "birko_decimal_add";
        public const string SumAggregate = "birko_decimal_sum";
        public const string AvgAggregate = "birko_decimal_avg";
        public const string SubtractFunction = "birko_decimal_sub";
        public const string MultiplyFunction = "birko_decimal_mul";
        public const string DivideFunction = "birko_decimal_div";
        public const string RoundFunction = "birko_decimal_round";
        public const string ModuloFunction = "birko_decimal_mod";
        public const string AbsFunction = "birko_decimal_abs";
        public const string FitFunction = "birko_decimal_fit";

        /// <summary>
        /// The text form Microsoft.Data.Sqlite binds a <c>decimal</c> parameter as (measured: <c>10.10m</c>
        /// → <c>10.1</c>, <c>10m</c> → <c>10.0</c>), so a value computed in SQL is stored in the same form as
        /// one written by a parameter.
        /// </summary>
        private const string TextFormat = "0.0###########################";

        public static void Register(SqliteConnection connection)
        {
            if (connection == null) throw new ArgumentNullException(nameof(connection));

            connection.CreateCollation(Collation, Compare);
            connection.CreateFunction<object?, object?, string?>(AddFunction,
                (a, b) => a == null || b == null ? null : Format(ToDecimal(a) + ToDecimal(b)),
                isDeterministic: true);
            // TASK-826: the rest of a computed set's arithmetic, in C#'s own decimal, so SQLite stores exactly what C#
            // computes. A division by zero throws, which fails the statement.
            connection.CreateFunction<object?, object?, string?>(SubtractFunction,
                (a, b) => a == null || b == null ? null : Format(ToDecimal(a) - ToDecimal(b)),
                isDeterministic: true);
            connection.CreateFunction<object?, object?, string?>(MultiplyFunction,
                (a, b) => a == null || b == null ? null : Format(ToDecimal(a) * ToDecimal(b)),
                isDeterministic: true);
            connection.CreateFunction<object?, object?, string?>(DivideFunction,
                (a, b) => a == null || b == null ? null : Format(ToDecimal(a) / ToDecimal(b)),
                isDeterministic: true);
            // TASK-856: a decimal `%` in a filter value fragment, as C# computes it.
            connection.CreateFunction<object?, object?, string?>(ModuloFunction,
                (a, b) => a == null || b == null ? null : Format(ToDecimal(a) % ToDecimal(b)),
                isDeterministic: true);
            // TASK-857: a decimal Math.Abs in a filter value fragment.
            connection.CreateFunction<object?, string?>(AbsFunction,
                a => a == null ? null : Format(Math.Abs(ToDecimal(a))),
                isDeterministic: true);
            connection.CreateFunction<object?, long, long, string?>(RoundFunction,
                (a, digits, awayFromZero) => a == null ? null : Format(Math.Round(ToDecimal(a), (int)digits,
                    awayFromZero != 0 ? MidpointRounding.AwayFromZero : MidpointRounding.ToEven)),
                isDeterministic: true);
            // TASK-515: a computed or incremented value fitted to the column's declared DECIMAL(p,s), as the servers store it.
            connection.CreateFunction<object?, long, long, string?>(FitFunction,
                (a, precision, scale) => a == null ? null : Format(Fit(ToDecimal(a), (int)precision, (int)scale, null)),
                isDeterministic: true);
            connection.CreateAggregate<object?, (decimal Sum, long Count), string?>(SumAggregate,
                (0m, 0L),
                (acc, value) => value == null ? acc : (acc.Sum + ToDecimal(value), acc.Count + 1),
                acc => acc.Count == 0 ? null : Format(acc.Sum),
                isDeterministic: true);
            connection.CreateAggregate<object?, (decimal Sum, long Count), string?>(AvgAggregate,
                (0m, 0L),
                (acc, value) => value == null ? acc : (acc.Sum + ToDecimal(value), acc.Count + 1),
                acc => acc.Count == 0 ? null : Format(acc.Sum / acc.Count),
                isDeterministic: true);
            // TASK-869: registered here because this is the one call every framework connection makes (rule 64).
            SqLiteStringMatch.Register(connection);
            // TASK-870: C#'s case folds and the integer range check, for the same reason.
            SqLiteExactFunctions.Register(connection);
        }

        public static string Format(decimal value) => value.ToString(TextFormat, CultureInfo.InvariantCulture);

        /// <summary>
        /// TASK-515 (the user's decision, 2026-12-28): <paramref name="value"/> as a <c>DECIMAL(precision, scale)</c> column on
        /// the servers stores it: rounded to <paramref name="scale"/> places half away from zero, and refused when the rounded
        /// magnitude reaches 10^(precision - scale). Measured on PostgreSQL 16, MySQL 8.4 and SQL Server 2022: 1.2345665 →
        /// 1.234567, -1.2345665 → -1.234567, and 12345678901234567 in DECIMAL(22,6) refused ("numeric field overflow",
        /// 1264, 8115). SQLite stored the full value and ignored the declaration. The one producer of the rule.
        /// </summary>
        /// <exception cref="OverflowException">The value does not fit the declared precision.</exception>
        public static decimal Fit(decimal value, int precision, int scale, string? column)
        {
            var rounded = Math.Round(value, Math.Min(scale, 28), MidpointRounding.AwayFromZero);
            var integerDigits = precision - scale;
            if (integerDigits < 29 && Math.Abs(rounded) >= Pow10(integerDigits))
                throw new OverflowException(
                    $"{value.ToString(CultureInfo.InvariantCulture)} does not fit {(column == null ? "a" : $"column {column}, declared")} "
                    + $"DECIMAL({precision},{scale}): at most {integerDigits} digit(s) before the decimal point. Nothing was written.");
            return rounded;
        }

        private static decimal Pow10(int exponent)
        {
            var result = 1m;
            for (var i = 0; i < exponent; i++) result *= 10m;
            return result;
        }

        /// <summary>
        /// <c>Math.Round(value, digits, mode)</c> through <see cref="RoundFunction"/>: the SQL a computed set (TASK-826) and a
        /// filter value fragment (TASK-857) both run.
        /// </summary>
        public static string RoundCall(string value, int digits, MidpointRounding mode)
            => string.Format(CultureInfo.InvariantCulture, "{0}({1}, {2}, {3})",
                RoundFunction, value, digits, mode == MidpointRounding.AwayFromZero ? 1 : 0);

        internal static int Compare(string? x, string? y)
        {
            var xOk = TryParse(x, out var xv);
            var yOk = TryParse(y, out var yv);
            if (xOk && yOk) return xv.CompareTo(yv);
            if (xOk) return -1;
            if (yOk) return 1;
            return string.CompareOrdinal(x, y);
        }

        private static decimal ToDecimal(object value)
        {
            switch (value)
            {
                case string text:
                    if (TryParse(text, out var parsed)) return parsed;
                    throw new FormatException($"'{text}' is not a decimal value.");
                case long integer:
                    return integer;
                case double real:
                    // A REAL already lost whatever a double cannot hold; converting it does not lose more.
                    return (decimal)real;
                default:
                    throw new FormatException($"A {value.GetType().Name} value is not a decimal value.");
            }
        }

        /// <remarks>
        /// Strict on purpose: <see cref="NumberStyles.Number"/> also takes thousands separators, padding and a
        /// trailing sign, so <c>'1,000'</c> would collate equal to <c>1000.0</c> and collide in a unique index.
        /// </remarks>
        private static bool TryParse(string? text, out decimal value)
            => decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
                CultureInfo.InvariantCulture, out value);
    }
}
