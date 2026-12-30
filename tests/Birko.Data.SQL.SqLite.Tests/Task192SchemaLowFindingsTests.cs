using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Exceptions;
using Birko.Data.Models;
using Birko.Data.Patterns.IndexManagement;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.SQLite.IndexManagement;
using Birko.Data.SQL.SqLite.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>
/// TASK-192: the low spec-harvest findings in <c>schema-index-and-ddl</c> fixed on the SQL side. Verdicts for all 10 are in
/// SPEC-HARVEST-FINDINGS-2026-07-30.md.
/// </summary>
public class Task192SchemaLowFindingsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-t192-{Guid.NewGuid():N}");
    public void Dispose() { SqlitePool.ClearForDirectory(_root); TestTempDirectory.Delete(_root); }

    [Table("T192Len")]
    public class WithLength : AbstractModel
    {
        [MaxLengthField, MaxLength(50)] public string? Code { get; set; }
    }

    [Table("T192Both")]
    [CompositeIndex("IX_T192_A", nameof(TenantGuid), nameof(Number))]
    public class BothIndexes : AbstractModel
    {
        [IndexedField("IX_T192_A")] public Guid TenantGuid { get; set; }
        public int Number { get; set; }
    }

    [Table("T192Clash")]
    public class Clash : AbstractModel
    {
        [NamedField("Code")] public string? Sku { get; set; }
        public string? Code { get; set; }
    }

    [Table("T192Plain")]
    public class Plain : AbstractModel { public string? Name { get; set; } }

    // ── SH-L207 ──

    [Fact]
    public void A_bare_MaxLengthField_leaves_the_DataAnnotations_length_in_force()
        => DataBase.LoadTable(typeof(WithLength)).Fields!.Values.Single(f => f.Name == "Code").TextLength.Should().Be(50);

    // ── SH-L208 ──

    [Fact]
    public void One_index_name_declared_by_both_attributes_is_refused_by_name()
    {
        var load = () => DataBase.LoadTable(typeof(BothIndexes));
        load.Should().Throw<TableAttributeException>().WithMessage("*IX_T192_A*both [IndexedField] and [CompositeIndex]*");
    }

    // ── SH-L210 ──

    [Fact]
    public void Two_properties_mapping_to_one_column_are_refused_with_both_names()
    {
        var load = () => DataBase.LoadTable(typeof(Clash));
        load.Should().Throw<TableAttributeException>().WithMessage("*Sku and Code*'Code'*");
    }

    // ── SH-L213 (refuted, measured): a field resolved through GetField carries its table ──

    [Fact]
    public void A_field_resolved_through_GetField_has_its_table_and_a_qualified_name()
    {
        var field = DataBase.GetField<Plain, string?>(x => x.Name);
        field.Table.Should().NotBeNull();
        field.GetSelectName(withName: true).Should().EndWith(".Name");
    }

    // ── SH-L216 (SQL) ──

    [Fact]
    public async Task The_SQL_index_manager_refuses_a_text_geo_or_hashed_field()
    {
        var connector = (Data.SQL.Connectors.SqLiteConnector)new SqLiteSqlStoreFactory(new SqLiteSettings(_root, "t.db")).GetConnector();
        connector.CreateTable(new[] { typeof(Plain) });
        var manager = new SqLiteIndexManager(connector);
        foreach (var field in new[] { IndexField.Text("Name"), IndexField.Hashed("Name"), IndexField.Geo2d("Name"), IndexField.Geo2dSphere("Name") })
        {
            var create = () => manager.CreateAsync(new IndexDefinition { Name = "IX_T192_" + field.FieldType, Fields = new[] { field } }, "T192Plain");
            await create.Should().ThrowAsync<NotSupportedException>().WithMessage($"*{field.FieldType}*");
        }
        await manager.CreateAsync(new IndexDefinition { Name = "IX_T192_Plain", Fields = new[] { IndexField.Ascending("Name") } }, "T192Plain");
        (await manager.ExistsAsync("IX_T192_Plain", "T192Plain")).Should().BeTrue("a standard field is built as before");
    }
}
