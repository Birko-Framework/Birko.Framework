using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Text;

namespace Birko.Data.SQL.Fields
{
    public class CharField : StringField
    {
        public int? Lenght = 1;

        /// <exception cref="ArgumentOutOfRangeException"><paramref name="lenght"/> is null or not positive.</exception>
        /// <remarks>
        /// TASK-268: a null length rendered <c>NVARCHAR()</c> / <c>VARCHAR()</c>, a syntax error on every server provider.
        /// Refused here, once, rather than guarded in each connector (SH-H037: a mapper that cannot express something
        /// refuses). The model mapper never passed one; <c>new CharField(…, lenght: null)</c> is public surface.
        /// </remarks>
        public CharField(System.Reflection.PropertyInfo property, string name, bool primary = false, bool unique = false, int? lenght = 1)
            : base(property, name, primary, unique)
        {
            if (lenght is not > 0)
                throw new ArgumentOutOfRangeException(nameof(lenght), lenght,
                    $"A CharField's length must be positive (column '{name}'); for an unbounded text column use a StringField.");
            Lenght = lenght;
        }

        /// <summary>TASK-268: the length the providers declare the column with; null (a length set to null after
        /// construction) falls back to the provider's unbounded text, which is valid DDL.</summary>
        public override int? TextLength => Lenght is > 0 ? Lenght : null;

        public override void Read(object value, DbDataReader reader, int index)
        {
            if (reader.IsDBNull(index))
            {
                Property.SetValue(value, null, null);
            }
            else
            {
                // SH-M221 (TASK-154): a `char` property was handed the column's string and SetValue threw for every
                // row. CharField also serves `string` properties with a length, which keep the string.
                var text = reader.GetString(index);
                var target = Nullable.GetUnderlyingType(Property.PropertyType) ?? Property.PropertyType;
                Property.SetValue(value, target == typeof(char) ? (text.Length > 0 ? text[0] : '\0') : text, null);
            }
        }
    }
}
