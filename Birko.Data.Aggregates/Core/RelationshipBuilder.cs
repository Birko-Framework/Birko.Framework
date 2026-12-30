using System;
using System.Linq.Expressions;

namespace Birko.Data.Aggregates.Core;

/// <summary>
/// Fluent builder for configuring a relationship in an aggregate definition.
/// </summary>
public class RelationshipBuilder<TParent, TChild>
{
    private readonly RelationshipDescriptor _descriptor;

    internal RelationshipBuilder(RelationshipDescriptor descriptor)
    {
        _descriptor = descriptor;
    }

    /// <summary>
    /// Configures a direct foreign key relationship (OneToOne or OneToMany).
    /// The child entity has a FK property pointing to the parent's Guid.
    /// </summary>
    /// <example>
    /// HasMany(p => p.Tags).Via(t => t.ProductGuid);
    /// HasOne(p => p.DefaultImage).Via(i => i.ProductGuid);
    /// </example>
    public RelationshipBuilder<TParent, TChild> Via<TFk>(Expression<Func<TChild, TFk>> foreignKey)
    {
        _descriptor.ForeignKeyProperty = ExpressionHelper.GetPropertyName(foreignKey);
        return this;
    }

    /// <summary>
    /// Configures a many-to-many relationship via a junction/bridge table.
    /// The junction entity has FKs to both parent and child.
    /// </summary>
    /// <example>
    /// HasMany(p => p.Categories)
    ///     .Through&lt;ProductCategory&gt;(j => j.ProductGuid, j => j.CategoryGuid);
    /// </example>
    /// <remarks>
    /// SH-H014: <typeparamref name="TJunction"/> is constrained to <see cref="Data.Models.AbstractModel"/>
    /// because <see cref="Mapping.AggregateMapper{T}"/> now materialises junction rows and hands them to
    /// <see cref="Mapping.SyncOperation"/>, whose <c>Entity</c> is an <c>AbstractModel</c>. Without the
    /// constraint the mapper would have to refuse at runtime what the builder had already accepted.
    /// </remarks>
    public RelationshipBuilder<TParent, TChild> Through<TJunction>(
        Expression<Func<TJunction, object?>> parentFk,
        Expression<Func<TJunction, object?>> childFk)
        where TJunction : Data.Models.AbstractModel
    {
        // TASK-177, SH-L073: a junction makes a many-to-many relationship, which HasOne is not. It was rewritten silently, so
        // GetSingle returned null for good and the children landed in the collections.
        if (_descriptor.Type == RelationshipType.OneToOne)
            throw new InvalidOperationException(
                $"'{_descriptor.NavigationProperty}' was declared with HasOne, so it cannot go through a junction. Use HasMany(...).Through(...).");
        _descriptor.Type = RelationshipType.ManyToMany;
        _descriptor.JunctionType = typeof(TJunction);
        _descriptor.JunctionParentFk = ExpressionHelper.GetPropertyName(parentFk);
        _descriptor.JunctionChildFk = ExpressionHelper.GetPropertyName(childFk);
        return this;
    }
}
