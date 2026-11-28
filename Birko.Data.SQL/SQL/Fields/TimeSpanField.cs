using System;
using System.Data;
using System.Data.Common;

namespace Birko.Data.SQL.Fields
{
    /// <summary>
    /// Maps <see cref="TimeSpan"/> / <see cref="Nullable{TimeSpan}"/> to a 64-bit integer column holding
    /// <see cref="TimeSpan.Ticks"/> (<c>BIGINT</c>; SQLite <c>INTEGER</c>).
    /// </summary>
    /// <remarks>
    /// TASK-150, the user's decision (2026-11-28) over native interval types: ticks are exact for every value a
    /// <c>TimeSpan</c> holds (negative, past 24 hours, sub-millisecond), and order and compare as the <c>TimeSpan</c>
    /// does on every provider. The native types differ per provider: SQL Server's <c>TIME</c> stops at 24 hours and
    /// MySQL's at about 838 hours. Before this, a <c>TimeSpan</c> property failed table load, and Symbio kept a ticks
    /// shadow property beside a <c>[NotMapped]</c> one. A filter's value and a <c>PropertyUpdate</c> set are bound through
    /// <see cref="AbstractField.ToStoredValue"/> (TASK-596), so they are ticks too.
    /// </remarks>
    public class TimeSpanField : AbstractField
    {
        public TimeSpanField(System.Reflection.PropertyInfo property, string name, bool primary = false, bool unique = false)
            : base(property, name, DbType.Int64, primary, true, unique)
        {
        }

        protected override object? ToStorage(object? raw) => raw is TimeSpan span ? span.Ticks : null;

        public override void Read(object value, DbDataReader reader, int index)
        {
            Property.SetValue(value, TimeSpan.FromTicks(Convert.ToInt64(reader.GetValue(index))), null);
        }
    }

    public class NullableTimeSpanField : TimeSpanField
    {
        public NullableTimeSpanField(System.Reflection.PropertyInfo property, string name, bool primary = false, bool unique = false)
            : base(property, name, primary, unique)
        {
            IsNotNull = false;
        }

        public override void Read(object value, DbDataReader reader, int index)
        {
            if (reader.IsDBNull(index))
            {
                Property.SetValue(value, null, null);
                return;
            }
            base.Read(value, reader, index);
        }
    }
}
