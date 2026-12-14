namespace Birko.Data.Tagging;

/// <summary>
/// Thrown when <c>UpdateTagAsync</c> would rename a tag to a name another tag of the same tenant already has (SH-M088,
/// TASK-166, the user's decision). The name is the key <c>CreateTagAsync</c> and <c>AttachTagByNameAsync</c> resolve by,
/// so two tags sharing one would make either resolve to whichever the store returns first.
/// </summary>
/// <remarks>Derives from <see cref="InvalidOperationException"/>, as <see cref="TagNotFoundException"/> does.</remarks>
public class DuplicateTagNameException : InvalidOperationException
{
    public DuplicateTagNameException(string name, Guid? existingTagId, Exception? innerException = null)
        : base($"Another tag is already named '{name}'.", innerException)
    {
        Name = name;
        ExistingTagId = existingTagId;
    }

    /// <summary>The name that is taken.</summary>
    public string Name { get; }

    /// <summary>The tag that has it, when known (null when only the store's unique index refused the rename).</summary>
    public Guid? ExistingTagId { get; }
}
