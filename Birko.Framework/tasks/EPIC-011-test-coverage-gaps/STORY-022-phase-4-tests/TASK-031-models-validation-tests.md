---
id: TASK-031
feature: FEATURE-011
parent: STORY-022
status: done
priority: P2
assignee: ai
created: 2026-05-28
depends-on: []
blocks: []
pr: null
github-issue: null
jira-key: null
---

# Birko.Models.* validation tests

## Context

Lightweight tests on the `Birko.Models.*` projects — constructors, value-object invariants, contract implementations. Covers Inventory / Pricing / Users / Customers / Accounting / Product / Category.

## Acceptance criteria

- [x] `Birko.Models.Tests` (or per-domain test projects) exist for the model siblings
- [x] Value-object invariants tested (Money, MoneyWithTax, Percentage, PostalAddress, Quantity)
- [x] Contract implementations verified (ICatalogItem, IPriceable, IHierarchical etc.)
- [x] Equality / immutability / serialization round-trip where applicable
- [x] Wired into `Birko.Framework.slnx`

## Out of scope

- SQL mapping behaviour (covered by `Birko.Models.SQL.Tests` and platform tests)

## Done (2026-12-12)

Most of it already existed when picked: per-domain test projects for every model sibling (Category, Contracts,
Customers, Inventory, Pricing, Product, SEO, Users and their SQL twins), all in the `.slnx`, and `ValueObjectTests`
covering the five value objects' invariants and equality. There is no Birko.Models.Accounting project. Added:

- `Birko.Models.Tests/ValueObjectJsonTests` (7): each value object round-trips through `SystemJsonSerializer`
  (camelCase), which works only because System.Text.Json binds the single constructor by parameter name; a
  deserialized Money with a blank currency, or an address missing its city, is still refused by the constructor.
- `Birko.Models.Product.Tests/CatalogItemContractTests` (2): Product's `ICatalogItem.Code` is its SKUCode, both ways,
  and `LoadFrom` carries every contract field.
- `Birko.Models.Inventory.Tests/CatalogItemContractTests` (1): StockItem's LoadFrom and CopyTo carry them.
- `Birko.Models.Pricing.Tests/PriceableContractTests` (2): PriceListEntry's LoadFrom carries net, gross and VAT,
  nulls included.

No model stores a value object (Address converts to and from PostalAddress), so an XML round-trip, which
`XmlSerializer` cannot do without a parameterless constructor, is not reachable and was not added.

