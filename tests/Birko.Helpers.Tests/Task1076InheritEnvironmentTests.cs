using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Birko.Helpers;
using FluentAssertions;
using Xunit;

namespace Birko.Helpers.Tests;

/// <summary>
/// TASK-1076 (DraCode TASK-245): every child of <see cref="ProcessRunner"/> inherited the host's environment, so a command
/// an agent ran could print the host's secrets (<c>env</c>). With <see cref="ProcessRunRequest.InheritEnvironment"/> false
/// the child starts with only the request's own entries.
/// </summary>
public class Task1076InheritEnvironmentTests
{
    private const string Secret = "BIRKO_T1076_PARENT_SECRET";
    private const string Given = "BIRKO_T1076_GIVEN";

    /// <summary>A request that prints the child's environment, on either platform, with no shell of the user's.</summary>
    private static ProcessRunRequest PrintEnvironment(bool inherit, Dictionary<string, string?> environment)
    {
        if (OperatingSystem.IsWindows())
        {
            // cmd needs SystemRoot to start; a caller that clears the environment supplies it, as the docs say.
            environment["SystemRoot"] = Environment.GetEnvironmentVariable("SystemRoot");
            return new ProcessRunRequest(Path.Combine(Environment.SystemDirectory, "cmd.exe"), ["/c", "set"])
            {
                InheritEnvironment = inherit,
                Environment = environment,
            };
        }
        return new ProcessRunRequest("/usr/bin/env", []) { InheritEnvironment = inherit, Environment = environment };
    }

    [Fact]
    public async Task Without_inheritance_the_child_sees_only_what_the_request_gives_it()
    {
        Environment.SetEnvironmentVariable(Secret, "s3cret");
        try
        {
            var result = await ProcessRunner.RunAsync(PrintEnvironment(false, new() { [Given] = "given-value", ["BIRKO_T1076_NULL"] = null }));

            result.ExitCode.Should().Be(0, result.StandardError);
            result.StandardOutput.Should().NotContain(Secret, "the parent's variable must not reach the child")
                .And.NotContain("s3cret")
                .And.Contain($"{Given}=given-value")
                .And.NotContain("BIRKO_T1076_NULL", "a null value sets nothing");
        }
        finally
        {
            Environment.SetEnvironmentVariable(Secret, null);
        }
    }

    [Fact]
    public async Task By_default_the_child_still_inherits()
    {
        Environment.SetEnvironmentVariable(Secret, "s3cret");
        try
        {
            var result = await ProcessRunner.RunAsync(PrintEnvironment(true, new()));

            result.StandardOutput.Should().Contain($"{Secret}=s3cret", "inheritance stays the default");
        }
        finally
        {
            Environment.SetEnvironmentVariable(Secret, null);
        }
    }
}
