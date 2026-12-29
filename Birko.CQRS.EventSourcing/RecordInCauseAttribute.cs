using System;

namespace Birko.CQRS.EventSourcing
{
    /// <summary>
    /// TASK-1087 (FEATURE-025 D9): marks a command property whose value is recorded in the cause of the events the command
    /// writes. Nothing else is: an unmarked property (a password, personal data) never reaches the history.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
    public sealed class RecordInCauseAttribute : Attribute
    {
    }
}
