// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Build.Framework;
using NuGet.Commands;
using NuGet.Configuration;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.Publish;

/// <summary>
/// An MSBuild task that pushes one or more NuGet packages to a local or remote package source.
/// </summary>
/// <seealso cref="MSBuildTask"/>
/// <seealso cref="ICancelableTask"/>
public sealed class NugetPublish : MSBuildTask, ICancelableTask, IDisposable
{
    private readonly CancellationTokenSource cancellationTokenSource = new CancellationTokenSource();
    private bool disposed;

    /// <summary>
    /// Gets or sets the file paths to the packages to be pushed.
    /// </summary>
    [Required]
    public ITaskItem[] PackagePaths { get; set; } = [];

    /// <summary>
    /// Gets or sets the server URL or local folder path to push packages to.
    /// </summary>
    public ITaskItem? Source { get; set; }

    /// <summary>
    /// Gets or sets the API key for the package server.
    /// </summary>
    public ITaskItem? ApiKey { get; set; }

    /// <summary>
    /// Gets or sets the symbol server URL.
    /// </summary>
    public ITaskItem? SymbolSource { get; set; }

    /// <summary>
    /// Gets or sets the API key for the symbol server.
    /// </summary>
    public ITaskItem? SymbolApiKey { get; set; }

    /// <summary>
    /// Gets or sets the timeout for pushing to a server in seconds.
    /// </summary>
    /// <remarks><para>Defaults to 300 seconds (5 minutes). Specifying 0 applies the default value.</para></remarks>
    public int TimeoutSeconds { get; set; } = 300;

    /// <summary>
    /// Gets or sets a value indicating whether to disable buffering when pushing to an HTTP(S) server to reduce memory usage.
    /// </summary>
    public bool DisableBuffering { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to skip pushing symbol packages even if present.
    /// </summary>
    public bool NoSymbols { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to avoid appending <c>api/v2/package</c> to the source URL.
    /// </summary>
    public bool NoServiceEndpoint { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to treat any 409 Conflict response as a warning so pushing can continue.
    /// </summary>
    public bool SkipDuplicate { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to allow pushing over insecure HTTP connections.
    /// </summary>
    public bool AllowInsecureConnections { get; set; }

    /// <inheritdoc />
    public void Cancel()
    {
        if (!disposed)
        {
            cancellationTokenSource.Cancel();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (!disposed)
        {
            disposed = true;
            cancellationTokenSource.Dispose();
        }
    }

    /// <inheritdoc />
    public override bool Execute()
    {
        if (PackagePaths is null || PackagePaths.Length == 0)
        {
            Log.LogError(null, "SHMP1001", null, null, 0, 0, 0, 0, "At least one package path must be specified in PackagePaths.");
            return false;
        }

        if (cancellationTokenSource.IsCancellationRequested)
        {
            return false;
        }

        BuildEngine3?.Yield();

        try
        {
            System.Threading.Tasks.Task.Run(ExecuteAsync, cancellationTokenSource.Token)
                .GetAwaiter()
                .GetResult();
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception ex)
        {
            Log.LogErrorFromException(ex, showStackTrace: false, showDetail: true, file: null);
            return false;
        }
        finally
        {
            BuildEngine3?.Reacquire();
        }

        return !cancellationTokenSource.IsCancellationRequested && !Log.HasLoggedErrors;
    }

    private System.Threading.Tasks.Task ExecuteAsync()
    {
        string? projectDirectory = !string.IsNullOrWhiteSpace(BuildEngine?.ProjectFileOfTaskNode)
            ? Path.GetDirectoryName(BuildEngine.ProjectFileOfTaskNode)
            : null;
        string settingsRoot = string.IsNullOrWhiteSpace(projectDirectory)
            ? Directory.GetCurrentDirectory()
            : projectDirectory;

        ISettings settings = Settings.LoadDefaultSettings(settingsRoot);
        return PushRunner.Run(
            settings,
            new PackageSourceProvider(settings),
            PackagePaths.Select(pp => pp.ItemSpec).ToArray(),
            Source?.ItemSpec,
            ApiKey?.ItemSpec,
            SymbolSource?.ItemSpec,
            SymbolApiKey?.ItemSpec,
            TimeoutSeconds,
            DisableBuffering,
            NoSymbols,
            NoServiceEndpoint,
            SkipDuplicate,
            AllowInsecureConnections,
            new MSBuildNugetLogger(Log));
    }
}