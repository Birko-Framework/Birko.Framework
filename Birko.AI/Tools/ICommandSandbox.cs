using Birko.Helpers;

namespace Birko.AI.Tools
{
    /// <summary>
    /// Turns the request <see cref="RunCommandTool"/> built into the one that actually runs (TASK-1076, for DraCode's
    /// TASK-245): a clean environment, a wrapper such as <see cref="BubblewrapSandbox"/>, or both. The request carries the
    /// working directory, so one sandbox can decide per workspace.
    /// </summary>
    public interface ICommandSandbox
    {
        /// <summary>The request to run in place of <paramref name="request"/>; never null.</summary>
        ProcessRunRequest Prepare(ProcessRunRequest request);
    }
}
