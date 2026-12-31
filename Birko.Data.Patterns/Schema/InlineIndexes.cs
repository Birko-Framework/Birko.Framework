using System;
using System.Collections.Generic;
using System.Linq;

namespace Birko.Data.Patterns.Schema
{
    /// <summary>
    /// TASK-299: an index declared on a <see cref="FieldDescriptor"/> handed to a migration's collection builder. SQL builds it
    /// with the table; a builder that cannot refuses it here, naming the call that works, so the declaration is never accepted
    /// and dropped (rule 55).
    /// </summary>
    public static class InlineIndexes
    {
        /// <summary>Refuses <paramref name="field"/> when it declares an index this backend's collection builder does not build.</summary>
        public static void Refuse(string collection, FieldDescriptor field, string backend)
        {
            ArgumentNullException.ThrowIfNull(field);
            if (field.Indexes.Count == 0) return;
            throw new NotSupportedException(
                $"Collection '{collection}': field '{field.Name}' declares index '{field.Indexes[0].Name}', and the {backend} collection "
                + "builder does not build indexes from field declarations. Declare it with CreateIndex(...) instead.");
        }

        /// <summary>
        /// The indexes <paramref name="fields"/> declare, in the order their names first appear, each with its members ordered by
        /// <see cref="FieldIndex.Order"/> and then by declaration order, so the emitted statement is deterministic.
        /// </summary>
        /// <exception cref="InvalidOperationException">One index is declared unique by some members and not by others.</exception>
        public static IReadOnlyList<(string Name, bool Unique, IReadOnlyList<(FieldDescriptor Field, bool Descending)> Members)> Group(
            IReadOnlyList<FieldDescriptor> fields)
        {
            ArgumentNullException.ThrowIfNull(fields);
            var declared = fields
                .SelectMany((field, position) => field.Indexes.Select(index => (Field: field, Index: index, Position: position)))
                .ToList();
            var result = new List<(string, bool, IReadOnlyList<(FieldDescriptor, bool)>)>();
            foreach (var name in declared.Select(d => d.Index.Name).Distinct(StringComparer.Ordinal))
            {
                var members = declared.Where(d => d.Index.Name == name)
                    .OrderBy(d => d.Index.Order).ThenBy(d => d.Position)
                    .ToList();
                if (members.Select(m => m.Index.Unique).Distinct().Count() > 1)
                    throw new InvalidOperationException(
                        $"Index '{name}' is declared unique on some of its fields and not on others: "
                        + string.Join(", ", members.Select(m => $"{m.Field.Name} (unique: {m.Index.Unique})")) + ".");
                result.Add((name, members[0].Index.Unique, members.Select(m => (m.Field, m.Index.Descending)).ToList()));
            }
            return result;
        }
    }
}
