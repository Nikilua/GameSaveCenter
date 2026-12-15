using GameSaveCenter.Contracts;
using GameSaveCenter.Worker.Configuration;
using GameSaveCenter.Worker.Persistence;

namespace GameSaveCenter.Worker.Services;

// Ludusavi treats a directory as recursive and accepts globs. Never hand a
// directory or an untrusted pattern to it, even for "top level only".
internal sealed class ManagedRuleScope(WorkerOptions options)
{
    internal const int MaximumFiles = 10000;
    private int visited;
    internal HashSet<string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);

    internal static string ExactPath(string path)
    {
        if (path.IndexOfAny("*?[]{}<>%".ToCharArray()) >= 0 || path.StartsWith(@"\\") || path.StartsWith("//")
            || path.Any(char.IsControl) || (!OperatingSystem.IsWindows() && path.Contains('\\')))
            throw new InvalidOperationException("不支持网络路径、环境变量、通配符或特殊字符。");
        var full = SqliteStateStore.NormalizeCandidatePath(path);
        if (full[(Path.GetPathRoot(full)?.Length ?? 0)..].Contains(':'))
            throw new InvalidOperationException("不支持备用数据流。");
        return full;
    }

    private static bool Within(string path, string folder) =>
        string.Equals(path, folder, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);

    private static void NoLinks(FileSystemInfo info)
    {
        if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("范围中有链接或重解析点，已停止采集。");
    }

    // Exists silently treats access errors and dangling links as absent. Only
    // allow a genuinely missing component, after validating its parents.
    private static FileAttributes? ReadAttributes(string path)
    {
        try { return File.GetAttributes(path); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    private void CheckFolder(string folder, bool allowMissing = false)
    {
        var dir = new DirectoryInfo(folder);
        if (dir.Parent?.Parent == null) throw new InvalidOperationException("请选择更具体的游戏存档子目录。");
        var ancestors = new Stack<DirectoryInfo>();
        for (var ancestor = dir; ancestor != null; ancestor = ancestor.Parent) ancestors.Push(ancestor);
        while (ancestors.TryPop(out var part))
        {
            var attributes = ReadAttributes(part.FullName);
            if (attributes == null)
            {
                if (allowMissing && part.Parent != null) break;
                throw new DirectoryNotFoundException("存档目录不存在或不可读：" + folder);
            }
            if ((attributes.Value & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
                throw new InvalidOperationException("存档路径中存在文件、链接或重解析点。");
        }
        foreach (var target in new[] { options.LudusaviBackupDirectory, options.DataDirectory,
                     options.MediaArchiveDirectory, options.LocalMirrorPath })
        {
            if (string.IsNullOrWhiteSpace(target)) continue;
            var protectedDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target));
            for (var ancestor = new DirectoryInfo(protectedDir); ancestor != null; ancestor = ancestor.Parent)
                if (ancestor.Exists) NoLinks(ancestor);
            if (Within(folder, protectedDir) || Within(protectedDir, folder))
                throw new InvalidOperationException("存档范围与备份库、工作目录、媒体库或镜像目录重叠。");
        }
        foreach (var special in new[] { Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.MyDocuments,
                     Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.ApplicationData,
                     Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.CommonApplicationData,
                     Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86,
                     Environment.SpecialFolder.Windows, Environment.SpecialFolder.System })
        {
            var protectedDir = Environment.GetFolderPath(special);
            if (protectedDir.Length > 0 && (Within(protectedDir, folder)
                || (special is Environment.SpecialFolder.Windows or Environment.SpecialFolder.System && Within(folder, protectedDir))))
                throw new InvalidOperationException("不能采集系统目录或整个个人目录，请缩小范围。");
        }
    }

    internal void IncludeCurrentRestoreTarget(string path)
    {
        var full = ExactPath(path);
        CheckFolder(Path.GetDirectoryName(full)!, allowMissing: true);
        var attributes = ReadAttributes(full);
        if (attributes == null) return;
        if ((attributes.Value & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
            throw new InvalidOperationException("恢复目标是目录、链接或重解析点。");
        AddFile(full);
    }

    private void AddFile(string path)
    {
        Files.Add(ExactPath(path));
        if (Files.Count > MaximumFiles) throw new InvalidOperationException("文件超过 10,000 个，请缩小范围。");
    }

    internal void Add(ManagedSaveRuleDto rule, CancellationToken token)
    {
        var root = ExactPath(rule.Path);
        CheckFolder(root);
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(root));
        rule.FileCount = 0;
        rule.TotalBytes = 0;
        while (pending.TryPop(out var folder))
        {
            token.ThrowIfCancellationRequested();
            NoLinks(folder);
            foreach (var item in folder.EnumerateFileSystemInfos())
            {
                token.ThrowIfCancellationRequested();
                if (++visited > 25000) throw new InvalidOperationException("目录范围过大，请缩小范围。");
                NoLinks(item);
                if (item is DirectoryInfo sub)
                {
                    if (rule.Recursive) pending.Push(sub);
                    continue;
                }
                AddFile(item.FullName);
                rule.FileCount++;
                rule.TotalBytes = checked(rule.TotalBytes + ((FileInfo)item).Length);
            }
        }
        rule.State = rule.FileCount > 0 ? "Ready" : "NoData";
    }
}
