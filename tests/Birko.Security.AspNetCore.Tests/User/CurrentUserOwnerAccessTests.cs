using System;
using System.Collections.Generic;
using System.Linq;
using Birko.Security.AspNetCore;
using FluentAssertions;
using Xunit;

namespace Birko.Security.AspNetCore.Tests.User;

/// <summary>
/// TASK-541: the ICurrentUser form of the owner-or-admin rule, a layer over <c>OwnerAccess</c> in
/// Birko.Communication.AspNetCore (where it was placed by the user's decision), as DraCode's <c>ApiOwnership</c> used it.
/// </summary>
public class CurrentUserOwnerAccessTests
{
    private sealed class FakeUser(Guid? id, params string[] permissions) : ICurrentUser
    {
        public Guid? UserGuid { get; } = id;
        public string? Email => null;
        public Guid? TenantGuid => null;
        public IReadOnlySet<string> Roles { get; } = new HashSet<string>();
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>(permissions);
        public bool IsAuthenticated => UserGuid != null;
        public string? GetClaim(string claimType) => null;
    }

    private static readonly Guid Owner = Guid.NewGuid();

    [Fact]
    public void The_owner_may_access_by_guid_and_by_string()
    {
        var user = new FakeUser(Owner);

        user.CanAccess(Owner).Should().BeTrue();
        user.CanAccess(Owner.ToString("D")).Should().BeTrue();
    }

    [Fact]
    public void Another_user_may_not()
    {
        var user = new FakeUser(Guid.NewGuid());

        user.CanAccess(Owner).Should().BeFalse();
        user.CanAccess(Owner.ToString("D")).Should().BeFalse();
    }

    [Fact]
    public void The_wildcard_or_the_named_view_all_permission_sees_everything()
    {
        new FakeUser(Guid.NewGuid(), "*").CanAccess(Owner).Should().BeTrue();
        new FakeUser(Guid.NewGuid(), "runs:view_all").CanAccess(Owner, "runs:view_all").Should().BeTrue();
        new FakeUser(Guid.NewGuid(), "runs:view_all").CanAccess(Owner).Should().BeFalse("without the name it is just a permission");
        new FakeUser(null, "*").SeesEverything().Should().BeTrue();
    }

    [Fact]
    public void A_missing_caller_or_owner_never_matches()
    {
        new FakeUser(null).CanAccess((Guid?)null).Should().BeFalse();
        new FakeUser(null).CanAccess((string?)null).Should().BeFalse();
        new FakeUser(Owner).CanAccess((Guid?)null).Should().BeFalse();
        new FakeUser(Owner).CanAccess("").Should().BeFalse();
    }

    // ── TASK-1035: the string form compares the SUBJECT (the user-id claim), not only UserGuid ───────────

    private sealed class TestHttpContextAccessor : Microsoft.AspNetCore.Http.IHttpContextAccessor
    {
        public Microsoft.AspNetCore.Http.HttpContext? HttpContext { get; set; }
    }

    /// <summary>
    /// A real <see cref="ClaimsCurrentUser"/> (or <see cref="ResolvedPermissionsCurrentUser"/>) over a principal carrying
    /// <paramref name="claims"/>, with <c>UserIdClaim</c> mapped to <paramref name="userIdClaim"/>.
    /// </summary>
    private static ICurrentUser ClaimsUser(string userIdClaim, bool resolvedPermissions, params (string Type, string Value)[] claims)
    {
        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext
        {
            User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                claims.Select(c => new System.Security.Claims.Claim(c.Type, c.Value)), "test")),
        };
        var accessor = new TestHttpContextAccessor { HttpContext = http };
        var options = new ClaimMappingOptions { UserIdClaim = userIdClaim };
        return resolvedPermissions
            ? new ResolvedPermissionsCurrentUser(accessor, options)
            : new ClaimsCurrentUser(accessor, options);
    }

    private static ICurrentUser Sub(string subject) =>
        ClaimsUser(System.Security.Claims.ClaimTypes.NameIdentifier, false, (System.Security.Claims.ClaimTypes.NameIdentifier, subject));

    /// <summary>A custom ICurrentUser that knows its subject and declares it, with permissions.</summary>
    private sealed class SubjectUser(string? subject, params string[] permissions) : ICurrentUser
    {
        public Guid? UserGuid { get; } = Guid.TryParse(subject, out var g) ? g : null;
        public string? Subject => string.IsNullOrEmpty(subject) ? UserGuid?.ToString("D") : subject;
        public string? Email => null;
        public Guid? TenantGuid => null;
        public IReadOnlySet<string> Roles { get; } = new HashSet<string>();
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>(permissions);
        public bool IsAuthenticated => subject != null;
        public string? GetClaim(string claimType) => null;
    }

    [Fact]
    public void A_GitHub_subject_owns_its_own_resources_and_no_one_elses()
    {
        var user = Sub("github:4242");

        user.Subject.Should().Be("github:4242");
        user.CanAccess("github:4242").Should().BeTrue("DraCode's GitHub owners are subjects, not Guids");
        user.CanAccess("github:4243").Should().BeFalse();
        user.CanAccess("GITHUB:4242").Should().BeFalse("the comparison is ordinal");
    }

    [Fact]
    public void An_API_key_subject_owns_its_own_resources()
    {
        Sub("service:ci").CanAccess("service:ci").Should().BeTrue();
    }

    [Fact]
    public void A_Guid_subject_matches_both_as_written_and_in_its_D_form()
    {
        var id = Guid.NewGuid();

        Sub(id.ToString("D")).CanAccess(id.ToString("D")).Should().BeTrue();

        var upper = Sub(id.ToString("D").ToUpperInvariant());
        upper.Subject.Should().Be(id.ToString("D").ToUpperInvariant(), "the subject is the claim, unchanged");
        upper.CanAccess(id.ToString("D")).Should().BeTrue("a \"D\" Guid owner (Symbio) still matches, through UserGuid");
        upper.CanAccess(id.ToString("D").ToUpperInvariant()).Should().BeTrue("an owner stored raw (DraCode) matches too");

        var hex = Sub(id.ToString("N"));
        hex.CanAccess(id.ToString("N")).Should().BeTrue("a 32-hex subject stored raw keeps matching");
        hex.CanAccess(id.ToString("D")).Should().BeTrue();
        hex.CanAccess(Guid.NewGuid().ToString("D")).Should().BeFalse();
    }

    [Fact]
    public void With_no_user_id_claim_the_subject_falls_back_to_UserGuid()
    {
        var id = Guid.NewGuid();
        var user = new FakeUser(id);   // declares no Subject: the interface default

        ((ICurrentUser)user).Subject.Should().Be(id.ToString("D"));
        user.CanAccess(id.ToString("D")).Should().BeTrue();
    }

    [Fact]
    public void The_interface_default_does_not_guess_a_claim()
    {
        // A custom ICurrentUser that maps UserGuid from its own claim must not have Subject read NameIdentifier instead.
        var id = Guid.NewGuid();
        ICurrentUser user = new FakeUser(id);

        user.Subject.Should().Be(id.ToString("D"));
    }

    [Fact]
    public void An_empty_subject_never_matches_even_an_empty_owner()
    {
        var user = new SubjectUser("");

        user.Subject.Should().BeNull("an empty claim is no subject");
        user.CanAccess("").Should().BeFalse();
        user.CanAccess((string?)null).Should().BeFalse();
        new SubjectUser(null).CanAccess("github:4242").Should().BeFalse();
        ClaimsUser("sub", false).CanAccess("").Should().BeFalse();
    }

    [Fact]
    public void The_view_all_rule_is_unchanged_for_a_subject()
    {
        new SubjectUser("github:1", "*").CanAccess("github:4242").Should().BeTrue();
        new SubjectUser("github:1", "projects:view_all").CanAccess("github:4242", "projects:view_all").Should().BeTrue();
        new SubjectUser("github:1", "projects:view_all").CanAccess("github:4242").Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_claims_users_read_the_configured_user_id_claim_and_no_other(bool resolvedPermissions)
    {
        var user = ClaimsUser("sub", resolvedPermissions,
            ("sub", "github:4242"),
            (System.Security.Claims.ClaimTypes.NameIdentifier, "github:9999"));

        user.Subject.Should().Be("github:4242", "the subject is the claim UserGuid parses, as the host mapped it");
        user.CanAccess("github:4242").Should().BeTrue();
        user.CanAccess("github:9999").Should().BeFalse("NameIdentifier is not the mapped user-id claim here");
    }

    [Fact]
    public void A_null_user_is_an_argument_error()
    {
        var act = () => ((ICurrentUser)null!).CanAccess("github:1");
        act.Should().Throw<ArgumentNullException>();
        var actGuid = () => ((ICurrentUser)null!).CanAccess(Guid.NewGuid());
        actGuid.Should().Throw<ArgumentNullException>();
    }
}
