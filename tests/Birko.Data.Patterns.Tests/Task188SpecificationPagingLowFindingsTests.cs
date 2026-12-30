using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Birko.Data.InMemory.Stores;
using Birko.Data.Models;
using Birko.Data.Patterns.Paging;
using Birko.Data.Patterns.Specification;
using Birko.Data.Repositories;
using Birko.Rules;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Patterns.Tests;

/// <summary>
/// TASK-188: the low spec-harvest findings in <c>specifications-and-paging</c> fixed here. Verdicts for all 13 are in
/// SPEC-HARVEST-FINDINGS-2026-07-30.md.
/// </summary>
public class Task188SpecificationPagingLowFindingsTests
{
    public class W : AbstractModel { public string? Name { get; set; } public int Qty { get; set; } }

    private sealed class Is : Specification<W>
    {
        private readonly Expression<Func<W, bool>>? _e;
        public Is(Expression<Func<W, bool>>? e) => _e = e;
        public override Expression<Func<W, bool>> ToExpression() => _e!;
    }

    private sealed class Repo : AbstractBulkRepository<W>
    {
        public int? LastLimit;
        public Repo(InMemoryStore<W> store) : base(store) { }
        public override IEnumerable<W> Read(Expression<Func<W, bool>>? filter = null, Stores.OrderBy<W>? orderBy = null, int? limit = null, int? offset = null)
        {
            LastLimit = limit;
            return base.Read(filter, orderBy, limit, offset);
        }
    }

    // ── SH-L268 ──

    [Fact]
    public void RuleSpecification_refuses_a_null_rule_or_rule_set_by_name()
    {
        ((Action)(() => new RuleSpecification<W>((IRule)null!))).Should().Throw<ArgumentNullException>().WithParameterName("rule");
        ((Action)(() => new RuleSpecification<W>((RuleSet)null!))).Should().Throw<ArgumentNullException>().WithParameterName("ruleSet");
    }

    // ── SH-L272 / SH-L273 ──

    [Fact]
    public void Composites_compose_further_and_a_null_operand_is_named()
    {
        Specification<W> a = new Is(x => x.Qty > 1), b = new Is(x => x.Qty < 10), c = new Is(x => x.Name == "x");
        var chained = a.And(b).Or(c);                 // compiles only because And returns Specification<W>
        var operators = (a & b) & !c;
        chained.IsSatisfiedBy(new W { Qty = 5 }).Should().BeTrue();
        operators.IsSatisfiedBy(new W { Qty = 5, Name = "x" }).Should().BeFalse();

        ((Action)(() => { var _ = (Specification<W>)null! & b; })).Should().Throw<ArgumentNullException>().WithParameterName("left");
        ((Action)(() => { var _ = !(Specification<W>)null!; })).Should().Throw<ArgumentNullException>().WithParameterName("spec");
    }

    // ── SH-L274 ──

    [Fact]
    public void A_composite_refuses_an_operand_whose_expression_is_null_instead_of_dropping_it()
    {
        var and = new AndSpecification<W>(new Is(null), new Is(x => x.Qty > 1));
        ((Action)(() => and.ToExpression())).Should().Throw<InvalidOperationException>().WithMessage("*returned null*");
        var or = new OrSpecification<W>(new Is(null), new Is(x => x.Qty > 1));
        ((Action)(() => or.ToExpression())).Should().Throw<InvalidOperationException>();
    }

    // ── SH-L275 / SH-L276 / SH-L277 ──

    [Fact]
    public void A_paged_result_copies_its_items_refuses_null_and_never_counts_negative_pages()
    {
        var items = new List<W> { new() };
        var page = new PagedResult<W>(items, 1, 1, 20);
        items.Add(new W());
        page.Items.Should().HaveCount(1, "the page is a copy");
        ((Action)(() => new PagedResult<W>(null!, 0, 1, 20))).Should().Throw<ArgumentNullException>();

        var huge = new PagedResult<W>(Array.Empty<W>(), 3_000_000_000L, 1, 1);
        huge.TotalPages.Should().Be(int.MaxValue);
        huge.HasNextPage.Should().BeTrue();

        var empty = PagedResult<W>.Empty(0, 0);
        (empty.Page, empty.PageSize).Should().Be((1, 1));
    }

    // ── SH-L278 (the user's decision: a cap, 1000 by default) ──

    [Fact]
    public void The_paging_wrappers_cap_the_page_size()
    {
        var repo = new Repo(new InMemoryStore<W>());
        new PagedRepositoryWrapper<W>(repo).ReadPaged(pageSize: int.MaxValue).PageSize.Should().Be(PagedRepositoryWrapper<W>.DefaultMaxPageSize);
        repo.LastLimit.Should().Be(1000);
        new PagedRepositoryWrapper<W>(repo, maxPageSize: 5000).ReadPaged(pageSize: 4000).PageSize.Should().Be(4000);
        ((Action)(() => new PagedRepositoryWrapper<W>(repo, maxPageSize: 0))).Should().Throw<ArgumentOutOfRangeException>();
    }

    // ── SH-L280 ──

    [Fact]
    public void A_rule_with_no_field_is_read_as_naming_no_property()
    {
        // The constructor refuses a null field (TASK-181, SH-L334); a rule read from data can still carry one through the setter.
        var spec = new RuleSpecification<W>(new Rule("Name", ComparisonOperator.Equal, "a") { Field = null! });
        var expression = spec.ToExpression();
        expression.Compile()(new W { Name = "a" }).Should().BeFalse("an unresolved field matches nothing in the translator");
        var evaluate = () => spec.IsSatisfiedBy(new W { Name = "a" });
        evaluate.Should().NotThrow<NullReferenceException>().And.NotThrow<ArgumentNullException>();
    }
}
