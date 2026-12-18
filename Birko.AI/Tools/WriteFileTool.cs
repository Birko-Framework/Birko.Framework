using Birko.Helpers;

namespace Birko.AI.Tools
{
    public class WriteFileTool : Tool
    {
        public override string Name => "write_file";
        public override string Description => "Write text content to a file in the workspace. Use edit_file for existing files.";
        public override object? InputSchema => new
        {
            type = "object",
            properties = new
            {
                file_path = new { type = "string", description = "Path to the file relative to workspace root" },
                content = new { type = "string", description = "Text content to write" },
                create_directories = new { type = "boolean", description = "Create directories if they do not exist", @default = true },
                check_exists = new { type = "boolean", description = "Warn if file already exists", @default = true }
            },
            required = new[] { "file_path", "content" }
        };

        public override Task<string> ExecuteAsync(string workingDirectory, Dictionary<string, object> input, CancellationToken cancellationToken = default)
        {
            try
            {
                var filePath = input["file_path"].ToString();
                // TASK-1100: a missing content wrote an empty file and answered OK (DraCode TASK-318); an empty string is a
                // deliberate empty file, a missing or null one is not.
                if (!input.TryGetValue("content", out object? value) || value == null)
                    return Task.FromResult("Error: content is required (pass \"\" to write an empty file).");
                var content = value.ToString() ?? string.Empty;
                var createDirs = !input.TryGetValue("create_directories", out var cdv) || !bool.TryParse(cdv?.ToString(), out var cdp) || cdp;
                var checkExists = !input.TryGetValue("check_exists", out var cev) || !bool.TryParse(cev?.ToString(), out var cep) || cep;

                if (string.IsNullOrWhiteSpace(filePath))
                    throw new ArgumentException("file_path is required");

                var (root, fullPath) = WorkspacePath.Resolve(workingDirectory, filePath.Trim(), Options?.AllowedExternalPaths);

                if (!PathHelper.IsPathSafe(fullPath, root, Options?.AllowedExternalPaths))
                    return Task.FromResult("Error: Access denied. Path must be in workspace or an allowed external path.");

                if (checkExists && File.Exists(fullPath))
                    // TASK-1100: "Warning:" read as success to the agent (only "Error:" is an error), though nothing was written.
                    return Task.FromResult($"Error: File '{filePath}' already exists and was not written. Use edit_file to modify it, or call write_file with check_exists=false to overwrite.");

                var dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    if (createDirs) Directory.CreateDirectory(dir);
                    else return Task.FromResult($"Error: Directory does not exist: {dir}");
                }

                File.WriteAllText(fullPath, content);
                return Task.FromResult("OK");
            }
            catch (Exception ex)
            {
                return Task.FromResult($"Error: writing file failed: {ex.Message}");
            }
        }
    }
}
