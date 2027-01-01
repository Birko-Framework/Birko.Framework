using System;
using System.Linq;
using System.Reflection;
using InfluxDB.Client.Core.Flux.Domain;

namespace Birko.Data.InfluxDB.Stores
{
    /// <summary>
    /// How a pivoted record becomes a model, in the layout <see cref="InfluxPointLayout"/> resolves for it: the one reader
    /// both stores map through (TASK-1182), the counterpart of <see cref="InfluxPoints"/>.
    /// </summary>
    public static class InfluxRecords
    {
        /// <summary>
        /// The model for <paramref name="record"/>. The id comes from the <c>Guid</c> column (a tag in the original layout,
        /// a field in the opt-in one), every writable property from its column, and in the opt-in layout the declared
        /// timestamp from the point's time, as UTC. A property that fails to convert is skipped, as it always was.
        /// </summary>
        public static T ToModel<T>(FluxRecord record) where T : Birko.Data.Models.AbstractModel
        {
            ArgumentNullException.ThrowIfNull(record);
            var layout = InfluxPointLayout.For(typeof(T));
            var model = Activator.CreateInstance<T>();
            var values = record.Values;

            if (values.TryGetValue("Guid", out var id) && Guid.TryParse(id?.ToString(), out var guid))
                model.Guid = guid;

            var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.Name != "Guid" && p.CanWrite && p != layout.Timestamp);
            foreach (var prop in properties)
            {
                if (!values.TryGetValue(prop.Name, out var value) || value == null) continue;
                try
                {
                    prop.SetValue(model, Convert(value, Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType));
                }
                catch
                {
                    // Skip properties that fail to convert
                }
            }

            if (layout.Timestamp != null)
            {
                var time = record.GetTimeInDateTime()
                    ?? throw new InvalidOperationException($"An InfluxDB record of {typeof(T).Name} has no _time, so {layout.Timestamp.Name} cannot be read.");
                var utc = DateTime.SpecifyKind(time, DateTimeKind.Utc);
                layout.Timestamp.SetValue(model, layout.Timestamp.PropertyType == typeof(DateTimeOffset) ? (object)new DateTimeOffset(utc) : (object)utc);
            }
            return model;
        }

        private static object? Convert(object value, Type type)
        {
            if (type == typeof(string)) return value.ToString();
            if (type == typeof(int)) return System.Convert.ToInt32(value);
            if (type == typeof(long)) return System.Convert.ToInt64(value);
            if (type == typeof(float)) return System.Convert.ToSingle(value);
            if (type == typeof(double)) return System.Convert.ToDouble(value);
            if (type == typeof(decimal)) return System.Convert.ToDecimal(value);
            if (type == typeof(bool)) return System.Convert.ToBoolean(value);
            if (type == typeof(DateTime))
                return value is string text ? InfluxReadPlan.ParseDateTime(text) : System.Convert.ToDateTime(value);   // TASK-720
            if (type == typeof(Guid)) return Guid.TryParse(value.ToString(), out var guid) ? guid : throw new FormatException();
            // TASK-1182: an enum is written as its name (a field, or a tag), so it is read by name. Convert.ChangeType threw
            // on the name and the skip above dropped it, so every enum read back as its default (measured, both layouts).
            if (type.IsEnum) return value is string name ? Enum.Parse(type, name) : Enum.ToObject(type, value);
            return System.Convert.ChangeType(value, type);
        }
    }
}
