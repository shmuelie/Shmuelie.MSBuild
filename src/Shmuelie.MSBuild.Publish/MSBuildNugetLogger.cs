// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NuGet.Common;
using Task = System.Threading.Tasks.Task;

namespace Shmuelie.MSBuild.Publish;

internal sealed class MSBuildNugetLogger : LoggerBase
{
    private readonly TaskLoggingHelper taskLoggingHelper;

    public MSBuildNugetLogger(TaskLoggingHelper taskLoggingHelper)
    {
        this.taskLoggingHelper = taskLoggingHelper;
    }

    public override void Log(ILogMessage message)
    {
        string? code = message.Code == NuGetLogCode.Undefined ? null : $"NU{(int)message.Code}";
        string text = message.Message ?? string.Empty;

        switch (message.Level)
        {
            case LogLevel.Error:
                taskLoggingHelper.LogError(null, code, null, message.ProjectPath, 0, 0, 0, 0, "{0}", text);
                break;
            case LogLevel.Warning:
                taskLoggingHelper.LogWarning(message.WarningLevel.ToString(), code, null, message.ProjectPath, 0, 0, 0, 0, "{0}", text);
                break;
            case LogLevel.Minimal:
                taskLoggingHelper.LogMessage(null, code, null, message.ProjectPath, 0, 0, 0, 0, MessageImportance.High, "{0}", text);
                break;
            case LogLevel.Information:
                taskLoggingHelper.LogMessage(null, code, null, message.ProjectPath, 0, 0, 0, 0, MessageImportance.Normal, "{0}", text);
                break;
            case LogLevel.Verbose:
            case LogLevel.Debug:
                taskLoggingHelper.LogMessage(null, code, null, message.ProjectPath, 0, 0, 0, 0, MessageImportance.Low, "{0}", text);
                break;
        }
    }

    public override Task LogAsync(ILogMessage message)
    {
        Log(message);
        return Task.CompletedTask;
    }
}