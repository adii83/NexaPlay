namespace NexaPlay.Infrastructure.Services;

/// <summary>Disk-backed rollback. An interrupted operation is recovered before the next write.</summary>
internal sealed class PluginFileTransaction : IDisposable
{
    private readonly string _root;
    private readonly string[] _allowed;
    private readonly PluginTransactionJournal _journal;
    private bool _complete;
    internal PluginFileTransaction(string root, params string[] allowed)
    {
        _root = root; _allowed = allowed.Select(Path.GetFullPath).ToArray();
        Directory.CreateDirectory(PluginPaths.Safe(root));
        Recover(root, _allowed);
        _journal = new() { Id = Guid.NewGuid().ToString("N") };
        PluginPaths.Write(Path.Combine(root, "transaction.json"), _journal);
    }
    private static void Validate(string path, string[] allowed)
    {
        var full = PluginPaths.Safe(path);
        if (!allowed.Any(root => full.Equals(root, StringComparison.OrdinalIgnoreCase) || full.StartsWith(root.TrimEnd('\\') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            throw new IOException("Lokasi backup plugin tidak valid.");
    }
    private void Capture(string path)
    {
        Validate(path, _allowed);
        if (_journal.Files.Any(f => f.Target.Equals(path, StringComparison.OrdinalIgnoreCase))) return;
        if (Directory.Exists(path)) throw new IOException("Tujuan komponen berupa folder.");
        var backup = Path.Combine(_root, _journal.Id + "-" + _journal.Files.Count + ".rollback");
        if (File.Exists(path)) CopyAtomic(path, backup);
        _journal.Files.Add(new() { Target = path, Backup = File.Exists(path) ? backup : null });
        PluginPaths.Write(Path.Combine(_root, "transaction.json"), _journal);
    }
    internal void Track(string path) => Capture(path);
    internal void Copy(string source, string target) { Capture(target); CopyAtomic(source, target); }
    internal void Write(string target, string text)
    {
        Capture(target); Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var temp = PluginPaths.Safe(target + "." + Guid.NewGuid().ToString("N") + ".nexaplay-plugin.tmp");
        try { File.WriteAllText(temp, text, new System.Text.UTF8Encoding(false)); Publish(temp, target); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    internal void Delete(string target) { Capture(target); if (File.Exists(target)) File.Delete(target); }
    private static void Publish(string temp, string target)
    { PluginPaths.Safe(target); if (File.Exists(target)) File.Replace(temp, target, null); else File.Move(temp, target); }
    internal static void CopyAtomic(string source, string target)
    {
        PluginPaths.Safe(source); PluginPaths.Safe(target); Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var temp = PluginPaths.Safe(target + "." + Guid.NewGuid().ToString("N") + ".nexaplay-plugin.tmp");
        try
        {
            using (var input = File.OpenRead(source))
            using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            { input.CopyTo(output, 81920); output.Flush(true); }
            if (PluginPaths.Hash(temp) != PluginPaths.Hash(source)) throw new IOException("Backup plugin gagal diverifikasi.");
            Publish(temp, target);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    internal void Commit()
    {
        _journal.Committed = true; PluginPaths.Write(Path.Combine(_root, "transaction.json"), _journal);
        _complete = true;
        Cleanup(_root, _journal);
    }
    internal static void Recover(string root, params string[] allowed)
    {
        var path = Path.Combine(root, "transaction.json");
        if (!File.Exists(path)) return;
        var journal = PluginPaths.Read<PluginTransactionJournal>(path, 32 * 1024 * 1024);
        if (journal.Id.Length != 32 || !journal.Id.All(Uri.IsHexDigit) || journal.Files.Count > 50000) throw new IOException("Backup pemulihan tidak valid.");
        if (!journal.Committed)
            foreach (var item in journal.Files.AsEnumerable().Reverse())
            {
                Validate(item.Target, allowed);
                if (item.Backup is null) { if (File.Exists(PluginPaths.Safe(item.Target))) File.Delete(item.Target); }
                else
                {
                    Validate(item.Backup, [root]);
                    if (!File.Exists(item.Target) || PluginPaths.Hash(item.Backup) != PluginPaths.Hash(item.Target))
                        CopyAtomic(item.Backup, item.Target);
                }
            }
        Cleanup(root, journal);
    }
    private static void Cleanup(string root, PluginTransactionJournal journal)
    {
        foreach (var file in journal.Files.Where(f => f.Backup is not null))
        {
            Validate(file.Backup!, [root]);
            if (File.Exists(file.Backup)) File.Delete(file.Backup);
        }
        File.Delete(Path.Combine(root, "transaction.json"));
    }
    public void Dispose() { if (!_complete) Recover(_root, _allowed); }
}
internal sealed class PluginTransactionJournal
{
    public string Id { get; set; } = "";
    public bool Committed { get; set; }
    public List<PluginRollbackFile> Files { get; set; } = [];
}
internal sealed class PluginRollbackFile { public string Target { get; set; } = ""; public string? Backup { get; set; } }
