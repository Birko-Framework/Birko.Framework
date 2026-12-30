using System; using FluentAssertions; using Xunit;
using Birko.Messaging.Email;
namespace Birko.Messaging.Tests;
/// <summary>TASK-183: Location now defaults to empty (SH-L257), so an unset SMTP host is still refused.</summary>
public class Task183SmtpHostTests
{
    [Fact] public void An_unset_host_is_refused()
    {
        var act = () => new SmtpEmailSender(new EmailSettings());
        act.Should().Throw<ArgumentException>().WithMessage("*SMTP host is required*");
    }
}
