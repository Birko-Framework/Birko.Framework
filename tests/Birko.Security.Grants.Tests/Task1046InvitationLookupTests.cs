using Birko.Security.Grants.Internal;
using Birko.Security.Grants.Models;
using Birko.Security.Grants.Services;
using FluentAssertions;
using Xunit;
using static Birko.Security.Grants.Tests.GrantsFixture;

namespace Birko.Security.Grants.Tests;

/// <summary>
/// TASK-1046 (for Presenter's sharing, its TASK-062): a share dialog lists a resource's pending invitations beside its
/// grantees, and an invitation link page reads the invitation's state from its token before sign-in, without redeeming
/// it. The user's decisions (2026-12-06): the listing checks no caller, like <c>ListGranteesAsync</c>; the token lookup
/// reveals the state and what the invitation offers, never the email, the inviter or the hash.
/// </summary>
public class Task1046InvitationLookupTests
{
    private readonly SignInFixture _f = new();
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _resource = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();
    private readonly Guid _tenant = Guid.NewGuid();

    public Task1046InvitationLookupTests()
    {
        _f.Grants.SeedAsync(_owner, Presentation, _resource, "owner").GetAwaiter().GetResult();
        _f.Grants.SeedAsync(_owner, Presentation, _other, "owner").GetAwaiter().GetResult();
    }

    /// <summary>Written straight to the store, for the shapes the service would refuse this owner (type-wide, other tenant).</summary>
    private async Task<Invitation> StoreAsync(Guid? resourceId, Guid? tenant = null, string email = "x@example.com")
    {
        var invitation = new Invitation
        {
            Email = email, ResourceType = Presentation, ResourceId = resourceId, Role = "viewer", TenantGuid = tenant,
            TokenHash = TokenHasher.Hash(TokenHasher.NewToken()), InvitedBy = _owner,
            CreatedAt = _f.Grants.Clock.UtcNow, ExpiresAt = _f.Grants.Clock.UtcNow + TimeSpan.FromDays(7),
        };
        await _f.InvitationStore.CreateAsync(invitation);
        return invitation;
    }

    private async Task<IReadOnlyList<string>> PendingEmailsAsync(Guid? tenant = null)
        => (await _f.Invitations.ListPendingForResourceAsync(Presentation, _resource, tenant)).Select(e => e.Invitation.Email).OrderBy(e => e).ToList();

    [Fact]
    public async Task Listing_ShowsThePendingInvitationsOnTheResource_AndNotAnotherResources()
    {
        await _f.Invitations.CreateAsync(_owner, "a@example.com", Presentation, _resource, "editor");
        await _f.Invitations.CreateAsync(_owner, "b@example.com", Presentation, _resource, "viewer");
        await _f.Invitations.CreateAsync(_owner, "c@example.com", Presentation, _other, "viewer");

        var listed = await _f.Invitations.ListPendingForResourceAsync(Presentation, _resource);

        listed.Select(e => e.Invitation.Email).Should().BeEquivalentTo("a@example.com", "b@example.com");
        listed.Should().OnlyContain(e => !e.IsTypeWide);
        listed.Single(e => e.Invitation.Email == "a@example.com").Invitation.Role.Should().Be("editor");
    }

    [Fact]
    public async Task Listing_LeavesOutRedeemedRevokedAndExpiredInvitations()
    {
        await _f.Invitations.CreateAsync(_owner, "pending@example.com", Presentation, _resource, "viewer");
        await _f.Invitations.CreateAsync(_owner, "used@example.com", Presentation, _resource, "viewer");
        await _f.SignInAsync(Guid.NewGuid(), "used@example.com", verified: true);
        var revoked = await _f.Invitations.CreateAsync(_owner, "revoked@example.com", Presentation, _resource, "viewer");
        await _f.Invitations.RevokeAsync(_owner, revoked.Invitation.Guid!.Value);

        (await PendingEmailsAsync()).Should().Equal("pending@example.com");

        _f.Grants.Clock.Advance(TimeSpan.FromDays(7));
        (await PendingEmailsAsync()).Should().BeEmpty("an invitation expires at its ExpiresAt");
    }

    [Fact]
    public async Task Listing_IncludesATypeWideInvitation_MarkedAsSuch_AsTheGranteeListDoes()
    {
        await StoreAsync(null, email: "everything@example.com");

        var listed = await _f.Invitations.ListPendingForResourceAsync(Presentation, _resource);

        listed.Should().ContainSingle().Which.IsTypeWide.Should().BeTrue();
    }

    [Fact]
    public async Task Listing_IsInTenantScope_AnUntenantedListNeverShowsATenantsInvitation()
    {
        await StoreAsync(_resource, null, "plain@example.com");
        await StoreAsync(_resource, _tenant, "tenant@example.com");
        await StoreAsync(_resource, Guid.NewGuid(), "elsewhere@example.com");

        (await PendingEmailsAsync()).Should().Equal("plain@example.com");
        (await PendingEmailsAsync(_tenant)).Should().Equal("plain@example.com", "tenant@example.com");
    }

    [Fact]
    public async Task Listing_AnUndeclaredResourceType_IsAConfigurationError()
    {
        var list = () => _f.Invitations.ListPendingForResourceAsync("nonsense", _resource);

        await list.Should().ThrowAsync<GrantConfigurationException>();
    }

    [Fact]
    public async Task Describe_APendingInvitation_SaysWhatItOffers_AndRedeemsNothing()
    {
        var created = await _f.Invitations.CreateAsync(_owner, "jana@example.com", Presentation, _resource, "editor");

        var described = await _f.Invitations.DescribeAsync(created.Token);

        described.Should().Be(new InvitationDescription(InvitationState.Pending, Presentation, _resource, "editor", null,
            _f.Grants.Clock.UtcNow + TimeSpan.FromDays(7)));
        var stored = (await _f.AllInvitationsAsync()).Single();
        stored.RedeemedAt.Should().BeNull();
        stored.RedeemedBy.Should().BeNull();
    }

    [Fact]
    public async Task Describe_RevealsNeitherTheEmail_NorTheInviter_NorTheHash()
    {
        typeof(InvitationDescription).GetProperties().Select(p => p.Name).Should().BeEquivalentTo(
            nameof(InvitationDescription.State), nameof(InvitationDescription.ResourceType), nameof(InvitationDescription.ResourceId),
            nameof(InvitationDescription.Role), nameof(InvitationDescription.TenantGuid), nameof(InvitationDescription.ExpiresAt));
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Describe_ReportsExpiredUsedAndRevoked()
    {
        var expired = await _f.Invitations.CreateAsync(_owner, "e@example.com", Presentation, _resource, "viewer");
        var used = await _f.Invitations.CreateAsync(_owner, "u@example.com", Presentation, _resource, "viewer");
        var revoked = await _f.Invitations.CreateAsync(_owner, "r@example.com", Presentation, _resource, "viewer");
        await _f.SignInAsync(Guid.NewGuid(), "u@example.com", verified: true);
        await _f.Invitations.RevokeAsync(_owner, revoked.Invitation.Guid!.Value);
        _f.Grants.Clock.Advance(TimeSpan.FromDays(7));

        (await _f.Invitations.DescribeAsync(expired.Token))!.State.Should().Be(InvitationState.Expired);
        (await _f.Invitations.DescribeAsync(used.Token))!.State.Should().Be(InvitationState.Redeemed, "used, even though it is past its expiry now");
        (await _f.Invitations.DescribeAsync(revoked.Token))!.State.Should().Be(InvitationState.Revoked);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-token")]
    public async Task Describe_AnUnknownOrBlankToken_IsNull(string token)
    {
        await _f.Invitations.CreateAsync(_owner, "jana@example.com", Presentation, _resource, "viewer");

        (await _f.Invitations.DescribeAsync(token)).Should().BeNull();
    }

    [Fact]
    public async Task Describe_ToleratesSpacesAroundAPastedToken()
    {
        var created = await _f.Invitations.CreateAsync(_owner, "jana@example.com", Presentation, _resource, "viewer");

        (await _f.Invitations.DescribeAsync($"  {created.Token}\n"))!.State.Should().Be(InvitationState.Pending);
    }
}
