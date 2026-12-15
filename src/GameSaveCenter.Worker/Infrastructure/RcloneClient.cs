using GameSaveCenter.Worker.Configuration;

namespace GameSaveCenter.Worker.Infrastructure;

/// <summary>Safe, one-way Rclone adapter. It never calls sync, move, delete or purge.</summary>
public sealed class RcloneClient
{
    private const int MaxDeviceStateFiles = 64;
    private static readonly HashSet<string> AllowedCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "copy", "check", "lsf", "cat", "version"
    };
    private readonly WorkerOptions _options;
    private readonly Func<string, IEnumerable<string>, string?, TimeSpan, CancellationToken, Task<ProcessResult>> _runProcess;

    public RcloneClient(WorkerOptions options, ExternalProcessRunner runner)
        : this(options, runner.RunAsync)
    {
    }

    internal RcloneClient(WorkerOptions options, Func<string, IEnumerable<string>, string?, TimeSpan, CancellationToken, Task<ProcessResult>> runProcess)
    {
        _options = options;
        _runProcess = runProcess;
    }

    public bool IsAvailable => !string.IsNullOrWhiteSpace(_options.RcloneExecutable) && File.Exists(_options.RcloneExecutable);
    public bool IsConfigured => IsAvailable && !string.IsNullOrWhiteSpace(_options.RcloneDestination);

    /// <summary>
    /// Copy/check an explicit, literal allowlist only. Never transfer an empty list or
    /// let a path inject another line, a drive, traversal, or a link into the manifest.
    /// </summary>
    internal async Task<ProcessResult> TransferFilesAsync(string localDirectory, string remoteSubPath,
        IReadOnlyCollection<string> relativePaths, bool verify, CancellationToken token,
        Func<CancellationToken, Task>? beforeStart = null)
    {
        if (!IsConfigured) return ProcessResult.Failed(-1, string.Empty, "Rclone is not configured.");
        if (relativePaths.Count == 0 || !Path.IsPathFullyQualified(localDirectory))
            throw new InvalidDataException("A rooted local directory and a non-empty allowlist are required.");
        var root = Path.GetFullPath(localDirectory);
        for (var directory = root; directory != null; directory = Path.GetDirectoryName(directory))
            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Transfer root cannot cross a reparse point.");
        var lines = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in relativePaths)
        {
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path) || path.Any(char.IsControl)
                || path.Contains(':') || (!OperatingSystem.IsWindows() && path.Contains('\\')))
                throw new InvalidDataException("Invalid relative transfer path.");
            var line = path.Replace('\\', '/');
            var current = root;
            foreach (var part in line.Split('/'))
            {
                if (string.IsNullOrWhiteSpace(part) || part is "." or ".." || part.EndsWith('.') || part.EndsWith(' '))
                    throw new InvalidDataException("Invalid transfer path component.");
                current = Path.Combine(current, part);
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Transfer path cannot cross a reparse point.");
            }
            if (!File.Exists(current) || !lines.Add(line))
                throw new InvalidDataException("Transfer path must identify a unique file.");
        }
        if (lines.Count == 0) throw new InvalidDataException("An empty transfer is not allowed.");
        var configuredDestination = _options.RcloneDestination;
        var executable = _options.RcloneExecutable;
        var destination = CombineRemote(configuredDestination, remoteSubPath);
        var manifest = Path.Combine(Path.GetTempPath(), $"gsc-files-{Guid.NewGuid():N}.txt");
        var fileOptions = new FileStreamOptions
        {
            Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None, Options = FileOptions.Asynchronous
        };
        if (!OperatingSystem.IsWindows()) fileOptions.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        var file = new FileStream(manifest, fileOptions);
        try
        {
            await using (file)
            await using (var writer = new StreamWriter(file, new System.Text.UTF8Encoding(false), leaveOpen: true))
            {
                foreach (var line in lines)
                    await writer.WriteLineAsync(line.AsMemory(), token).ConfigureAwait(false);
            }
            // Rclone opens the list read-only. Re-open with read sharing only and
            // verify its exact contents before authorizing the process.
            using var reader = new StreamReader(new FileStream(manifest, FileMode.Open, FileAccess.Read, FileShare.Read),
                new System.Text.UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: false);
            foreach (var line in lines)
                if (!string.Equals(line, await reader.ReadLineAsync(token).ConfigureAwait(false), StringComparison.Ordinal))
                    throw new InvalidDataException("Transfer manifest changed.");
            if (!reader.EndOfStream) throw new InvalidDataException("Unexpected transfer manifest entries.");
            var arguments = verify
                ? new[] { "check", root, destination, "--files-from-raw", manifest, "--one-way" }
                : new[] { "copy", root, destination, "--files-from-raw", manifest, "--no-traverse", "--checksum", "--check-first", "--stats-one-line" };
            if (beforeStart != null) await beforeStart(token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (!string.Equals(configuredDestination, _options.RcloneDestination, StringComparison.Ordinal)
                || !string.Equals(executable, _options.RcloneExecutable, StringComparison.Ordinal))
                throw new InvalidDataException("Rclone configuration changed while preparing the transfer.");
            return await RunSafeAsync(arguments, TimeSpan.FromHours(verify ? 1 : 2), token).ConfigureAwait(false);
        }
        finally
        {
            try { File.Delete(manifest); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Trace.TraceWarning("Could not remove temporary Rclone list: {0}", ex.GetType().Name);
            }
        }
    }

    public Task<ProcessResult> CopyAsync(string localDirectory, string remoteSubPath, CancellationToken token)
    {
        if (!IsConfigured) return Task.FromResult(ProcessResult.Failed(-1, string.Empty, "Rclone is not configured."));
        var destination = CombineRemote(_options.RcloneDestination, remoteSubPath);
        return RunSafeAsync(
            new[] { "copy", localDirectory, destination, "--checksum", "--check-first", "--create-empty-src-dirs", "--stats-one-line" },
            TimeSpan.FromHours(2), token);
    }

    public Task<ProcessResult> CheckAsync(string localDirectory, string remoteSubPath, CancellationToken token)
    {
        if (!IsConfigured) return Task.FromResult(ProcessResult.Failed(-1, string.Empty, "Rclone is not configured."));
        var destination = CombineRemote(_options.RcloneDestination, remoteSubPath);
        return RunSafeAsync(
            new[] { "check", localDirectory, destination, "--one-way", "--size-only" },
            TimeSpan.FromHours(1), token);
    }

    /// <summary>Verifies a staged download using provider hashes whenever Rclone can obtain them.</summary>
    public Task<ProcessResult> ChecksumCheckAsync(string localDirectory, string remoteSubPath, CancellationToken token)
    {
        if (!IsConfigured) return Task.FromResult(ProcessResult.Failed(-1, string.Empty, "Rclone is not configured."));
        return RunSafeAsync(
            BuildChecksumCheckArguments(_options.RcloneDestination, remoteSubPath, localDirectory),
            TimeSpan.FromHours(1), token);
    }

    /// <summary>Copies a remote directory into a new local staging directory. It never writes to the remote.</summary>
    public Task<ProcessResult> DownloadAsync(string remoteSubPath, string localDirectory, CancellationToken token)
    {
        if (!IsConfigured) return Task.FromResult(ProcessResult.Failed(-1, string.Empty, "Rclone is not configured."));
        var source = CombineRemote(_options.RcloneDestination, remoteSubPath);
        return RunSafeAsync(
            new[] { "copy", source, localDirectory, "--checksum", "--check-first", "--create-empty-src-dirs", "--stats-one-line" },
            TimeSpan.FromHours(2), token);
    }

    internal Task<ProcessResult> ListBackupMappingsAsync(string remoteSubPath, CancellationToken token) =>
        RunSafeAsync(new[] { "lsf", CombineRemote(_options.RcloneDestination, remoteSubPath),
            "--recursive", "--files-only", "--max-depth", "2", "--include", "*/mapping.yaml" },
            TimeSpan.FromMinutes(2), token);

    internal Task<ProcessResult> ReadBackupMappingAsync(string remoteSubPath, string path, CancellationToken token) =>
        RunSafeAsync(new[] { "cat", CombineRemote(_options.RcloneDestination, Path.Combine(remoteSubPath, path)) },
            TimeSpan.FromMinutes(1), token);

    internal async Task<ProcessResult> DownloadBackupFilesAsync(string remoteSubPath, string localDirectory,
        Services.BackupCloudScope scope, CancellationToken token)
    {
        if (!IsConfigured || scope.Files.Count < 2 || !Path.IsPathFullyQualified(localDirectory))
            throw new InvalidDataException("A verified, non-empty game scope and isolated destination are required.");
        var source = CombineRemote(_options.RcloneDestination, remoteSubPath);
        var directory = Directory.CreateTempSubdirectory("gsc-download-");
        var list = Path.Combine(directory.FullName, "files.txt");
        try
        {
            foreach (var path in scope.Files)
            {
                if (!path.StartsWith(scope.Folder + "/", StringComparison.Ordinal)) throw new InvalidDataException();
                foreach (var part in path.Split('/')) Services.BackupCloudScope.RequireSegment(part);
            }
            await File.WriteAllLinesAsync(list, scope.Files, new System.Text.UTF8Encoding(false), token).ConfigureAwait(false);
            return await RunSafeAsync(
                new[] { "copy", source, localDirectory, "--files-from-raw", list, "--no-traverse", "--checksum", "--check-first" },
                TimeSpan.FromHours(2), token).ConfigureAwait(false);
        }
        finally
        {
            File.Delete(list);
            directory.Delete();
        }
    }

    /// <summary>Lists remote sidecar paths. This is read-only and never modifies the remote.</summary>
    internal async Task<(ProcessResult Result, IReadOnlyList<string> Paths, bool HasMore)> ListDeviceStateFilesAsync(CancellationToken token)
    {
        if (!IsConfigured)
            return (ProcessResult.Failed(-1, string.Empty, "Rclone is not configured."), Array.Empty<string>(), false);

        var result = await RunSafeAsync(
            new[] { "lsf", _options.RcloneDestination, "--recursive", "--files-only", "--include", "*/DeviceState/*.json" },
            TimeSpan.FromMinutes(2), token).ConfigureAwait(false);
        if (!result.Success)
            return (result, Array.Empty<string>(), false);

        var paths = result.StandardOutput.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim()).Where(x => x.Length > 0).Take(MaxDeviceStateFiles + 1).ToArray();
        return paths.Length > MaxDeviceStateFiles
            ? (result, paths[..MaxDeviceStateFiles], true)
            : (result, paths, false);
    }

    /// <summary>Performs a bounded read-only remote probe without uploading or changing files.</summary>
    public Task<ProcessResult> ProbeRemoteAsync(CancellationToken token)
    {
        if (!IsConfigured) return Task.FromResult(ProcessResult.Failed(-1, string.Empty, "Rclone is not configured."));
        return RunSafeAsync(
            new[] { "lsf", _options.RcloneDestination, "--max-depth", "1", "--files-only" },
            TimeSpan.FromMinutes(2), token);
    }

    /// <summary>Reads a small JSON sidecar; callers enforce their own schema and size limits.</summary>
    internal Task<ProcessResult> ReadDeviceStateFileAsync(string remoteRelativePath, CancellationToken token)
    {
        if (!IsConfigured)
            return Task.FromResult(ProcessResult.Failed(-1, string.Empty, "Rclone is not configured."));

        return RunSafeAsync(new[] { "cat", CombineRemote(_options.RcloneDestination, remoteRelativePath) },
            TimeSpan.FromMinutes(1), token);
    }

    public async Task<string> GetVersionAsync(CancellationToken token)
    {
        if (!IsAvailable) return string.Empty;
        var result = await RunSafeAsync(new[] { "version" }, TimeSpan.FromSeconds(15), token).ConfigureAwait(false);
        return result.Success ? result.StandardOutput.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty : string.Empty;
    }

    private static string CombineRemote(string root, string child)
    {
        var separator = root.EndsWith(":", StringComparison.Ordinal) || root.EndsWith("/", StringComparison.Ordinal) ? string.Empty : "/";
        return root + separator + child.Replace('\\', '/').TrimStart('/');
    }

    internal static string[] BuildChecksumCheckArguments(string remoteRoot,string remoteSubPath,string localDirectory)
        =>new[] { "check", CombineRemote(remoteRoot,remoteSubPath), localDirectory, "--one-way" };

    internal static bool IsAllowedCommand(IReadOnlyList<string>? arguments)
        => arguments is { Count: > 0 } && AllowedCommands.Contains(arguments[0]);

    private Task<ProcessResult> RunSafeAsync(IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken token)
    {
        if (!IsAllowedCommand(arguments))
            return Task.FromResult(ProcessResult.Failed(-1, string.Empty, "Rclone command is outside the one-way safety allowlist."));
        return _runProcess(_options.RcloneExecutable, arguments, null, timeout, token);
    }
}
