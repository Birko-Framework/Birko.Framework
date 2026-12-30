using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Text;

namespace Birko.Data.SQL.Fields
{
    public abstract class AbstractField
    {
        public string Name { get; set; } = null!;
        public DbType Type { get; set; } = DbType.String;
        public bool IsPrimary { get; set; } = false;

        /// <summary>
        /// True when <see cref="IsPrimary"/> was not declared but given: an <c>AbstractModel</c>'s <c>Guid</c> becomes the
        /// key of a table whose model declares none (TASK-567). A key declared later (a fluent <c>HasKey</c>) replaces it
        /// through <see cref="Tables.Table.DeclarePrimary"/> instead of joining it into a composite.
        /// </summary>
        public bool IsImplicitPrimary { get; internal set; }
        public bool IsUnique { get; set; } = false;
        public bool IsNotNull { get; set; } = false;
        public bool IsAutoincrement { get; set; } = false;

        /// <summary>
        /// Whether any declared index names this column. Set by <c>DataBase.LoadIndexes</c> as it resolves
        /// each index column back to its field, so it is populated before any DDL is emitted.
        /// </summary>
        /// <remarks>
        /// TASK-248. Exists because one provider's column type has to depend on it: MySQL maps an unbounded
        /// <c>string</c> to <c>LONGTEXT</c>, and <b>MySQL cannot index a BLOB/TEXT column without a key
        /// length</b> (measured on 8.4 as ERROR 1170, for UNIQUE and plain alike). So on MySQL an indexed
        /// string must become a bounded <c>VARCHAR</c> instead.
        /// <para>
        /// <b>Covers only <c>[IndexedField]</c> and <c>[CompositeIndex]</c></b>, because those are what
        /// <c>LoadIndexes</c> resolves. A <c>UNIQUE</c> or <c>PRIMARY KEY</c> column is equally an index key
        /// and is <i>not</i> marked here — see <see cref="IsInIndexKey"/>, which is what a provider with a
        /// restricted key type should consult.
        /// </para>
        /// <para>
        /// TASK-257 corrected the claim that once stood here, that "the other three providers index a TEXT
        /// column happily and ignore this flag". <b>MSSql cannot</b>: it emitted <c>TEXT</c> for an unbounded
        /// string, and SQL Server refuses that as an index key (measured on 2022 as Msg 1919). PostgreSQL
        /// (btree over <c>TEXT</c>) and SQLite (type affinity) genuinely do index it happily and genuinely do
        /// ignore this flag.
        /// </para>
        /// </remarks>
        public bool IsIndexed { get; set; } = false;

        /// <summary>
        /// Any declared index, <c>UNIQUE</c> or <c>PRIMARY KEY</c> names this column — i.e. it is an index
        /// <b>key</b>, so a provider whose key types are restricted must bound it.
        /// </summary>
        /// <remarks>
        /// TASK-257. Wider than <see cref="IsIndexed"/>, and the difference is load-bearing:
        /// <c>FieldDefinition</c> emits <c>UNIQUE</c> and <c>PRIMARY KEY</c> as <b>inline column
        /// constraints</b> on all four providers, while <c>DataBase.LoadIndexes</c> marks only the columns
        /// named by <c>[IndexedField]</c> / <c>[CompositeIndex]</c>. So a <c>[UniqueField] public string
        /// Code</c> is an index key that <see cref="IsIndexed"/> reports as <c>false</c> — and on SQL Server
        /// that made the whole <c>CREATE TABLE</c> fail, not merely the index (measured on 2022: an inline
        /// <c>UNIQUE</c> over <c>TEXT</c> <i>and</i> over <c>NVARCHAR(MAX)</c> both raise Msg 1919).
        /// <para>
        /// Read by <c>MSSqlConnector.ConvertType</c> only. <b>MySQL deliberately still reads the narrower
        /// <see cref="IsIndexed"/></b>: it has the identical hole (<c>LONGTEXT UNIQUE</c> is ERROR 1170), but
        /// closing it changes DDL on a provider TASK-257 did not measure, so that is its own task. Do not
        /// "unify" the two from symmetry — the asymmetry is a recorded decision, and it has a test.
        /// </para>
        /// <para>
        /// A computed property rather than an OR at the connector, so "this column is an index key" has one
        /// producer. Two providers need the answer and a third spelling of it is how a rule gets got wrong
        /// again.
        /// </para>
        /// </remarks>
        public bool IsInIndexKey => IsIndexed || IsUnique || IsPrimary;

        /// <summary>
        /// Whether this field's <c>UNIQUE</c> belongs <b>inline</b> in <c>CREATE TABLE</c> — true unless the
        /// column is nullable, in which case the constraint is expressed as a partial unique index instead.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-275. An inline <c>UNIQUE</c> over a nullable column is broken on SQL Server and only there:
        /// it treats NULLs as equal, so the constraint admits <b>one</b> NULL row and rejects every
        /// subsequent row that leaves the column unset — measured on 2022 as <c>Msg 2627</c>, with the
        /// ordinary case being exactly those rows, since the column is nullable precisely because most rows
        /// have no value. PostgreSQL, SQLite and MySQL treat NULLs as distinct and admit any number.
        /// </para>
        /// <para>
        /// <b>A predicate cannot rescue the inline form</b> — <c>Code NVARCHAR(255) NULL UNIQUE WHERE …</c> is
        /// <c>Msg 156</c>, a syntax error — so the fix is to move the constraint to a
        /// <c>CREATE UNIQUE INDEX … WHERE col IS NOT NULL</c>, which is what <c>DataBase.LoadIndexes</c>
        /// synthesises when this is false. That reuses TASK-273's machinery whole, including its MySQL
        /// policy (the term is dropped there because NULLs are already distinct, so the emitted index means
        /// the same thing).
        /// </para>
        /// <para>
        /// <b>Behaviour-preserving on three providers, fixed on one.</b> A partial unique index admits many
        /// NULLs on MSSql, PostgreSQL and SQLite, and MySQL's unfiltered one does too — which is what the
        /// inline constraint already did everywhere except SQL Server. So this changes the emitted DDL on all
        /// four while changing the observable rule on only the broken one.
        /// </para>
        /// <para>
        /// A <b>primary</b> field keeps the inline form: <c>PRIMARY KEY</c> implies NOT NULL, so the
        /// NULLs-are-equal question cannot arise, and moving it would change the table's key rather than an
        /// auxiliary constraint. <see cref="IsInIndexKey"/> is deliberately unaffected either way — the
        /// column is still an index key, so MSSql must still bound an unlengthed string (TASK-257) whichever
        /// shape carries the uniqueness.
        /// </para>
        /// </remarks>
        public bool UsesInlineUniqueConstraint => IsUnique && (IsNotNull || IsPrimary);

        /// <summary>
        /// Whether this field's <c>PRIMARY KEY</c> is rendered <b>inline on the column</b>, as opposed to a
        /// table-level <c>PRIMARY KEY (a, b)</c> clause that names every key column at once.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-303. <c>FieldDefinition</c> rendered <c>PRIMARY KEY</c> per column from each field's flag,
        /// so two primary fields emitted <b>two clauses</b> — which every provider rejects. Measured:
        /// PostgreSQL 16 <c>42P16 multiple primary keys for table "T" are not allowed</c>, and SQLite
        /// <c>Error 1: table has more than one primary key</c>. A composite key was therefore not merely
        /// unsupported through the schema builder, it could not be declared at all.
        /// </para>
        /// <para>
        /// <b>Why this one is computed from the TABLE where its <c>UsesInlineUniqueConstraint</c> sibling is
        /// computed from the field.</b> Uniqueness is a property of a column on its own; being one of
        /// several key columns is not — a field cannot know whether it is the only primary without asking
        /// the table. <see cref="Table"/> is already on the field, so this needs no wiring at
        /// <c>DataBase.LoadTable</c> and cannot fall out of step with the fields it describes.
        /// </para>
        /// <para>
        /// A null <see cref="Table"/> keeps the inline form. That is the migrations path
        /// (<c>SchemaField</c> is constructed with no table), where each field is rendered on its own and a
        /// table-level clause has nothing to enumerate.
        /// </para>
        /// </remarks>
        public bool UsesInlinePrimaryConstraint
            => IsPrimary && (Table?.GetPrimaryFields()?.Count() ?? 1) <= 1;


        public bool IsAggregate { get; set; } = false;
        public System.Reflection.PropertyInfo Property { get; set; } = null!;
        public Tables.Table Table { get; set; } = null!;

        public AbstractField(System.Reflection.PropertyInfo property, string name, DbType type = DbType.String, bool primary = false, bool notNull = false, bool unique = false, bool autoincrement = false)
        {
            Name = name;
            Type = type;
            IsPrimary = primary;
            IsUnique = unique;
            IsNotNull = notNull;
            IsAutoincrement = autoincrement;
            Property = property;
        }

        /// <param name="quoteTable">
        /// Quotes the <b>table</b> half of a qualified reference. Null keeps the historical bare form.
        /// <para>
        /// TASK-209. The qualifier and the <c>FROM</c> clause have to agree, and they did not: `FROM` quotes
        /// the table (so it stays PascalCase on PostgreSQL) while this emitted <c>AvPersons.Name</c> bare, so
        /// PostgreSQL folded the qualifier to <c>avpersons</c> and answered
        /// <c>missing FROM-clause entry for table "avpersons"</c> — measured against PostgreSQL 16.4. The
        /// <b>column</b> half stays bare, deliberately: base-table DDL emits column definitions bare, so every
        /// base column is folded and a quoted column name would be a case-sensitive miss. The rule is
        /// "quote tables, never quote columns" (§ Conventions), and this is the qualifier half of it.
        /// </para>
        /// </param>
        /// <param name="dialect">
        /// TASK-892: the provider an aggregate is rendered for (<see cref="AggregateExpression"/>). Null renders the portable
        /// form, for a caller with no provider: a name map, a message.
        /// </param>
        public string GetSelectName(bool withName = false, Func<string, string>? quoteTable = null, Conditions.SqlValueFragmentDialect? dialect = null)
        {
            var prefix = withName
                ? (quoteTable != null ? quoteTable(Table.Name) : Table.Name) + "."
                : string.Empty;
            return (IsAggregate)
                        ? AggregateExpression(prefix, dialect ?? Conditions.SqlValueFragmentDialect.Portable)
                        : prefix + Name;
        }

        /// <summary>
        /// The SQL of an aggregate column, its operands qualified by <paramref name="prefix"/>. A view's aggregate
        /// (<c>FunctionField</c>) renders through <paramref name="dialect"/> (TASK-892).
        /// </summary>
        protected internal virtual string AggregateExpression(string prefix, Conditions.SqlValueFragmentDialect dialect)
            => string.Format("{0}({1})",
                Name,
                string.Join(",", ((this as Fields.FunctionField)?.Parameters?.Select(x => string.Format("{0}{1}", prefix, x))) ?? new string[0]));

        /// <summary>
        /// TASK-268 — the bounded length of a text column, or null for an unbounded one. The providers render a bounded
        /// string type from it (<c>VARCHAR(n)</c> / <c>NVARCHAR(n)</c>): a <see cref="CharField"/> answers its length, a
        /// <see cref="TimeOnlyField"/> its fixed 8 characters, without either having to be the other's type.
        /// </summary>
        public virtual int? TextLength => null;

        public virtual object? Write(object value)
        {
            return ToStorage(Property.GetValue(value, null));
        }

        /// <summary>
        /// Converts a property value into the value this column stores. <see cref="Write"/> and
        /// <see cref="DefaultStoredValue"/> both go through here, so a field that stores something other than
        /// its CLR value (an enum as int, <c>TimeOnly</c> as text) overrides this, not <see cref="Write"/>.
        /// </summary>
        protected virtual object? ToStorage(object? raw) => raw;

        /// <summary>
        /// The stored form of <paramref name="raw"/>, a value of this field's property that did not come from a model
        /// instance. TASK-596: a filtered <c>PropertyUpdate</c> Set binds through here, so it stores what
        /// <see cref="Write"/> stores. It bound the raw value before, which dropped a <c>[UtcField]</c>'s offset, and an
        /// equality filter on the column then missed the row.
        /// </summary>
        public object? ToStoredValue(object? raw) => ToStorage(raw);

        /// <summary>
        /// What this column holds for a property nobody assigned: <c>default(T)</c> of the property's
        /// underlying type, in stored form. Null for a reference type, and for a field with no CLR property
        /// (the migrations path).
        /// </summary>
        /// <remarks>
        /// TASK-510. This is the value a NOT NULL column added to a populated table back-fills, so an old row
        /// reads back exactly as an entity constructed and never assigned would. Taken from the field's own
        /// writer rather than from a per-<see cref="DbType"/> table, because the stored form is not implied
        /// by the DbType: <c>TimeOnly</c> is <c>DbType.String</c> and stores <c>'00:00:00'</c>, not
        /// <c>''</c>. For <c>[Required]</c> on a nullable value type this is the underlying type's default,
        /// since the column cannot hold null.
        /// </remarks>
        public object? DefaultStoredValue
        {
            get
            {
                var type = Property?.PropertyType;
                if (type == null)
                {
                    return null;
                }
                type = Nullable.GetUnderlyingType(type) ?? type;
                return type.IsValueType ? ToStorage(Activator.CreateInstance(type)) : null;
            }
        }

        public virtual void Read(object value, DbDataReader reader, int index)
        {
            Property.SetValue(value, reader.GetValue(index), null);
        }

        /// <summary>
        /// A copy of this column's reader that writes into <paramref name="property"/> instead. TASK-887: a view's
        /// MIN / MAX over a non-numeric column answers that column's own type, so it is read the way the column is read
        /// (SQLite's text dates and Guids, a TimeOnly's text, a UTC column's kind).
        /// </summary>
        internal AbstractField ReadingInto(System.Reflection.PropertyInfo property)
        {
            var copy = (AbstractField)MemberwiseClone();
            copy.Property = property;
            return copy;
        }

        private static bool IsNullable(Type type)
        {
            if (!type.IsValueType) return true; // ref-type
            if (Nullable.GetUnderlyingType(type) != null) return true; // Nullable<T>
            return false; // value-type
        }

        public static AbstractField? CreateAbstractField(System.Reflection.PropertyInfo property, Birko.Data.SQL.Attributes.Field[]? fields = null)
        {
            // Skip properties marked with [IgnoreField] or [NotMapped]
            if (fields != null && fields.Any(f => f is Birko.Data.SQL.Attributes.IgnoreField))
                return null;
            if (property.GetCustomAttributes(typeof(System.ComponentModel.DataAnnotations.Schema.NotMappedAttribute), true).Any())
                return null;

            // An indexer (this[...]) is enumerated by GetProperties like any other public instance
            // property, but it has no single value to store and Property.GetValue(obj, null) cannot even
            // read it. It is structurally incapable of being a column, so it is skipped rather than
            // reported: the unmapped-type throw below is about types the mapper does not cover yet, and
            // firing it here would reject a model for something no mapping could ever fix.
            if (property.GetIndexParameters().Length > 0)
                return null;

            var isNullable = IsNullable(property.PropertyType);
            string name = property.Name;
            bool primary = false;
            bool unique = false;
            bool autoincrement = false;
            bool required = false;
            int? scale = null;
            int? precision = null;
            int? maxLength = null;
            // TASK-263: switches a DateTime property from a wall clock to an instant. See Birko.Data.Models.UtcFieldAttribute.
            bool utc = false;
            // TASK-1094: a JSON document column, whatever the property's type.
            bool json = false;

            // Read Birko.Data.SQL.Attributes
            if (fields != null && fields.Any())
            {
                foreach (var field in fields.Where(x => x != null))
                {
                    if (field is Birko.Data.SQL.Attributes.NamedField namedfield)
                    {
                        name = !string.IsNullOrEmpty(namedfield.Name) ? namedfield.Name : name;
                    }

                    if (field is Birko.Data.SQL.Attributes.PrimaryField)
                    {
                        primary = true;
                    }
                    if (field is Birko.Data.SQL.Attributes.UniqueField)
                    {
                        unique = true;
                    }
                    if (field is Birko.Data.SQL.Attributes.IncrementField)
                    {
                        autoincrement = true;
                    }
                    if (field is Birko.Data.SQL.Attributes.RequiredField)
                    {
                        required = true;
                    }
                    if (field is Birko.Data.SQL.Attributes.MaxLengthField maxLengthField)
                    {
                        // SH-L207: a bare [MaxLengthField] (0) is "unset", so [MaxLength] / [StringLength] still apply.
                        if (maxLengthField.MaxLength > 0) maxLength = maxLengthField.MaxLength;
                    }
                    if (field is Birko.Data.SQL.Attributes.PrecisionField precisionField)
                    {
                        precision = precisionField.Precision;
                    }
                    if (field is Birko.Data.SQL.Attributes.ScaleField scaleField)
                    {
                        scale = scaleField.Scale;
                    }
                    if (field is Birko.Data.SQL.Attributes.UtcInstantField)
                    {
                        utc = true;
                    }
                    if (field is Birko.Data.SQL.Attributes.JsonField)
                    {
                        json = true;
                    }
                }
            }

            // Read System.ComponentModel.DataAnnotations attributes (alongside Birko attributes)
            // Birko attributes take precedence where both are specified
            var birkoNameOverride = fields != null && fields.Any(f => f is Birko.Data.SQL.Attributes.NamedField nf && !string.IsNullOrEmpty(nf.Name));
            var dataAnnotations = property.GetCustomAttributes(true);

            foreach (var attr in dataAnnotations)
            {
                if (!birkoNameOverride && attr is System.ComponentModel.DataAnnotations.Schema.ColumnAttribute columnAttr)
                {
                    if (!string.IsNullOrEmpty(columnAttr.Name))
                    {
                        name = columnAttr.Name;
                    }
                }
                if (attr is System.ComponentModel.DataAnnotations.KeyAttribute)
                {
                    primary = true;
                }
                if (attr is System.ComponentModel.DataAnnotations.RequiredAttribute)
                {
                    required = true;
                }
                if (attr is System.ComponentModel.DataAnnotations.MaxLengthAttribute maxLenAttr)
                {
                    if (maxLength == null)
                    {
                        maxLength = maxLenAttr.Length;
                    }
                }
                if (attr is System.ComponentModel.DataAnnotations.StringLengthAttribute strLenAttr)
                {
                    if (maxLength == null)
                    {
                        maxLength = strLenAttr.MaximumLength;
                    }
                }
                if (attr is System.ComponentModel.DataAnnotations.Schema.DatabaseGeneratedAttribute dbGenAttr)
                {
                    if (dbGenAttr.DatabaseGeneratedOption == System.ComponentModel.DataAnnotations.Schema.DatabaseGeneratedOption.Identity)
                    {
                        autoincrement = true;
                    }
                }
            }

            // [RequiredField] overrides C# nullability — forces NOT NULL even for nullable types
            var effectiveNotNull = !isNullable || required;

            // TASK-1094: [JsonField] decides the column whatever the property's type — a string as given, anything else
            // serialized. A reference type is nullable unless [Required]; a non-nullable value type is not.
            if (json)
            {
                var where = $"{property.DeclaringType?.FullName}.{property.Name}";
                if (primary || autoincrement)
                    throw new Exceptions.FieldAttributeException($"{where}: a [JsonField] cannot be a primary or auto-increment key.");
                // Rule 41: a mapper that cannot express a declaration refuses it. A JSON column is not unique, has no length,
                // precision or scale, is not a UTC instant, and is not an index key (MySQL error 3152, SQL Server Msg 1919).
                if (unique || maxLength != null || precision != null || scale != null || utc
                    || (fields?.Any(f => f is Birko.Data.SQL.Attributes.IndexedField) ?? false))
                    throw new Exceptions.FieldAttributeException(
                        $"{where}: a [JsonField] cannot also be unique, indexed, length-, precision- or scale-bound, or UTC.");
                if (JsonColumnField.IsScalarType(property.PropertyType))
                    throw new Exceptions.FieldAttributeException(
                        $"{where}: a [JsonField] holds a JSON object or array; {property.PropertyType.Name} serializes to a scalar. "
                        + "Map it as an ordinary column instead.");
                // Nullable unless [RequiredField]: a document column has no natural default for a row that predates it.
                return new JsonColumnField(property, name, required);
            }

            // ---------------------------------------------------------------------------------------------
            // Which DbTypes a model can actually reach (TASK-263, criterion 4).
            //
            // This dispatch is the ONLY producer of fields, and no attribute can override a field's DbType, so
            // the set of DbTypes reachable from a model is exactly the set the arms below construct. Three
            // temporal DbTypes that ConvertType still answers are therefore unreachable BY DESIGN, and are
            // recorded here so a later reader can tell a decision from an oversight:
            //
            //   DbType.Date  -- a DateTime property is a full timestamp; truncating it to a date at the storage
            //                   layer would silently discard the time component. CR-H086 fixed exactly that bug
            //                   on MSSql, where DbType.DateTime had been mapped to DATE.
            //   DbType.Time  -- TimeOnly deliberately maps to DbType.String instead; see TimeOnlyField for why
            //                   (AbstractConnectorBase maps DbType.Time to typeof(DateTime), and SQLite has no
            //                   time type at all).
            //   DbType.DateTimeOffset -- reachable since TASK-263, but ONLY via [UtcField] on a DateTime
            //                   property, never from a DateTimeOffset CLR property. There is no DateTimeOffset
            //                   arm and that is deliberate: the offset cannot survive on MySQL or SQLite, so a
            //                   DateTimeOffset property would advertise something two of four providers cannot
            //                   honour. See Birko.Data.Models.UtcFieldAttribute. TASK-150 (the user's decision, 2026-11-28): it stays
            //                   unmapped until a consumer needs one (none persists one); a DateTimeOffset property is
            //                   refused at table load and [NotMapped] / [IgnoreField] is the way out, or a [UtcField]
            //                   DateTime for an instant.
            //
            // ConvertType keeps answering all three because it is public surface a consumer may call directly.
            // ---------------------------------------------------------------------------------------------
            if (property.PropertyType == typeof(bool) || property.PropertyType == typeof(bool?))
            {
                return (effectiveNotNull)
                        ? (AbstractField)new BooleanField(property, name, primary, unique)
                        : (AbstractField)new NullableBooleanField(property, name, primary, unique);
            }
            if (property.PropertyType == typeof(DateTime) || property.PropertyType == typeof(DateTime?))
            {
                // TASK-263: two meanings, one CLR type. Plain is a wall clock (TASK-256's rule); [UtcField] is
                // an instant, stored in the provider's timezone-aware column and read back as Kind=Utc. They
                // coexist per property on the same entity.
                if (utc)
                {
                    return (effectiveNotNull)
                            ? (AbstractField)new UtcDateTimeField(property, name, primary, unique)
                            : (AbstractField)new NullableUtcDateTimeField(property, name, primary, unique);
                }
                return (effectiveNotNull)
                        ? (AbstractField)new DateTimeField(property, name, primary, unique)
                        : (AbstractField)new NullableDateTimeField(property, name, primary, unique);
            }

            // TASK-263 / SH-H037: [UtcField] on anything else is refused rather than ignored. Silently
            // dropping it would leave the model declaring an instant while the column stored whatever that
            // type maps to -- the model and the storage disagreeing with nothing to notice. Checked here,
            // after the DateTime arm has consumed the legitimate case, and before the remaining arms.
            if (utc)
            {
                throw new Exceptions.FieldAttributeException(
                    "[UtcField] is only valid on a DateTime or DateTime? property. "
                  + property.DeclaringType?.FullName + "." + property.Name + " is "
                  + property.PropertyType.FullName
                  + ". Remove the attribute, or change the property to DateTime -- a plain DateTime column "
                  + "stores a wall clock, a [UtcField] one stores an instant.");
            }

            // SH-H037 (TASK-197) / Symbio TASK-361 — TimeOnly was one more BCL value type with no arm here. While an
            // unmapped type was silently skipped that only lost the column; once the fallthrough started
            // throwing, it took out every route on the owning entity, because the throw happens at table
            // load rather than on the query that touches the column. Stored as fixed-width HH:mm:ss text —
            // see TimeOnlyField for why text rather than DbType.Time, and why the width has to be fixed.
            if (property.PropertyType == typeof(TimeOnly) || property.PropertyType == typeof(TimeOnly?))
            {
                return (effectiveNotNull)
                        ? (AbstractField)new TimeOnlyField(property, name, primary, unique)
                        : (AbstractField)new NullableTimeOnlyField(property, name, primary, unique);
            }

            // TASK-150 (the user's decision): TimeSpan as BIGINT ticks on every provider; see TimeSpanField.
            if (property.PropertyType == typeof(TimeSpan) || property.PropertyType == typeof(TimeSpan?))
            {
                return (effectiveNotNull)
                        ? (AbstractField)new TimeSpanField(property, name, primary, unique)
                        : (AbstractField)new NullableTimeSpanField(property, name, primary, unique);
            }

            if (property.PropertyType == typeof(decimal) || property.PropertyType == typeof(decimal?))
            {
                return (effectiveNotNull)
                        ? (AbstractField)new DecimalField(property, name, primary, unique, autoincrement, precision, scale)
                        : (AbstractField)new NullableDecimalField(property, name, primary, unique, autoincrement, precision, scale);
            }
            if (property.PropertyType == typeof(Guid) || property.PropertyType == typeof(Guid?))
            {
                return (effectiveNotNull)
                        ? (AbstractField)new GuidField(property, name, primary, unique)
                        : (AbstractField)new NullableGuidField(property, name, primary, unique);
            }
            if(property.PropertyType == typeof(int) || property.PropertyType == typeof(int?))
            {
                return (effectiveNotNull)
                        ? (AbstractField)new IntegerField(property, name, primary, unique, autoincrement)
                        : (AbstractField)new NullableIntegerField(property, name, primary, unique, autoincrement);
            }
            if (property.PropertyType == typeof(long) || property.PropertyType == typeof(long?))
            {
                return (effectiveNotNull)
                        ? (AbstractField)new LongField(property, name, primary, unique, autoincrement)
                        : (AbstractField)new NullableLongField(property, name, primary, unique, autoincrement);
            }
            if (property.PropertyType == typeof(short) || property.PropertyType == typeof(short?))
            {
                return (effectiveNotNull)
                        ? (AbstractField)new ShortField(property, name, primary, unique, autoincrement)
                        : (AbstractField)new NullableShortField(property, name, primary, unique, autoincrement);
            }
            if (property.PropertyType == typeof(double) || property.PropertyType == typeof(double?))
            {
                return (effectiveNotNull)
                        ? (AbstractField)new DoubleField(property, name, primary, unique)
                        : (AbstractField)new NullableDoubleField(property, name, primary, unique);
            }
            if (property.PropertyType == typeof(float) || property.PropertyType == typeof(float?))
            {
                return (effectiveNotNull)
                        ? (AbstractField)new FloatField(property, name, primary, unique)
                        : (AbstractField)new NullableFloatField(property, name, primary, unique);
            }
            if (property.PropertyType == typeof(byte[]))
            {
                // TASK-266: maxLength reaches a byte[] column now. Same MaxLength-then-Precision fallback
                // as the string arm below, so one rule covers both reference-typed widths.
                var binaryLength = (maxLength != null && maxLength > 0) ? maxLength : precision;
                var binaryField = new BinaryField(property, name, primary, unique,
                    (binaryLength != null && binaryLength > 0) ? binaryLength : null);
                if (required)
                {
                    binaryField.IsNotNull = true;
                }
                return binaryField;
            }
            if (property.PropertyType == typeof(char))
            {
                return new CharField(property, name, primary, unique, 1);
            }
            // TASK-150: char? was matched by nothing (it was silently dropped before TASK-112, then refused at table load).
            // CharField.Read already sets a nullable char target, and NULL reads back as null.
            if (property.PropertyType == typeof(char?))
            {
                var nullableChar = new CharField(property, name, primary, unique, 1) { IsNotNull = effectiveNotNull };
                return nullableChar;
            }

            if (property.PropertyType == typeof(string))
            {
                // MaxLengthField takes priority, fall back to PrecisionField for backwards compat
                var length = (maxLength != null && maxLength > 0) ? maxLength : precision;

                AbstractField stringField;
                if (length != null && length > 0)
                {
                    stringField = new CharField(property, name, primary, unique, length);
                }
                else
                {
                    stringField = new StringField(property, name, primary, unique);
                }

                if (required)
                {
                    stringField.IsNotNull = true;
                }

                return stringField;
            }

            // Unknown property type — check if it's an enum (store as int)
            var underlyingType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (underlyingType.IsEnum)
            {
                // SH-M241 (TASK-154): the column is a 32-bit integer on every provider, so an enum whose values
                // may not fit (long, ulong, uint) is refused rather than truncated.
                var enumBase = Enum.GetUnderlyingType(underlyingType);
                if (enumBase == typeof(long) || enumBase == typeof(ulong) || enumBase == typeof(uint))
                    throw new Exceptions.FieldAttributeException(
                        $"{property.DeclaringType?.FullName}.{property.Name}: enum {underlyingType.Name} is backed by "
                        + $"{enumBase.Name}, which does not fit the INTEGER column an enum maps to. Back it by int or smaller.");
                return (effectiveNotNull)
                        ? (AbstractField)new IntegerField(property, name, primary, unique, autoincrement)
                        : (AbstractField)new NullableIntegerField(property, name, primary, unique, autoincrement);
            }

            // No arm matched. Historically this returned null and LoadField turned that into an empty
            // field set, so the property got no column, was never written and was never read — silent
            // write-side data loss with no exception and no log entry (SH-H037). That silence is the
            // defect, not the missing arm: it means the NEXT unmapped type repeats the bug verbatim.
            //
            // Fail at table load instead, naming the property and its type. Silence is not a design; an
            // opt-out is, and two already exist and are honoured at the top of this method —
            // [IgnoreField] and [NotMapped].
            throw new Exceptions.FieldAttributeException(
                $"{property.DeclaringType?.FullName ?? property.ReflectedType?.FullName}.{property.Name}: "
                + $"type '{property.PropertyType.FullName}' has no SQL column mapping. "
                + "Map it to a supported type, or mark the property [IgnoreField] / [NotMapped] to exclude "
                + "it from the table deliberately.");
        }
    }
}
