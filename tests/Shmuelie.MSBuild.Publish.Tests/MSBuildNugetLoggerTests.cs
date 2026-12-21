// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NuGet.Common;
using Task = System.Threading.Tasks.Task;

namespace Shmuelie.MSBuild.Publish.Tests;

public sealed class MSBuildNugetLoggerTests
{
    [Fact]
    public void Log_RoutesLevelsAndCodesCorrectly()
    {
        MockBuildEngine engine = new MockBuildEngine();
        TaskLoggingHelper helper = new TaskLoggingHelper(engine, nameof(NugetPublish));
        MSBuildNugetLogger logger = new MSBuildNugetLogger(helper);

        logger.Log(new LogMessage(LogLevel.Error, "push failed", NuGetLogCode.NU5000));
        logger.Log(new LogMessage(LogLevel.Warning, "duplicate skipped", NuGetLogCode.NU5100));
        logger.Log(new LogMessage(LogLevel.Minimal, "minimal info"));
        logger.Log(new LogMessage(LogLevel.Information, "normal info"));
        logger.Log(new LogMessage(LogLevel.Verbose, "verbose info"));
        logger.Log(new LogMessage(LogLevel.Debug, "debug info"));

        BuildErrorEventArgs error = Assert.Single(engine.Errors);
        Assert.Equal("NU5000", error.Code);
        Assert.Equal("push failed", error.Message);

        BuildWarningEventArgs warning = Assert.Single(engine.Warnings);
        Assert.Equal("NU5100", warning.Code);
        Assert.Equal("duplicate skipped", warning.Message);

        Assert.Equal(4, engine.Messages.Count);
        Assert.Equal(MessageImportance.High, engine.Messages[0].Importance);
        Assert.Null(engine.Messages[0].Code);
        Assert.Equal(MessageImportance.Normal, engine.Messages[1].Importance);
        Assert.Equal(MessageImportance.Low, engine.Messages[2].Importance);
        Assert.Equal(MessageImportance.Low, engine.Messages[3].Importance);
    }

    [Fact]
    public async Task LogAsync_DelegatesToLog()
    {
        MockBuildEngine engine = new MockBuildEngine();
        TaskLoggingHelper helper = new TaskLoggingHelper(engine, nameof(NugetPublish));
        MSBuildNugetLogger logger = new MSBuildNugetLogger(helper);

        await logger.LogAsync(new LogMessage(LogLevel.Information, "async message"));

        BuildMessageEventArgs message = Assert.Single(engine.Messages);
        Assert.Equal("async message", message.Message);
    }
}