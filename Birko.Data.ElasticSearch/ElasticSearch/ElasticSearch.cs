using Nest;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace Birko.Data.ElasticSearch
{
    public static class ElasticSearch
    {
        /// <summary>
        /// The maximum result window for queries.
        /// </summary>
        public static int MaxResultWindow { get; set; } = 10000;

        /// <summary>
        /// The most terms one <c>terms</c> query may hold: Elasticsearch's <c>index.max_terms_count</c>, 65,536 by default.
        /// </summary>
        /// <remarks>
        /// TASK-835. A collection <c>Contains</c> longer than this is sent as a bool <c>should</c> of terms queries, each
        /// within it, in the same request, so it stays correct under <c>||</c> and <c>!</c>. This is the DEFAULT: an
        /// index whose <c>index.max_terms_count</c> differs declares its own in <c>IndexSettings.MaxTermsCount</c>
        /// (or a view store's <c>MaxTermsCount</c>), which the store passes to the translator per call (TASK-851).
        /// </remarks>
        /// <exception cref="ArgumentOutOfRangeException">Set to less than 1.</exception>
        public static int MaxTermsCount
        {
            get => _maxTermsCount;
            set => _maxTermsCount = value >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "MaxTermsCount must be at least 1.");
        }

        private static volatile int _maxTermsCount = 65_536;

        /// <summary>
        /// Maximum size for bulk operations.
        /// </summary>
        public static readonly int MaxBulkSize = 10000;

        /// <summary>
        /// The error type Elasticsearch answers an update of a document that does not exist with (HTTP 404).
        /// </summary>
        public const string DocumentMissingErrorType = "document_missing_exception";

        /// <summary>
        /// SH-M306 (TASK-555): whether a failed single-document update failed only because the document is not stored.
        /// </summary>
        public static bool IsDocumentMissing(IResponse response)
            => response.ServerError?.Error?.Type == DocumentMissingErrorType;

        /// <summary>
        /// SH-M306 (TASK-555): when every failed item of a bulk response is an update of a document that is not stored,
        /// throws <see cref="Birko.Data.Exceptions.EntityNotFoundException"/> naming them — the other items were written.
        /// Any other item error is left to the caller's generic failure.
        /// </summary>
        /// <summary>Elasticsearch's error type for a create whose id is already taken.</summary>
        public const string VersionConflictErrorType = "version_conflict_engine_exception";

        /// <summary>
        /// TASK-625: a bulk create whose only failures are ids already taken is a duplicate create, refused with the shared
        /// <c>StoreException</c>. Elasticsearch bulk is not atomic, so the other items are already stored.
        /// </summary>
        public static void ThrowIfOnlyConflicts(Type entityType, BulkResponse bulkResponse)
        {
            var failed = bulkResponse.ItemsWithErrors.ToList();
            if (failed.Count == 0 || failed.Any(i => i.Error?.Type != VersionConflictErrorType))
            {
                return;
            }
            throw Birko.Data.Exceptions.StoreException.DuplicateCreate(entityType);
        }

        public static void ThrowIfOnlyMissingDocuments(Type entityType, BulkResponse bulkResponse)
        {
            var failed = bulkResponse.ItemsWithErrors.ToList();
            if (failed.Count == 0 || failed.Any(i => i.Error?.Type != DocumentMissingErrorType))
            {
                return;
            }
            throw new Birko.Data.Exceptions.EntityNotFoundException(
                entityType, failed.Select(i => Guid.TryParse(i.Id, out var g) ? g : Guid.Empty));
        }

        /// <summary>
        /// Default scroll time for large result sets.
        /// </summary>
        public static TimeSpan DefaultScrollTime { get; set; } = TimeSpan.FromMinutes(1);

        private static readonly ConcurrentDictionary<string, ElasticClient> _clients = new();
        // SH-M151 (TASK-153): keyed by the expression OBJECT, not its text. Two closures from one call site print the
        // same (`value(C+<>c__DisplayClass0_0).limit * 2`), so a text key handed the second caller a delegate bound
        // to the first caller's captured value; and a static dictionary keyed by text never shrank. A weak table
        // lets an expression and its delegate go together, as DataBase's cache does.
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Expression, Func<object>> _expressionCache = new();

        /// <summary>
        /// Maximum number of retries for transient failures. Default is 3.
        /// </summary>
        public static int MaxRetries { get; set; } = 3;

        /// <summary>
        /// Request timeout for Elasticsearch operations. Default is 60 seconds.
        /// </summary>
        public static TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(60);

        public static ElasticClient GetClient(Stores.Settings settings)
        {
            var settingsId = settings.GetId();
            return _clients.GetOrAdd(settingsId, id =>
            {
                var local = new Uri(settings.Location);
                var clientSettings = new ConnectionSettings(local)
                    .DisableDirectStreaming()
                    .MaximumRetries(MaxRetries)
                    .RequestTimeout(RequestTimeout);
                return new ElasticClient(clientSettings);
            });
        }

        /// <summary>
        /// Translates a STORE FILTER into a query, enforcing <b>CR-H047</b>: a filter that was supplied but
        /// cannot be translated must never silently widen to match-all.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <see cref="ParseExpression"/> returns <c>null</c> for any shape it cannot express — an
        /// unresolvable field, an unparseable operand, an unsupported node type. Assigning that straight to
        /// a request's <c>Query</c> produces a request with NO query, which ElasticSearch reads as
        /// match-all: a filtered / existence / permission check silently becomes a full-result set. On a
        /// <c>_delete_by_query</c> or <c>_update_by_query</c> the same null is far worse than a wrong read.
        /// </para>
        /// <para>
        /// The two meanings of "no rows" are deliberately kept apart, and only one of them is an error:
        /// a predicate that legitimately matches nothing (an empty or null collection in a
        /// <c>Contains</c>) is translated to an explicit <c>MatchNoneQuery</c> by
        /// <c>ParseContains</c> and passes through here untouched. Only "I could not express this" throws.
        /// </para>
        /// <para>
        /// A <c>null</c> <paramref name="filter"/> means no filter was supplied at all, which is a
        /// different thing again: it returns <c>null</c> so the caller can omit the query and read
        /// everything on purpose. Callers whose filter is mandatory — the destructive by-query paths —
        /// must use <see cref="ParseRequiredFilterQuery"/> instead.
        /// </para>
        /// </remarks>
        /// <exception cref="NotSupportedException">The filter was supplied but could not be translated.</exception>
        public static QueryBase? ParseFilterQuery<T>(Expression<Func<T, bool>>? filter, int? maxTermsCount = null)
        {
            if (filter == null)
            {
                return null;
            }

            var termsLimit = ResolveTermsLimit(maxTermsCount);
            QueryBase? query;
            try
            {
                query = Parse(filter, null, null, termsLimit);
            }
            catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
            {
                // SH-L143: cancellation and out-of-memory propagate as themselves; only a translation failure is "unsupported".
                throw new NotSupportedException(UntranslatableFilterMessage(filter), ex);
            }

            if (query == null)
            {
                throw new NotSupportedException(UntranslatableFilterMessage(filter));
            }

            return query;
        }

        /// <summary>
        /// <see cref="ParseFilterQuery{T}"/> for operations where the filter is MANDATORY — the
        /// destructive <c>_delete_by_query</c> / <c>_update_by_query</c> paths. A missing filter there
        /// would mean "every document in the index", which is never an acceptable default for a
        /// destructive operation, so it is rejected rather than translated.
        /// </summary>
        public static QueryBase ParseRequiredFilterQuery<T>(Expression<Func<T, bool>> filter, int? maxTermsCount = null)
        {
            if (filter == null)
            {
                throw new ArgumentNullException(
                    nameof(filter),
                    "A filter is required for a by-query delete/update: a missing filter would target every document in the index.");
            }

            return ParseFilterQuery(filter, maxTermsCount)!;
        }

        private static string UntranslatableFilterMessage(Expression filter)
            => $"The filter expression could not be translated to an ElasticSearch query: {Birko.Data.Expressions.ExpressionText.Redacted(filter)}. "
             + "Use a simpler filter (binary comparisons, && / ||, and the supported string/collection methods).";

        /// <param name="maxTermsCount">
        /// TASK-851: the <c>index.max_terms_count</c> of the index the query is for; <c>null</c> means <see cref="MaxTermsCount"/>.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxTermsCount"/> is less than 1.</exception>
        public static QueryBase? ParseExpression(Expression? expr = null, Type? exprType = null, string? fieldPrefix = null, int? maxTermsCount = null)
            => Parse(expr, exprType, fieldPrefix, ResolveTermsLimit(maxTermsCount));

        /// <summary>
        /// TASK-851: the terms limit one translation splits at, passed down the recursion rather than read from shared
        /// state. A store passes its index's limit; <c>null</c> falls back to <see cref="MaxTermsCount"/>.
        /// </summary>
        internal static int ResolveTermsLimit(int? maxTermsCount)
        {
            if (maxTermsCount == null)
            {
                return MaxTermsCount;
            }
            return maxTermsCount.Value >= 1
                ? maxTermsCount.Value
                : throw new ArgumentOutOfRangeException(nameof(maxTermsCount), maxTermsCount.Value, "MaxTermsCount must be at least 1.");
        }

        private static QueryBase? Parse(Expression? expr, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            return expr switch
            {
                null => null,
                LambdaExpression lambda => ParseLambda(lambda, fieldPrefix, termsLimit),
                BinaryExpression binary => ParseBinary(binary, exprType, fieldPrefix, termsLimit),
                MethodCallExpression method => ParseMethodCall(method, exprType, fieldPrefix, termsLimit),
                MemberExpression member => ParseMember(member, exprType, fieldPrefix),
                UnaryExpression unary => ParseUnary(unary, exprType, fieldPrefix, termsLimit),
                ConstantExpression constant => ParseConstant(constant),
                _ => null
            };
        }

        private static QueryBase? ParseLambda(LambdaExpression lambda, string? fieldPrefix, int termsLimit)
        {
            var type = lambda.Parameters.FirstOrDefault()?.Type;
            // Canonicalise once at the lambda boundary via the shared normalizer (Birko.Data.Core):
            // funcletize parameter-free subtrees and desugar boolean ternary (c ? t : f) and boolean
            // null-coalescing (a ?? b) into AND/OR/NOT, which the query builder below already handles.
            var body = Birko.Data.Expressions.ExpressionNormalizer.Normalize(lambda.Body) ?? lambda.Body;
            // TASK-867: an ordering against null is false in C#; it was refused here. Folded to that constant, which
            // ParsePredicate renders as match_none / match_all.
            body = Birko.Data.Expressions.NullOrderingFold.Fold(body)!;
            return ParsePredicate(body, type, fieldPrefix, termsLimit);
        }

        /// <summary>
        /// Parses an expression that appears in BOOLEAN (predicate) position — a lambda body, an operand of
        /// &amp;&amp; / || / &amp; / |, or the operand of !. Unlike <see cref="ParseExpression"/>, a bare
        /// boolean member (<c>x.IsActive</c>) becomes <c>IsActive == true</c> and a constant boolean
        /// (<c>x =&gt; true</c>) becomes a match-all / match-none query, rather than a value-carrying term.
        /// </summary>
        private static QueryBase? ParsePredicate(Expression expr, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            // Unwrap Convert(..., object) inserted by Func<T, object> filters.
            if (expr is UnaryExpression convert && convert.NodeType == ExpressionType.Convert)
                return ParsePredicate(convert.Operand, exprType, fieldPrefix, termsLimit);

            // Constant-foldable boolean predicate: x => true, x => false, closure bool, 1 < 2, etc.
            if (expr.Type == typeof(bool) && !ContainsParameter(expr))
            {
                if (EvaluateExpression(expr) is bool b)
                    return b ? new MatchAllQuery() : (QueryBase)new MatchNoneQuery();
            }

            // Bare boolean member of the parameter: x => x.IsActive → IsActive == true.
            if (expr is MemberExpression member && member.Type == typeof(bool)
                && exprType != null && IsDirectMemberOfParameter(member, exprType))
            {
                var name = StoredFieldName(member.Member, fieldPrefix);
                return name != null ? new TermQuery { Field = name, Value = true } : null;
            }

            // TASK-704: x => x.Flag.Value on a bool? member is Flag == true, as the bare member is. Without this it reached
            // ParseMember's nullable-Value branch (TASK-703), which answers with the FIELD alone for an operand, and a term
            // with no value is conditionless: dropped, it widened the query (rules 3 and 42).
            if (expr is MemberExpression nullableValue && nullableValue.Member.Name == "Value" && nullableValue.Type == typeof(bool)
                && nullableValue.Expression is MemberExpression flag && flag.Type == typeof(bool?)
                && exprType != null && IsDirectMemberOfParameter(flag, exprType))
            {
                var name = StoredFieldName(flag.Member, fieldPrefix);
                return name != null ? new TermQuery { Field = name, Value = true } : null;
            }

            return Parse(expr, exprType, fieldPrefix, termsLimit);
        }

        private static QueryBase? ParseBinary(BinaryExpression binary, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            switch (binary.NodeType)
            {
                // Short-circuit && and bitwise & on booleans both mean logical AND in a predicate.
                case ExpressionType.AndAlso:
                    return CombineBool(binary, isOr: false, exprType, fieldPrefix, termsLimit);
                case ExpressionType.And when binary.Type == typeof(bool):
                    return CombineBool(binary, isOr: false, exprType, fieldPrefix, termsLimit);
                // Short-circuit || and bitwise | on booleans both mean logical OR in a predicate.
                case ExpressionType.OrElse:
                    return CombineBool(binary, isOr: true, exprType, fieldPrefix, termsLimit);
                case ExpressionType.Or when binary.Type == typeof(bool):
                    return CombineBool(binary, isOr: true, exprType, fieldPrefix, termsLimit);
                default:
                    return ParseComparison(binary, exprType, fieldPrefix, termsLimit);
            }
        }

        /// <summary>
        /// Translates <c>&amp;&amp;</c> / <c>||</c> into a <c>bool</c> query.
        /// </summary>
        /// <remarks>
        /// <para><b>SH-H027 / TASK-308 — BOTH operands must translate, or neither does.</b> This used to
        /// add only the non-null translations and return null only when *both* were null, so a single
        /// untranslatable operand left a one-clause <c>bool</c> query and the other predicate simply
        /// vanished. Measured with <c>x.Text.Trim() == "a"</c> (pinned untranslatable by
        /// <c>FilterQueryGuardTests</c>): <c>untranslatable &amp;&amp; x.Count == 5</c> rendered
        /// <c>Bool(must=1)</c> and <c>untranslatable || x.Count == 5</c> rendered <c>Bool(should=1)</c>.
        /// The top-level guard (TASK-268) never fired on either, because the result is non-null.</para>
        /// <para><b>The two directions are wrong in opposite ways, which is why neither is tolerable.</b>
        /// Dropping a <b>conjunct widens</b> the match, so <c>_delete_by_query</c> destroys documents the
        /// caller excluded; dropping a <b>disjunct narrows</b> it, so a read silently misses rows. Returning
        /// null hands both cases to <see cref="ParseFilterQuery{T}"/>, which throws — the answer TASK-268
        /// already settled for a filter that cannot be expressed.</para>
        /// <para>Null here means <i>untranslatable</i> and nothing else: a predicate that legitimately
        /// matches nothing is a <see cref="MatchNoneQuery"/> (TASK-266), which is non-null and composes
        /// normally. So refusing on null cannot break an empty-collection filter.</para>
        /// </remarks>
        private static QueryBase? CombineBool(BinaryExpression binary, bool isOr, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            var leftQuery = ParsePredicate(binary.Left, exprType, fieldPrefix, termsLimit);
            var rightQuery = ParsePredicate(binary.Right, exprType, fieldPrefix, termsLimit);
            if (leftQuery == null || rightQuery == null)
                return null;
            var queries = new List<QueryContainer>(2) { new(leftQuery), new(rightQuery) };
            return isOr ? new BoolQuery { Should = queries } : new BoolQuery { Must = queries };
        }

        private static QueryBase? ParseComparison(BinaryExpression binary, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            // TASK-1025: a char is stored as text, and a range over text is not C#'s order by character code. Before, the
            // widened number (98 for 'b') was the range bound and the rows were wrong; an equality is narrowed to the
            // character by the normalizer and reaches the term query below.
            if (Birko.Data.Expressions.CharComparison.IsOrdering(binary))
                throw Birko.Data.Expressions.CharComparison.RefuseOrdering(binary, "Elasticsearch");

            // Value-expression operand — column arithmetic (x.A + x.B > 5), value null-coalescing
            // ((x.Score ?? 0) > 5) or a value-position ternary ((x.Vip ? x.A : x.B) > 5, i.e. CASE compared
            // to something). These cannot be expressed as a term/range query, so emit a Painless script
            // query instead. (Boolean-typed ?:/?? were already desugared to AND/OR by the normalizer.)
            if (IsScriptValueOperand(UnwrapConvertEs(binary.Left)) || IsScriptValueOperand(UnwrapConvertEs(binary.Right)))
                return BuildScriptComparison(binary, exprType, fieldPrefix);

            var left = Parse(binary.Left, exprType, fieldPrefix, termsLimit) as ITermQuery;
            var right = Parse(binary.Right, exprType, fieldPrefix, termsLimit) as ITermQuery;

            // SH-M126 (TASK-153): two fields. `x.A == x.B` took A as the field and no value, so it became the null
            // comparison: "A is missing", an unrelated set of documents. A term or range query compares a field
            // with a value; refused (null), which ParseFilterQuery turns into a throw.
            if (left?.Field != null && right?.Field != null)
                return null;

            var field = left?.Field ?? right?.Field;
            var value = right?.Value ?? left?.Value;

            // SH-M124 (TASK-153): a value on the LEFT (`18 > x.Age`) is `x.Age < 18`. The query is built field-first,
            // so the operator is mirrored, as the SQL translator does.
            var nodeType = binary.NodeType;
            if (left?.Field == null && right?.Field != null)
            {
                nodeType = nodeType switch
                {
                    ExpressionType.GreaterThan => ExpressionType.LessThan,
                    ExpressionType.GreaterThanOrEqual => ExpressionType.LessThanOrEqual,
                    ExpressionType.LessThan => ExpressionType.GreaterThan,
                    ExpressionType.LessThanOrEqual => ExpressionType.GreaterThanOrEqual,
                    _ => nodeType,
                };
            }

            // Handle null comparisons: Equal(member, null) → must_not exists, NotEqual(member, null) → exists
            if (field != null && value == null)
            {
                // TASK-644: a null value means either "the operand is null" or "the operand did not translate", and
                // only the first is a null comparison. `x.Text == x.Text.Trim()` and `x.Owner.Name == x.Text` ran as
                // "Text is missing". An operand that still refers to the parameter cannot be the null constant, so
                // it is refused (null, which ParseFilterQuery turns into a throw).
                var valueOperand = left?.Field != null ? binary.Right : binary.Left;
                if (ContainsParameter(valueOperand))
                    return null;

                return nodeType switch
                {
                    ExpressionType.Equal => new BoolQuery
                    {
                        MustNot = new QueryContainer[] { new ExistsQuery { Field = field } }
                    },
                    ExpressionType.NotEqual => new ExistsQuery { Field = field },
                    _ => null
                };
            }

            if (field == null || value == null)
                return null;

            // SH-H025 / TASK-308: an ordering comparison is routed by the value's TYPE, because a
            // NumericRangeQuery whose bound could not be produced is an UNBOUNDED range — it matches every
            // document that has the field. Measured before this: `x.Date > cutoff` rendered
            // NumericRangeQuery(gt=NULL, gte=NULL, lt=NULL, lte=NULL) and survived both ParseFilterQuery
            // and ParseRequiredFilterQuery untouched, so DeleteByQuery targeted the whole index on the most
            // ordinary shape a time-series filter has.
            if (nodeType is ExpressionType.GreaterThan or ExpressionType.GreaterThanOrEqual
                or ExpressionType.LessThan or ExpressionType.LessThanOrEqual)
            {
                return BuildRangeComparison(nodeType, field, value);
            }

            return nodeType switch
            {
                ExpressionType.Equal => new TermQuery { Field = field, Value = value },
                ExpressionType.NotEqual => new BoolQuery
                {
                    MustNot = new QueryContainer[] { new TermQuery { Field = field, Value = value } }
                },
                _ => null
            };
        }

        /// <summary>
        /// Builds the range query for <c>&gt;</c> / <c>&gt;=</c> / <c>&lt;</c> / <c>&lt;=</c>, choosing the
        /// query type from the value rather than forcing everything through <c>double</c>.
        /// </summary>
        /// <remarks>
        /// <para><b>Refusing outright was the wrong fix, and § TASK-281 is why.</b> The minimal reading of
        /// SH-H025 is "never emit a null bound", which would make every <c>DateTime</c> comparison
        /// untranslatable — and a date range is the single most common filter this store serves. NEST offers
        /// the mechanisms (<see cref="DateRangeQuery"/>, <see cref="TermRangeQuery"/>), so the defect is
        /// removed *and* the capability is gained instead of lost.</para>
        /// <para>A type this cannot express returns <c>null</c>, which
        /// <see cref="ParseFilterQuery{T}"/> turns into a throw. That is the honest answer for a
        /// <c>Guid</c> or a serialised object: an ordering over it has no meaning ElasticSearch could
        /// implement, and the previous behaviour — an unconstrained range — was a wrong answer rather than
        /// a limitation.</para>
        /// <para><b>A numeric string keeps working, deliberately.</b> <c>Convert.ToDouble("42")</c>
        /// succeeds, so a string field holding numbers still gets a numeric range as it always did; only a
        /// value that <i>cannot</i> convert now takes the term-range path. Both are asserted, because the
        /// two branches differ in the query type they emit and a later "simplification" collapsing them
        /// would change one of them silently.</para>
        /// </remarks>
        private static QueryBase? BuildRangeComparison(ExpressionType op, Field field, object value)
        {
            // A DateTimeOffset is the same kind of value as a DateTime — an instant — and the framework
            // already normalises one to UTC when it stores it (TASK-263's [UtcField] contract). Included
            // rather than refused because it has an obvious correct answer, and refusing it would have
            // turned a shape that "worked" (wrongly, as an unbounded range) into a hard error for no gain.
            if (value is DateTimeOffset dto)
            {
                value = dto.UtcDateTime;
            }

            if (value is DateTime dt)
            {
                return op switch
                {
                    ExpressionType.GreaterThan => new DateRangeQuery { Field = field, GreaterThan = dt },
                    ExpressionType.GreaterThanOrEqual => new DateRangeQuery { Field = field, GreaterThanOrEqualTo = dt },
                    ExpressionType.LessThan => new DateRangeQuery { Field = field, LessThan = dt },
                    _ => new DateRangeQuery { Field = field, LessThanOrEqualTo = dt },
                };
            }

            var doubleValue = TryConvertToDouble(value);
            if (doubleValue.HasValue)
            {
                return op switch
                {
                    ExpressionType.GreaterThan => new NumericRangeQuery { Field = field, GreaterThan = doubleValue },
                    ExpressionType.GreaterThanOrEqual => new NumericRangeQuery { Field = field, GreaterThanOrEqualTo = doubleValue },
                    ExpressionType.LessThan => new NumericRangeQuery { Field = field, LessThan = doubleValue },
                    _ => new NumericRangeQuery { Field = field, LessThanOrEqualTo = doubleValue },
                };
            }

            // Not expressible as any range ElasticSearch offers — refuse rather than emit an unbounded one.
            // Reached by TimeSpan and by a custom IComparable: `Convert.ToDouble` throws for both and there
            // is no range query whose bound they could fill. Previously each produced an unconstrained
            // NumericRangeQuery, i.e. a wrong answer where this is a reported limitation.
            //
            // ⚠ No TermRangeQuery arm, deliberately: a *string* value cannot reach an ordering comparison
            // from C# at all — `string` has no `>` operator, so `ParseComparison` never sees one. An arm for
            // it would be unreachable code advertising a capability nobody can call (§ TASK-263: record a
            // gap that is a decision, so it does not read as an oversight). If a caller ever needs a
            // lexical range it has to arrive through a new API, not through this switch.
            return null;
        }

        private static double? TryConvertToDouble(object value)
        {
            if (value == null)
                return null;

            try
            {
                return Convert.ToDouble(value);
            }
            catch (InvalidCastException)
            {
                return null;
            }
            catch (FormatException)
            {
                return null;
            }
            catch (OverflowException)
            {
                return null;
            }
        }

        // ---- Painless script queries for value-expression operands (arithmetic / value-?? / value-CASE) ----

        private static Expression UnwrapConvertEs(Expression expr)
            => expr is UnaryExpression u && u.NodeType is ExpressionType.Convert or ExpressionType.ConvertChecked
                ? UnwrapConvertEs(u.Operand)
                : expr;

        private static bool IsArithmeticEs(ExpressionType type)
            => type is ExpressionType.Add or ExpressionType.AddChecked
                or ExpressionType.Subtract or ExpressionType.SubtractChecked
                or ExpressionType.Multiply or ExpressionType.MultiplyChecked
                or ExpressionType.Divide or ExpressionType.Modulo;

        /// <summary>True for an operand ES must render as a Painless value: arithmetic, coalescing, or a ternary.</summary>
        private static bool IsScriptValueOperand(Expression expr)
            => (expr is BinaryExpression b && (IsArithmeticEs(b.NodeType) || b.NodeType == ExpressionType.Coalesce))
                || expr is ConditionalExpression;

        private static bool IsNumericTypeEs(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            return Type.GetTypeCode(type) is TypeCode.Byte or TypeCode.SByte
                or TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32
                or TypeCode.Int64 or TypeCode.UInt64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal;
        }

        private static string? ScriptComparisonOperator(ExpressionType type) => type switch
        {
            ExpressionType.Equal => "==",
            ExpressionType.NotEqual => "!=",
            ExpressionType.LessThan => "<",
            ExpressionType.LessThanOrEqual => "<=",
            ExpressionType.GreaterThan => ">",
            ExpressionType.GreaterThanOrEqual => ">=",
            _ => null,
        };

        /// <summary>
        /// Builds a Painless <see cref="ScriptQuery"/> for a comparison whose operand(s) are value-expressions.
        /// Fields accessed outside a coalesce are collected and guarded with an existence precondition so a
        /// missing/null field yields <c>false</c> (matching C# null-propagation → the doc is excluded) instead
        /// of a Painless runtime error. Throws <see cref="NotSupportedException"/> for anything it cannot
        /// faithfully script, rather than silently dropping the filter.
        /// </summary>
        private static QueryBase? BuildScriptComparison(BinaryExpression binary, Type? exprType, string? fieldPrefix)
        {
            var op = ScriptComparisonOperator(binary.NodeType);
            if (op == null)
                throw new NotSupportedException($"Cannot script comparison operator {binary.NodeType} for ElasticSearch.");

            var required = new HashSet<string>();
            var leftScript = ScriptValue(binary.Left, exprType, fieldPrefix, required);
            var rightScript = ScriptValue(binary.Right, exprType, fieldPrefix, required);

            var body = $"({leftScript} {op} {rightScript})";
            var script = required.Count == 0
                ? body
                : $"({string.Join(" && ", required.Select(f => $"doc['{f}'].size() > 0"))}) ? {body} : false";

            return new ScriptQuery { Script = new InlineScript(script) };
        }

        private static string ScriptValue(Expression expr, Type? exprType, string? fieldPrefix, HashSet<string> required)
        {
            expr = UnwrapConvertEs(expr);
            switch (expr)
            {
                case ConditionalExpression cond:
                    return $"({ScriptBool(cond.Test, exprType, fieldPrefix, required)} ? "
                        + $"{ScriptValue(cond.IfTrue, exprType, fieldPrefix, required)} : "
                        + $"{ScriptValue(cond.IfFalse, exprType, fieldPrefix, required)})";
                case BinaryExpression b when IsArithmeticEs(b.NodeType):
                {
                    var op = b.NodeType switch
                    {
                        ExpressionType.Add or ExpressionType.AddChecked => "+",
                        ExpressionType.Subtract or ExpressionType.SubtractChecked => "-",
                        ExpressionType.Multiply or ExpressionType.MultiplyChecked => "*",
                        ExpressionType.Divide => "/",
                        ExpressionType.Modulo => "%",
                        _ => throw new NotSupportedException($"Unsupported arithmetic operator {b.NodeType}"),
                    };
                    return $"({ScriptValue(b.Left, exprType, fieldPrefix, required)} {op} {ScriptValue(b.Right, exprType, fieldPrefix, required)})";
                }
                case BinaryExpression b when b.NodeType == ExpressionType.Coalesce:
                {
                    // a ?? c — a's absence is handled here, so it is NOT added to the required-existence guard.
                    var inner = UnwrapConvertEs(b.Left);
                    if (inner is MemberExpression cm && TryScriptFieldName(cm, exprType, fieldPrefix, out var cfield))
                    {
                        var fallback = ScriptValue(b.Right, exprType, fieldPrefix, required);
                        return $"(doc['{cfield}'].size() == 0 ? {fallback} : doc['{cfield}'].value)";
                    }
                    if (!ContainsParameter(inner))
                    {
                        var lv = EvaluateExpression(inner);
                        return lv != null ? ScriptConstant(lv) : ScriptValue(b.Right, exprType, fieldPrefix, required);
                    }
                    throw new NotSupportedException("ElasticSearch script coalescing supports only `field ?? value`.");
                }
                case MemberExpression valueMember when valueMember.Member.Name == "Value"
                    && valueMember.Member.ReflectedType != null
                    && Nullable.GetUnderlyingType(valueMember.Member.ReflectedType) != null
                    && valueMember.Expression is MemberExpression innerNullable:
                    return ScriptValue(innerNullable, exprType, fieldPrefix, required);
                case MemberExpression m when TryScriptFieldName(m, exprType, fieldPrefix, out var field):
                    required.Add(field);
                    return $"doc['{field}'].value";
                default:
                    if (!ContainsParameter(expr))
                        return ScriptConstant(EvaluateExpression(expr));
                    throw new NotSupportedException($"Cannot translate operand '{Birko.Data.Expressions.ExpressionText.Redacted(expr)}' into an ElasticSearch script value.");
            }
        }

        private static string ScriptBool(Expression expr, Type? exprType, string? fieldPrefix, HashSet<string> required)
        {
            expr = UnwrapConvertEs(expr);
            switch (expr)
            {
                case UnaryExpression u when u.NodeType == ExpressionType.Not:
                    return $"(!{ScriptBool(u.Operand, exprType, fieldPrefix, required)})";
                case BinaryExpression b when b.NodeType is ExpressionType.AndAlso or ExpressionType.And:
                    return $"({ScriptBool(b.Left, exprType, fieldPrefix, required)} && {ScriptBool(b.Right, exprType, fieldPrefix, required)})";
                case BinaryExpression b when b.NodeType is ExpressionType.OrElse or ExpressionType.Or:
                    return $"({ScriptBool(b.Left, exprType, fieldPrefix, required)} || {ScriptBool(b.Right, exprType, fieldPrefix, required)})";
                case BinaryExpression b when b.NodeType is ExpressionType.Equal or ExpressionType.NotEqual
                        && (IsNullConstantEs(b.Left) || IsNullConstantEs(b.Right)):
                {
                    var operand = UnwrapConvertEs(IsNullConstantEs(b.Right) ? b.Left : b.Right);
                    if (operand is MemberExpression nm && TryScriptFieldName(nm, exprType, fieldPrefix, out var nfield))
                        return b.NodeType == ExpressionType.Equal ? $"(doc['{nfield}'].size() == 0)" : $"(doc['{nfield}'].size() > 0)";
                    throw new NotSupportedException("ElasticSearch script null-check supports only a direct field.");
                }
                case BinaryExpression b when ScriptComparisonOperator(b.NodeType) is string cop:
                    return $"({ScriptValue(b.Left, exprType, fieldPrefix, required)} {cop} {ScriptValue(b.Right, exprType, fieldPrefix, required)})";
                case MemberExpression m when TryScriptFieldName(m, exprType, fieldPrefix, out var field)
                        && (Nullable.GetUnderlyingType(m.Type) ?? m.Type) == typeof(bool):
                    required.Add(field);
                    return $"doc['{field}'].value";
                default:
                    if (!ContainsParameter(expr) && EvaluateExpression(expr) is bool cb)
                        return cb ? "true" : "false";
                    throw new NotSupportedException($"Cannot translate boolean sub-expression '{Birko.Data.Expressions.ExpressionText.Redacted(expr)}' into an ElasticSearch script.");
            }
        }

        private static bool IsNullConstantEs(Expression expr)
            => UnwrapConvertEs(expr) is ConstantExpression c && c.Value == null;

        private static bool TryScriptFieldName(MemberExpression member, Type? exprType, string? fieldPrefix, out string field)
        {
            field = string.Empty;
            if (exprType == null || !IsDirectMemberOfParameter(member, exprType))
                return false;
            var name = ExactFieldName(member.Member, member.Type, fieldPrefix);
            if (name == null)
                return false;
            field = name;
            return true;
        }

        private static string ScriptConstant(object? value)
        {
            switch (value)
            {
                case null:
                    return "null";
                case bool b:
                    return b ? "true" : "false";
                case string s:
                    return "'" + s.Replace("\\", "\\\\").Replace("'", "\\'") + "'";
                case Enum e:
                    return Convert.ToInt64(e, System.Globalization.CultureInfo.InvariantCulture)
                        .ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            if (IsNumericTypeEs(value.GetType()))
                return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)!;
            throw new NotSupportedException($"Cannot inline a constant of type {value.GetType()} into an ElasticSearch script.");
        }

        private static QueryBase? ParseMethodCall(MethodCallExpression call, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            return call.Method.Name switch
            {
                "Property" when call.Arguments.LastOrDefault() is ConstantExpression propName =>
                    new TermQuery { Field = FormatFieldName(propName.Value as string, fieldPrefix) },

                "IsNullOrEmpty" =>
                    ParseIsNullOrEmpty(call, exprType, fieldPrefix, termsLimit),

                "StartsWith" =>
                    ParseStartsWith(call, exprType, fieldPrefix, termsLimit),

                "EndsWith" =>
                    ParseEndsWith(call, exprType, fieldPrefix, termsLimit),

                "Contains" =>
                    ParseContains(call, exprType, fieldPrefix, termsLimit),

                "MultiMatch" =>
                    ParseMultiMatch(call, exprType, fieldPrefix, termsLimit),

                // TASK-915: a rule Like with an interior '%' (RuleLikePattern.Matches) as a regexp over C#'s case classes; Lucene
                // anchors the whole term and its '.' matches any character.
                "Matches" when Birko.Data.Text.LikePatternRegex.IsPatternMatch(call) =>
                    ParsePatternMatch(call, exprType, fieldPrefix, termsLimit),

                // TASK-1159: string.Equals(column, value, comparison).
                "Equals" when call.Method.DeclaringType == typeof(string) && call.Method.IsStatic && call.Arguments.Count == 3 =>
                    ParseStringEquals(call, exprType, fieldPrefix, termsLimit),

                "Any" =>
                    ParseAny(call, exprType, fieldPrefix, termsLimit),

                // Case-normalising calls have no term/keyword ES equivalent; treat them as transparent so the
                // wrapped column still resolves (case-sensitivity is delegated to the field's analyzer).
                "ToLower" or "ToLowerInvariant" or "ToUpper" or "ToUpperInvariant" =>
                    Parse(call.Object, exprType, fieldPrefix, termsLimit),

                _ => ParseConstantCall(call)
            };
        }

        private static QueryBase? ParseConstantCall(MethodCallExpression call)
        {
            var value = EvaluateExpression(call);
            return value != null ? new TermQuery { Value = value } : null;
        }

        private static QueryBase? ParseIsNullOrEmpty(MethodCallExpression call, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            var field = Parse(call.Arguments.First(), exprType, fieldPrefix, termsLimit) as ITermQuery;
            if (field?.Field == null)
                return null;

            // SH-M141 (TASK-153): `MustNot wildcard *` excluded an indexed "" too, because `*` matches zero
            // characters, so it meant "missing", not "null or empty". Missing, or exactly "".
            return new BoolQuery
            {
                Should = new[]
                {
                    new QueryContainer(new BoolQuery { MustNot = new[] { new QueryContainer(new ExistsQuery { Field = field.Field }) } }),
                    // IsVerbatim: NEST drops a term on "" as "conditionless", which would leave only the missing half.
                    new QueryContainer(new TermQuery { Field = field.Field, Value = string.Empty, IsVerbatim = true }),
                },
                MinimumShouldMatch = 1,
            };
        }

        /// <summary>
        /// Escapes the three characters a NEST <see cref="WildcardQuery"/> value treats as syntax.
        /// </summary>
        /// <remarks>
        /// <b>TASK-308.</b> One producer for the two sinks that build a wildcard pattern from caller text
        /// (<c>Contains</c>, <c>EndsWith</c>). The list is complete rather than defensive: a wildcard value
        /// is not parsed as a query expression, so <c>*</c>, <c>?</c> and the escape character itself are
        /// the whole grammar — which is exactly why SH-H028's fix moves <c>Contains</c> onto this query type
        /// instead of escaping <c>query_string</c>'s far larger metacharacter set. <c>StartsWith</c> needs
        /// nothing: <see cref="PrefixQuery"/> takes a literal prefix and has no pattern syntax at all.
        /// </remarks>
        internal static string EscapeWildcardValue(string value)
            => value
                .Replace("\\", "\\\\")
                .Replace("*", "\\*")
                .Replace("?", "\\?");

        /// <summary>
        /// TASK-1159: whether a string method's explicit comparison is <see cref="StringComparison.OrdinalIgnoreCase"/>. The
        /// comparison was ignored, so <c>StartsWith("b", OrdinalIgnoreCase)</c> matched only <c>b</c> (measured: a prefix or
        /// wildcard query on the keyword field is exact). No argument and <see cref="StringComparison.Ordinal"/> keep the exact
        /// query; any other comparison (a culture's) has no form here and is refused by name.
        /// </summary>
        private static bool IgnoresCase(MethodCallExpression call)
        {
            var argument = call.Arguments.FirstOrDefault(a => a.Type == typeof(StringComparison));
            if (argument == null) return false;
            var comparison = (StringComparison)EvaluateExpression(argument)!;
            return comparison switch
            {
                StringComparison.Ordinal => false,
                StringComparison.OrdinalIgnoreCase => true,
                _ => throw new NotSupportedException(
                    $"Cannot translate String.{call.Method.Name} with StringComparison.{comparison} to an Elasticsearch query: only "
                    + "Ordinal and OrdinalIgnoreCase match exactly what C# matches. Compare in memory."),
            };
        }

        /// <summary>
        /// TASK-1159: a <c>regexp</c> query on <paramref name="field"/> (the keyword field) matching what C#'s
        /// <c>OrdinalIgnoreCase</c> matches: each character of <paramref name="term"/> as the bracket class of its C# case variants
        /// (<see cref="Birko.Data.Text.OrdinalCaseClasses"/>, the producer SQL uses), every other character backslash-escaped,
        /// <c>.*</c> before / after as the method needs (Lucene's regexp is anchored to the whole term, and its <c>.</c> matches
        /// any character). Exact by construction, as TASK-869's SQL form; Elasticsearch's own case folding is not C#'s.
        /// </summary>
        private static QueryBase CaseClassRegexp(Field field, string term, bool anyBefore, bool anyAfter)
        {
            static string Escape(string text)
            {
                var sb = new System.Text.StringBuilder();
                foreach (var c in text)
                {
                    if (!char.IsLetterOrDigit(c) && !char.IsSurrogate(c)) sb.Append('\\');
                    sb.Append(c);
                }
                return sb.ToString();
            }
            var pattern = new System.Text.StringBuilder();
            if (anyBefore) pattern.Append(".*");
            foreach (var (text, variants) in Birko.Data.Text.OrdinalCaseClasses.Elements(term))
            {
                if (variants == null) { pattern.Append(Escape(text)); continue; }
                pattern.Append('[');
                foreach (var variant in variants) pattern.Append(Escape(variant));
                pattern.Append(']');
            }
            if (anyAfter) pattern.Append(".*");
            return new RegexpQuery { Field = field, Value = pattern.ToString() };
        }

        /// <summary>TASK-915: <c>RuleLikePattern.Matches(field, "pattern")</c> as a <c>regexp</c> on the keyword field.</summary>
        private static QueryBase ParsePatternMatch(MethodCallExpression call, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            var field = Parse(call.Arguments[0], exprType, fieldPrefix, termsLimit) as ITermQuery;
            if (field?.Field == null || EvaluateExpression(call.Arguments[1]) is not string { Length: > 0 } pattern)
                throw new NotSupportedException(
                    "Cannot translate RuleLikePattern.Matches to an Elasticsearch query unless it matches a field against a constant, "
                    + "non-empty pattern. Compare in memory.");
            return new RegexpQuery { Field = field.Field, Value = Birko.Data.Text.LikePatternRegex.Build(pattern, "", "", ".*") };
        }

        /// <summary>TASK-1159: <c>string.Equals(column, value, comparison)</c>: a term query (Ordinal) or the case-class regexp.</summary>
        private static QueryBase? ParseStringEquals(MethodCallExpression call, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            var field = Parse(call.Arguments[0], exprType, fieldPrefix, termsLimit) as ITermQuery;
            var value = Parse(call.Arguments[1], exprType, fieldPrefix, termsLimit) as ITermQuery;
            if (field?.Field == null || value?.Value is not string text)
                throw new NotSupportedException(
                    "Cannot translate String.Equals with a StringComparison to an Elasticsearch query unless it compares a field with a "
                    + "string value. Compare in memory.");
            return IgnoresCase(call)
                ? CaseClassRegexp(field.Field, text, anyBefore: false, anyAfter: false)
                : new TermQuery { Field = field.Field, Value = text };
        }

        private static QueryBase? ParseStartsWith(MethodCallExpression call, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            var swField = Parse(call.Object, exprType, fieldPrefix, termsLimit) as ITermQuery;
            var swVal = Parse(call.Arguments.First(), exprType, fieldPrefix, termsLimit) as ITermQuery;

            if (swField?.Field == null || swVal?.Value == null)
                return null;

            if (IgnoresCase(call)) return CaseClassRegexp(swField.Field, (string)swVal.Value, anyBefore: false, anyAfter: true);   // TASK-1159
            return new PrefixQuery { Field = swField.Field, Value = swVal.Value };
        }

        private static QueryBase? ParseEndsWith(MethodCallExpression call, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            var ewField = Parse(call.Object, exprType, fieldPrefix, termsLimit) as ITermQuery;
            var ewVal = Parse(call.Arguments.First(), exprType, fieldPrefix, termsLimit) as ITermQuery;

            if (ewField?.Field == null || ewVal?.Value == null)
                return null;
            if (IgnoresCase(call)) return CaseClassRegexp(ewField.Field, (string)ewVal.Value, anyBefore: true, anyAfter: false);   // TASK-1159

            // "ends with x" has no dedicated ES query; a leading-wildcard match is the equivalent of SQL LIKE '%x'.
            // TASK-308: escaped on the same terms as Contains — § Conventions' "guard the whole verb family
            // or none of it". A `*` inside the caller's value is a metacharacter here, so an unescaped
            // `EndsWith("a*b")` matched more than it was asked for; narrower than SH-H028 (wildcards only,
            // not field access) and the same one-line containment.
            return new WildcardQuery { Field = ewField.Field, Value = "*" + EscapeWildcardValue((string)ewVal.Value) };
        }

        private static QueryBase? ParseContains(MethodCallExpression call, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            // String.Contains(substring) → substring match (mirrors SQL LIKE '%x%').
            if (call.Method.DeclaringType == typeof(string))
            {
                var cField = Parse(call.Object, exprType, fieldPrefix, termsLimit) as ITermQuery;
                var cVal = Parse(call.Arguments.First(), exprType, fieldPrefix, termsLimit) as ITermQuery;

                if (cField?.Field == null || cVal?.Value == null)
                    return null;
                if (IgnoresCase(call)) return CaseClassRegexp(cField.Field, (string)cVal.Value, anyBefore: true, anyAfter: true);   // TASK-1159

                // SH-H028 / TASK-308: this used to be
                // `new QueryStringQuery { DefaultField = ..., Query = (string)cVal.Value }`, i.e. the
                // caller's search term interpolated into Lucene's QUERY GRAMMAR. Measured, with the field
                // resolving to `text.keyword`: `secretField:*` rendered `query=<<secretField:*>>` and
                // `* OR Count:5` rendered verbatim too, so a search box could read fields the predicate
                // never mentioned; `unbalanced(` became a parse failure rather than a no-match.
                //
                // A WildcardQuery is the containment, not an escape of the old one: its value has no
                // grammar beyond `*` and `?`, so escaping those three characters is TOTAL rather than a
                // blacklist. It is also what Contains was documented to mean — a substring match, mirroring
                // SQL LIKE '%x%' — which query_string over a keyword field never did.
                return new WildcardQuery
                {
                    Field = cField.Field,
                    Value = "*" + EscapeWildcardValue((string)cVal.Value) + "*",
                };
            }

            // Collection.Contains(...) — either constCollection.Contains(x.Member) (the IN pattern) or
            // x.ArrayMember.Contains(constValue) (array membership). The field is the parameter-bound operand;
            // the other operand supplies the value(s).
            Expression? a = call.Object;
            Expression? b;
            if (a != null)
            {
                // instance form: a.Contains(b)
                b = call.Arguments.FirstOrDefault();
            }
            else
            {
                // static Enumerable.Contains(source, item)
                a = call.Arguments.ElementAtOrDefault(0);
                b = call.Arguments.ElementAtOrDefault(1);
            }
            if (a == null || b == null)
                return null;

            Expression fieldExpr, valueExpr;
            if (ContainsParameter(a) && !ContainsParameter(b)) { fieldExpr = a; valueExpr = b; }
            else if (ContainsParameter(b) && !ContainsParameter(a)) { fieldExpr = b; valueExpr = a; }
            else return null;

            var fieldQuery = Parse(fieldExpr, exprType, fieldPrefix, termsLimit) as ITermQuery;
            if (fieldQuery?.Field == null)
                return null;

            var value = EvaluateExpression(valueExpr);
            if (value == null)
            {
                // A NULL collection is the same case as an empty one: `null.Contains(x)` matches nothing,
                // as does `x.Tags.Contains(null)`. Returning null dropped the clause and widened the query
                // (see the MatchNone note below) — the identical defect, one branch earlier, reachable
                // whenever the collection variable is null rather than empty.
                return new MatchNoneQuery();
            }

            // A collection value → terms query (IN); a scalar → single term (array membership).
            if (value is System.Collections.IEnumerable enumerable && value is not string)
            {
                var terms = enumerable.Cast<object>().Where(v => v != null).ToArray();
                if (terms.Length > 0)
                    return TermsWithin(fieldQuery.Field, terms, termsLimit);

                // EMPTY collection → matches NOTHING. Returning null here was a silent-wrong-rows bug:
                // null means "no query produced", and CombineBool DROPS null sub-queries, so
                // `ids.Contains(x.F) && x.Status == active` with an empty `ids` collapsed to
                // `x.Status == active` — the membership filter vanished and the query returned everything
                // matching the remaining clauses. An empty `ids` is a normal outcome of the canonical
                // batch pattern (fetch parents, then filter children by their ids), so this was reachable
                // from ordinary code. `MatchNoneQuery` states "matches nothing" explicitly and survives
                // clause combination. Negation needs no special case: ParseNot wraps this in MustNot, and
                // "must not match nothing" is every document — the correct reading of an empty NOT IN.
                // (SQL had the same defect with a milder outcome — see Birko.Data.SQL 0801738, which
                // renders `1 = 0` / `1 = 1` for the same reason.)
                return new MatchNoneQuery();
            }

            return new TermQuery { Field = fieldQuery.Field, Value = value };
        }

        /// <summary>
        /// TASK-835: one terms query when <paramref name="terms"/> fits in <paramref name="limit"/>; past it, a bool
        /// <c>should</c> (minimum 1) of terms queries of at most <paramref name="limit"/> terms each, in order.
        /// </summary>
        internal static QueryBase TermsWithin(Field field, object[] terms, int limit)
        {
            if (terms.Length <= limit)
                return new TermsQuery { Field = field, Terms = terms };

            var parts = new List<QueryContainer>((terms.Length + limit - 1) / limit);
            for (var start = 0; start < terms.Length; start += limit)
            {
                var chunk = terms.AsSpan(start, Math.Min(limit, terms.Length - start)).ToArray();
                parts.Add(new QueryContainer(new TermsQuery { Field = field, Terms = chunk }));
            }

            return new BoolQuery { Should = parts, MinimumShouldMatch = 1 };
        }

        private static QueryBase? ParseMultiMatch(MethodCallExpression call, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            var mmVal = Parse(call.Arguments.Last(), exprType, fieldPrefix, termsLimit) as ITermQuery;
            if (mmVal?.Value == null)
                return null;

            var fields = (call.Arguments.First() as NewArrayExpression)?.Expressions
                .Select(m => (Parse(m, exprType, fieldPrefix, termsLimit) as ITermQuery)?.Field)
                .Where(f => f != null)
                .ToArray();

            if (fields == null || fields.Length == 0)
                return null;

            return new MultiMatchQuery { Query = (string)mmVal.Value, Fields = fields };
        }

        private static QueryBase? ParseAny(MethodCallExpression call, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            var anyField = Parse(call.Arguments.First(), exprType, fieldPrefix, termsLimit) as ITermQuery;
            if (anyField?.Field == null)
                return null;

            // SH-M143 (TASK-153): `x.Lines.Any()` has one argument, so First and Last were the same node and the
            // "predicate" was a term query with no value. With no predicate, any nested document matches.
            if (call.Arguments.Count == 1)
                return new NestedQuery { Path = anyField.Field, Query = new MatchAllQuery() };

            var query = Parse(call.Arguments.Last(), exprType, anyField.Field.Name, termsLimit);
            if (query == null)
                return null;

            return new NestedQuery
            {
                Path = anyField.Field,
                Query = query
            };
        }

        private static QueryBase? ParseMember(MemberExpression member, Type? exprType, string? fieldPrefix)
        {
            // Nullable HasValue access: x.NullableProp.HasValue → exists query (IS NOT NULL)
            if (member.Member.Name == "HasValue"
                && member.Expression is MemberExpression hasValueInner
                && member.Member.ReflectedType != null
                && Nullable.GetUnderlyingType(member.Member.ReflectedType) != null
                && exprType != null && IsDirectMemberOfParameter(hasValueInner, exprType))
            {
                var name = StoredFieldName(hasValueInner.Member, fieldPrefix);
                return name != null ? new ExistsQuery { Field = name } : null;
            }

            // TASK-703: x.NullableProp.Value is the property itself, as the field of a term or a terms query. The
            // localized filters render `x.Guid != null && guids.Contains(x.Guid.Value)`, which this refused, so every
            // filter on a translated field threw on ElasticSearch.
            if (member.Member.Name == "Value"
                && member.Expression is MemberExpression valueInner
                && member.Member.ReflectedType != null
                && Nullable.GetUnderlyingType(member.Member.ReflectedType) != null
                && exprType != null && IsDirectMemberOfParameter(valueInner, exprType))
            {
                var name = ExactFieldName(valueInner.Member, valueInner.Type, fieldPrefix);
                return name != null ? new TermQuery { Field = name } : null;
            }

            // Direct member access (e.g., x => x.Name)
            if (exprType != null && IsDirectMemberOfParameter(member, exprType))
            {
                var name = ExactFieldName(member.Member, member.Type, fieldPrefix);
                return name != null ? new TermQuery { Field = name } : null;
            }

            // Constant, closure, or non-parameter member access — evaluate as value
            if (!ContainsParameter(member))
            {
                var value = EvaluateExpression(member);
                return value != null ? new TermQuery { Value = value } : null;
            }

            // SH-M142 (TASK-153): a parameter-bound member that is not a direct member (`x.Sub.Prop`) used to recurse
            // to `x.Sub` and answer with the PARENT's field, so `x.Sub.Prop == 1` ran as `sub == 1`. Refused.
            return null;
        }

        private static QueryBase? ParseUnary(UnaryExpression unary, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            return unary.NodeType switch
            {
                ExpressionType.Convert => Parse(unary.Operand, exprType, fieldPrefix, termsLimit),
                ExpressionType.Not => ParseNot(unary, exprType, fieldPrefix, termsLimit),
                _ => null
            };
        }

        private static QueryBase? ParseNot(UnaryExpression unary, Type? exprType, string? fieldPrefix, int termsLimit)
        {
            var operandQuery = ParsePredicate(unary.Operand, exprType, fieldPrefix, termsLimit);
            if (operandQuery == null)
                return null;

            return new BoolQuery
            {
                MustNot = new QueryContainer[] { new(operandQuery) }
            };
        }

        private static QueryBase? ParseConstant(ConstantExpression constant)
        {
            return constant.Value != null ? new TermQuery { Value = constant.Value } : null;
        }

        private static bool IsDirectMemberOfParameter(MemberExpression member, Type type)
        {
            return type != null &&
                   member.Member.ReflectedType != null &&
                   member.Member.ReflectedType.IsAssignableFrom(type) &&
                   member.Expression != null &&
                   (member.Expression.NodeType == ExpressionType.Parameter ||
                    member.Expression.NodeType == ExpressionType.TypeAs ||
                    (member.Expression is UnaryExpression conv
                        && conv.NodeType == ExpressionType.Convert
                        && conv.Operand.NodeType == ExpressionType.Parameter));
        }

        /// <summary>
        /// The sort clauses for <paramref name="orderBy"/>, each naming the field its member is stored under.
        /// </summary>
        /// <remarks>
        /// TASK-615. <see cref="Birko.Data.Stores.OrderByField.PropertyName"/> is the CLR member name (<c>UpdatedAt</c>),
        /// and NEST stores the document as <c>updatedAt</c>, so sending it verbatim was a 400 ("No mapping found for
        /// [UpdatedAt] in order to sort on") on every <c>orderBy</c>. A string member sorts on its keyword form, through
        /// the same <see cref="ExactFieldName"/> the filter translator uses: ES cannot sort on <c>text</c>.
        /// A key may be the member name or its stored field name, as in SQL's <c>ResolveOrderFields</c>. Anything else
        /// is refused here rather than sent as a sort on a field the index does not have.
        /// </remarks>
        /// <exception cref="ArgumentException">A key names no member of <typeparamref name="T"/>.</exception>
        /// <exception cref="NotSupportedException">A key names a string member with no keyword form.</exception>
        public static IList<ISort> Sorts<T>(Birko.Data.Stores.OrderBy<T> orderBy)
        {
            if (orderBy == null) throw new ArgumentNullException(nameof(orderBy));

            var sorts = new List<ISort>(orderBy.Fields.Count);
            foreach (var field in orderBy.Fields)
            {
                var member = ResolveMember(typeof(T), field.PropertyName, "Sort key");
                sorts.Add(new FieldSort
                {
                    Field = ExactFieldName(member, member.PropertyType, null),
                    Order = field.Descending ? SortOrder.Descending : SortOrder.Ascending,
                    // TASK-1158 (the user's decision): a missing value (null) sorts where C# puts it, first ascending and last
                    // descending; Elasticsearch puts it last either way (measured).
                    Missing = field.Descending ? "_last" : "_first",
                });
            }
            return sorts;
        }

        /// <summary>
        /// The property of <paramref name="type"/> a caller's name means: the property name, else its stored field name,
        /// else the one property whose name matches ignoring case. Sorts and store aggregates (TASK-878) resolve through it.
        /// </summary>
        /// <exception cref="ArgumentException">The name resolves to no property; <paramref name="role"/> opens the message.</exception>
        internal static PropertyInfo ResolveMember(Type type, string key, string role)
        {
            var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            var match = properties.FirstOrDefault(p => p.Name == key)
                ?? properties.FirstOrDefault(p => StoredFieldName(p, null) == key);
            if (match == null)
            {
                var folded = properties.Where(p => string.Equals(p.Name, key, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (folded.Length == 1)
                    match = folded[0];
            }
            return match ?? throw new ArgumentException(
                $"{role} '{key}' does not resolve to a property of {type.Name}. Name a property or its stored field name.",
                nameof(key));
        }

        /// <summary>
        /// The field <paramref name="member"/> is stored under: the <c>Name</c> its NEST mapping attribute declares,
        /// else NEST's default camelCase inference. The one producer every member-to-field translation shares.
        /// </summary>
        internal static string? StoredFieldName(MemberInfo member, string? prefix)
        {
            var declared = member.GetCustomAttribute<ElasticsearchPropertyAttributeBase>(inherit: true)?.Name
                ?? member.GetCustomAttribute<PropertyNameAttribute>(inherit: true)?.Name;
            if (string.IsNullOrEmpty(declared))
                return FormatFieldName(member.Name, prefix);
            return string.IsNullOrEmpty(prefix) ? declared : $"{prefix}.{declared}";
        }

        /// <summary>
        /// The field an exact match (term, wildcard, doc value) on <paramref name="member"/> must target.
        /// </summary>
        /// <remarks>
        /// ⚠ <b>Only a dynamically mapped string has a <c>.keyword</c> sub-field.</b> AutoMap makes an unattributed
        /// <c>string</c> <c>text</c> with a <c>keyword</c> sub-field, but a <c>[Keyword]</c> member IS the keyword field
        /// and has no sub-field. Suffixing every string queried a field that does not exist there, and ES answers that
        /// with zero hits rather than an error, so every workflow, job and sync lookup by name came back empty
        /// (TASK-613). Any other mapping (<c>[Text]</c>) has no exact form at all, so the match is refused rather
        /// than sent somewhere it cannot hit.
        /// </remarks>
        internal static string? ExactFieldName(MemberInfo member, Type memberType, string? prefix)
        {
            var name = StoredFieldName(member, prefix);
            if (name == null || memberType != typeof(string))
                return name;

            return member.GetCustomAttribute<ElasticsearchPropertyAttributeBase>(inherit: true) switch
            {
                null => name + ".keyword",
                KeywordAttribute => name,
                var mapping => throw new NotSupportedException(
                    $"Cannot match {member.DeclaringType?.Name}.{member.Name} exactly: it is mapped as {mapping.GetType().Name.Replace("Attribute", string.Empty)}, "
                    + "which has no keyword form. Map it with [Keyword] to filter on it."),
            };
        }

        private static string? FormatFieldName(string? name, string? prefix)
        {
            if (string.IsNullOrEmpty(name))
                return null;

            // Convert to camelCase efficiently using string.Create
            var camel = string.Create(name.Length, name, (chars, source) =>
            {
                chars[0] = char.ToLowerInvariant(source[0]);
                for (int i = 1; i < source.Length; i++)
                {
                    chars[i] = source[i];
                }
            });

            return string.IsNullOrEmpty(prefix) ? camel : $"{prefix}.{camel}";
        }

        private static bool ContainsParameter(Expression expr)
        {
            if (expr is ParameterExpression)
                return true;
            if (expr is LambdaExpression lambda)
                return lambda.Parameters.Count > 0;
            if (expr is MemberExpression me)
                return me.Expression != null && ContainsParameter(me.Expression);
            if (expr is MethodCallExpression mc)
            {
                if (mc.Object != null && ContainsParameter(mc.Object))
                    return true;
                return mc.Arguments.Any(ContainsParameter);
            }
            if (expr is UnaryExpression ue)
                return ContainsParameter(ue.Operand);
            if (expr is BinaryExpression be)
                return ContainsParameter(be.Left) || ContainsParameter(be.Right);
            if (expr is ConditionalExpression ce)
                return ContainsParameter(ce.Test) || ContainsParameter(ce.IfTrue) || ContainsParameter(ce.IfFalse);
            return false;
        }

        private static object? EvaluateExpression(Expression expr)
        {
            // Parameter-bound sub-expressions have no runtime value. Never attempt to compile/evaluate them —
            // doing so throws "variable 'x' referenced from scope '', but it is not defined". Callers that
            // reach here with a parameter-bound node (e.g. an unrecognised method call) get null instead.
            if (ContainsParameter(expr))
                return null;

            if (expr is ConstantExpression c)
                return c.Value;

            if (expr is MemberExpression m)
            {
                object? container = null;
                if (m.Expression != null)
                    container = EvaluateExpression(m.Expression);

                try
                {
                    if (m.Member is FieldInfo fi)
                        return fi.GetValue(container);
                    if (m.Member is PropertyInfo pi)
                        return pi.GetValue(container);
                }
                catch (TargetException)
                {
                    // Non-static member on null container — fall through to lambda compilation
                }
            }

            if (expr is UnaryExpression ue && ue.NodeType == ExpressionType.Convert)
                return EvaluateExpression(ue.Operand);

            if (expr is MethodCallExpression mce)
            {
                // Unwrap implicit/explicit conversion operators — e.g. the int[] → ReadOnlySpan<int> that
                // .NET binds for MemoryExtensions.Contains. Evaluate the source operand (the array), not the
                // ref-struct conversion, which reflection cannot invoke.
                if (mce.Method.IsSpecialName
                    && (mce.Method.Name == "op_Implicit" || mce.Method.Name == "op_Explicit")
                    && mce.Arguments.Count == 1)
                    return EvaluateExpression(mce.Arguments[0]);

                object? instance = mce.Object != null ? EvaluateExpression(mce.Object) : null;
                var args = new object?[mce.Arguments.Count];
                for (int i = 0; i < mce.Arguments.Count; i++)
                    args[i] = EvaluateExpression(mce.Arguments[i]);
                return mce.Method.Invoke(instance, args);
            }

            // Fallback: compile as parameterless lambda with cache
            var func = _expressionCache.GetValue(expr, _ =>
            {
                // Box value types so the delegate is always Func<object>
                var body = expr.Type.IsValueType
                    ? Expression.Convert(expr, typeof(object))
                    : expr;
                return Expression.Lambda<Func<object>>(body).Compile();
            });

            return func();
        }
    }
}
