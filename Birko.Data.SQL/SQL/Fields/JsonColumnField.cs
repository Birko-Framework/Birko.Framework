using System;
using System.Data;
using System.Data.Common;
using System.Text.Json;

namespace Birko.Data.SQL.Fields
{
    /// <summary>
    /// The stored form of a <see cref="JsonColumnField"/>'s value: JSON text, marked as JSON so a provider that types its
    /// parameters can say so — PostgreSQL binds it as <c>jsonb</c>, which Npgsql requires of a string written to a
    /// <c>jsonb</c> column (it would otherwise send <c>text</c>). Every other provider binds <see cref="Value"/> as text.
    /// </summary>
    public sealed class JsonText
    {
        public JsonText(string value)
        {
            Value = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>The JSON text.</summary>
        public string Value { get; }

        public override string ToString() => Value;

        public override bool Equals(object? obj) => obj is JsonText other && string.Equals(Value, other.Value, StringComparison.Ordinal);

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

        /// <summary>The value a provider without a JSON parameter type binds: the text, or the value unchanged.</summary>
        public static object? Unwrap(object? value) => value is JsonText json ? json.Value : value;
    }

    /// <summary>
    /// A column declared with <c>[JsonField]</c> (TASK-1094). The provider chooses the column type; this field converts the
    /// property: a <c>string</c> is stored as given, any other type is serialized with System.Text.Json (web defaults) and
    /// deserialized when read — the <see cref="TimeOnlyField"/> pattern of a field that stores something other than its CLR
    /// value.
    /// </summary>
    public class JsonColumnField : AbstractField
    {
        /// <summary>System.Text.Json's web defaults: camelCase names, case-insensitive reads.</summary>
        internal static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
        {
            // Explicit, so GetTypeInfo can answer IsScalarType: options with no resolver cannot describe a type.
            TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver()
        };

        /// <summary>A [JsonField] holds an object or array (the user's decision), on every provider.</summary>
        public JsonColumnField(System.Reflection.PropertyInfo property, string name, bool notNull)
            : base(property, name, DbType.String, false, notNull, false)
        {
        }

        protected override object? ToStorage(object? raw)
        {
            if (raw is null) return null;
            // TASK-1095: an unset JsonElement (default, ValueKind Undefined) is no document; it is stored as null, as a null
            // column reads back as an unset JsonElement.
            if (raw is JsonElement { ValueKind: JsonValueKind.Undefined }) return null;
            var type = Property?.PropertyType ?? raw.GetType();
            // Only a property DECLARED string is stored as given; a string held by an `object` property is serialized like
            // any other value (TASK-1094's merge gate). The text is checked here, on every provider, to be a document — an
            // object or array — as SQL Server's ISJSON check requires (the user's decision): a scalar or invalid JSON is
            // refused before it reaches the database, and the bulk paths, which skip constraints, cannot store it either.
            if (type == typeof(string)) return new JsonText(RequireDocument((string)raw));
            return new JsonText(RequireDocument(JsonSerializer.Serialize(raw, type, SerializerOptions)));
        }

        private string RequireDocument(string text)
        {
            JsonValueKind kind;
            try
            {
                using var document = JsonDocument.Parse(text);
                kind = document.RootElement.ValueKind;
            }
            catch (JsonException e)
            {
                throw new ArgumentException($"{Name}: a [JsonField] value must be valid JSON. {e.Message}", e);
            }
            if (kind != JsonValueKind.Object && kind != JsonValueKind.Array)
                throw new ArgumentException($"{Name}: a [JsonField] holds a JSON object or array, not a {kind}.");
            return text;
        }

        /// <summary>
        /// Whether values of <paramref name="type"/> serialize to a JSON scalar, which a [JsonField] refuses at mapping
        /// (the user's decision: documents only — SQL Server's ISJSON accepts only objects and arrays, measured on 2022).
        /// </summary>
        internal static bool IsScalarType(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            // A string is stored as given and checked at write; an object is decided by the value it holds.
            if (type == typeof(string) || type == typeof(object)) return false;
            // TASK-1095: System.Text.Json's DOM types write through custom converters, so their metadata kind is None too,
            // yet they hold documents. JsonValue only ever holds a scalar; the rest are checked at write like object.
            if (typeof(System.Text.Json.Nodes.JsonValue).IsAssignableFrom(type)) return true;
            if (type == typeof(JsonElement) || type == typeof(JsonDocument) || typeof(System.Text.Json.Nodes.JsonNode).IsAssignableFrom(type))
                return false;
            // Asked of the serializer itself, not a hand-kept list (TASK-1094's merge gate: byte[], Uri, BigInteger, Half
            // and friends slipped through one): a type its converter writes as a single value has no object or collection
            // contract — JsonTypeInfoKind.None.
            return SerializerOptions.GetTypeInfo(type).Kind == System.Text.Json.Serialization.Metadata.JsonTypeInfoKind.None;
        }

        public override void Read(object value, DbDataReader reader, int index)
        {
            if (reader.IsDBNull(index))
            {
                Property.SetValue(value, null, null);
                return;
            }
            var stored = reader.GetValue(index);
            var text = stored as string ?? Convert.ToString(stored, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
            Property.SetValue(value, Parse(text), null);
        }

        private object? Parse(string text)
        {
            var type = Property.PropertyType;
            return type == typeof(string) ? text : JsonSerializer.Deserialize(text, type, SerializerOptions);
        }
    }
}
