using System.Diagnostics;

namespace NettoyageWidget;

/// <summary>Une catégorie de fichiers inutiles. Les catégories « Admin » sont supprimées par le script administrateur.</summary>
internal sealed record Category(string Id, string Label, bool Admin, string Tip);

/// <summary>Résultat de l'analyse d'une catégorie.</summary>
internal sealed record CategorySize(long Bytes, int Files, bool Available);

/// <summary>Analyse et suppression des fichiers inutiles. Ne suit jamais les liens symboliques.</summary>
internal static class Cleaner
{
    public static readonly Category[] Categories =
    [
        new("corbeille", "Corbeille", false,
            "Tous les éléments de la corbeille, y compris celle des disques externes."),
        new("miniatures", "Miniatures d'images", false,
            "Aperçus des photos et vidéos (~/.cache/thumbnails). Ils sont recréés quand vous rouvrez un dossier."),
        new("cache", "Cache des applications", false,
            "Fichiers de ~/.cache inutilisés depuis plus de 7 jours. Les applications les recréent si besoin."),
        new("apt", "Paquets téléchargés (APT)", true,
            "Paquets .deb déjà installés, gardés dans /var/cache/apt/archives. Équivalent de « sudo apt-get clean »."),
        new("journal", "Journal système ancien", true,
            "Fichiers archivés du journal systemd de plus de 7 jours (journalctl --vacuum-time=7d)."),
        new("logs", "Anciens journaux (/var/log)", true,
            "Journaux déjà archivés (.gz, .1, .old…) de plus de 7 jours dans /var/log."),
    ];

    private static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static readonly string CacheDir =
        Environment.GetEnvironmentVariable("XDG_CACHE_HOME") is { Length: > 0 } x ? x : Path.Combine(Home, ".cache");
    private static readonly string DataDir =
        Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } d ? d : Path.Combine(Home, ".local", "share");
    private static readonly string ThumbDir = Path.Combine(CacheDir, "thumbnails");

    private static readonly EnumerationOptions Walk = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,   // liens symboliques : jamais suivis
        ReturnSpecialDirectories = false,
    };

    private static readonly TimeSpan Week = TimeSpan.FromDays(7);

    // ---------- Analyse ----------

    public static Dictionary<string, CategorySize> Scan()
    {
        var r = new Dictionary<string, CategorySize>(StringComparer.Ordinal);
        foreach (var c in Categories)
        {
            try { r[c.Id] = Measure(c.Id); }
            catch { r[c.Id] = new(0, 0, false); }
        }
        return r;
    }

    private static CategorySize Measure(string id) => id switch
    {
        "corbeille" => Sum(TrashDirs().SelectMany(t => Files(t, _ => true))),
        "miniatures" => Sum(Files(ThumbDir, _ => true)),
        "cache" => Sum(CacheFiles()),
        "apt" => Directory.Exists("/var/cache/apt/archives")
            ? Sum(Files("/var/cache/apt/archives", f => f.Name.EndsWith(".deb", StringComparison.Ordinal)))
            : new(0, 0, false),
        "journal" => Directory.Exists("/var/log/journal") && Which("journalctl")
            ? Sum(Files("/var/log/journal", IsOldJournal))
            : new(0, 0, false),
        "logs" => Sum(Files("/var/log", IsOldLog)),
        _ => new(0, 0, false),
    };

    private static CategorySize Sum(IEnumerable<FileInfo> files)
    {
        long bytes = 0; int n = 0;
        foreach (var f in files)
        {
            try { bytes += f.Length; n++; } catch { /* fichier disparu entre-temps */ }
        }
        return new(bytes, n, true);
    }

    private static IEnumerable<FileInfo> Files(string dir, Func<FileInfo, bool> keep)
    {
        if (!Directory.Exists(dir)) yield break;
        IEnumerable<FileInfo> all;
        try { all = new DirectoryInfo(dir).EnumerateFiles("*", Walk); }
        catch { yield break; }
        using var e = all.GetEnumerator();
        while (true)
        {
            FileInfo f;
            try { if (!e.MoveNext()) yield break; f = e.Current; }
            catch { yield break; }
            bool ok;
            try { ok = keep(f); } catch { ok = false; }
            if (ok) yield return f;
        }
    }

    private static IEnumerable<FileInfo> CacheFiles()
    {
        var limit = DateTime.UtcNow - Week;
        return Files(CacheDir, f =>
            !f.FullName.StartsWith(ThumbDir + "/", StringComparison.Ordinal) &&
            f.LastWriteTimeUtc < limit && f.LastAccessTimeUtc < limit);
    }

    /// <summary>Fichiers archivés du journal (nom avec « @ »), dont la dernière écriture date de plus de 7 jours.</summary>
    private static bool IsOldJournal(FileInfo f) =>
        f.Name.Contains('@') && f.Name.Contains(".journal", StringComparison.Ordinal) &&
        f.LastWriteTimeUtc < DateTime.UtcNow - Week;

    /// <summary>Journaux déjà tournés : *.gz, *.xz, *.old, *.1, *.2… (hors journal systemd).</summary>
    private static bool IsOldLog(FileInfo f)
    {
        if (f.FullName.StartsWith("/var/log/journal/", StringComparison.Ordinal)) return false;
        if (f.LastWriteTimeUtc >= DateTime.UtcNow - Week) return false;
        var n = f.Name;
        return n.EndsWith(".gz", StringComparison.Ordinal) || n.EndsWith(".xz", StringComparison.Ordinal) ||
               n.EndsWith(".old", StringComparison.Ordinal) ||
               (n.Length > 2 && n[^2] == '.' && char.IsAsciiDigit(n[^1]));
    }

    /// <summary>Corbeille personnelle et corbeilles des disques montés (.Trash-&lt;uid&gt;, .Trash/&lt;uid&gt;).</summary>
    private static IEnumerable<string> TrashDirs()
    {
        var home = Path.Combine(DataDir, "Trash");
        if (Directory.Exists(home)) yield return home;
        var uid = Uid();
        if (uid == null) yield break;
        foreach (var l in Lines("/proc/mounts"))
        {
            var f = l.Split(' ');
            if (f.Length < 3 || !f[0].StartsWith("/dev/", StringComparison.Ordinal)) continue;
            var mount = f[1].Replace("\\040", " ");
            if (mount == "/") continue;
            foreach (var t in new[] { Path.Combine(mount, ".Trash-" + uid), Path.Combine(mount, ".Trash", uid) })
            {
                bool isDir;
                try { isDir = Directory.Exists(t) && new DirectoryInfo(t).LinkTarget == null; } catch { isDir = false; }
                if (isDir && t != home) yield return t;
            }
        }
    }

    // ---------- Nettoyage ----------

    /// <summary>Supprime les catégories de l'utilisateur. Renvoie le nombre d'éléments qui n'ont pas pu être supprimés.</summary>
    public static int CleanUser(IEnumerable<string> ids)
    {
        int failed = 0;
        foreach (var id in ids)
        {
            switch (id)
            {
                case "corbeille":
                    foreach (var t in TrashDirs().ToList())
                        foreach (var sub in new[] { "files", "info", "expunged" })
                            failed += EmptyDir(Path.Combine(t, sub));
                    TryDelete(Path.Combine(DataDir, "Trash", "directorysizes"));
                    break;
                case "miniatures":
                    failed += EmptyDir(ThumbDir);
                    break;
                case "cache":
                    foreach (var f in CacheFiles().ToList())
                        if (!TryDelete(f.FullName)) failed++;
                    break;
            }
        }
        return failed;
    }

    /// <summary>Vide un dossier sans le supprimer. Les liens symboliques sont supprimés, jamais suivis.</summary>
    private static int EmptyDir(string dir)
    {
        if (!Directory.Exists(dir)) return 0;
        int failed = 0;
        string[] entries;
        try { entries = Directory.GetFileSystemEntries(dir); } catch { return 1; }
        foreach (var e in entries) failed += DeleteEntry(e);
        return failed;
    }

    /// <summary>
    /// Supprime un fichier, un lien ou un dossier complet. Un lien symbolique est supprimé lui-même :
    /// on ne descend jamais dans ce qu'il désigne (vérifié à chaque niveau).
    /// </summary>
    private static int DeleteEntry(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (info.LinkTarget != null || !Directory.Exists(path))
            {
                File.Delete(path);
                return 0;
            }
            int failed = 0;
            foreach (var child in Directory.GetFileSystemEntries(path)) failed += DeleteEntry(child);
            if (failed == 0) Directory.Delete(path, recursive: false);
            return failed;
        }
        catch { return 1; }
    }

    private static bool TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); return true; }
        catch { return false; }
    }

    /// <summary>
    /// Lance le script administrateur avec pkexec (fenêtre de mot de passe du système).
    /// Renvoie null si tout s'est bien passé, sinon un message d'erreur.
    /// </summary>
    public static async Task<string?> CleanAdminAsync(IReadOnlyList<string> ids)
    {
        if (ids.Count == 0) return null;
        var script = Path.Combine(AppContext.BaseDirectory, "nettoyage-admin.sh");
        if (!File.Exists(script)) return "Script d'administration introuvable : réinstallez le widget.";
        var pkexec = new[] { "/usr/bin/pkexec", "/bin/pkexec" }.FirstOrDefault(File.Exists);
        if (pkexec == null) return "pkexec est absent : installez le paquet « pkexec » (ou « policykit-1 »).";

        var psi = new ProcessStartInfo(pkexec) { UseShellExecute = false, RedirectStandardError = true };
        psi.ArgumentList.Add(script);
        foreach (var id in ids) psi.ArgumentList.Add(id);
        using var p = Process.Start(psi);
        if (p == null) return "Impossible de lancer pkexec.";
        var err = await p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();
        return p.ExitCode switch
        {
            0 => null,
            126 or 127 => "Autorisation administrateur refusée : rien n'a été supprimé dans les fichiers du système.",
            _ => "Le nettoyage du système a échoué" + (string.IsNullOrWhiteSpace(err) ? "." : " : " + err.Trim()),
        };
    }

    // ---------- Disques ----------

    internal sealed record Disk(string Name, long Free, long Total);

    private static readonly HashSet<string> RealFs = new(StringComparer.Ordinal)
    {
        "ext2", "ext3", "ext4", "btrfs", "xfs", "f2fs", "vfat", "exfat", "ntfs", "ntfs3", "fuseblk", "zfs", "bcachefs", "jfs",
    };

    public static List<Disk> Disks()
    {
        var list = new List<Disk>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var mounts = new List<(string Dev, string Mount)>();
        foreach (var l in Lines("/proc/mounts"))
        {
            var f = l.Split(' ');
            if (f.Length < 3 || !RealFs.Contains(f[2])) continue;
            if (!f[0].StartsWith("/dev/", StringComparison.Ordinal) && f[2] != "zfs") continue;
            var mount = f[1].Replace("\\040", " ");
            if (mount.StartsWith("/boot", StringComparison.Ordinal) || mount.StartsWith("/snap", StringComparison.Ordinal)) continue;
            mounts.Add((f[0], mount));
        }
        foreach (var (dev, mount) in mounts.OrderBy(m => m.Mount.Length))
        {
            if (!seen.Add(dev)) continue;   // btrfs : un même disque monté plusieurs fois
            try
            {
                var d = new DriveInfo(mount);
                if (d.TotalSize > 0) list.Add(new Disk(FriendlyMount(mount), d.AvailableFreeSpace, d.TotalSize));
            }
            catch { /* point de montage inaccessible */ }
            if (list.Count >= 4) break;
        }
        return list;
    }

    /// <summary>Nom affiché : jamais le nom d'utilisateur contenu dans /media/&lt;utilisateur&gt;/…</summary>
    private static string FriendlyMount(string mount) => mount switch
    {
        "/" => "Système",
        "/home" => "Dossiers personnels",
        _ when mount.StartsWith("/media/", StringComparison.Ordinal) || mount.StartsWith("/run/media/", StringComparison.Ordinal)
            => Path.GetFileName(mount),
        _ => mount,
    };

    // ---------- Aides ----------

    private static string? Uid()
    {
        foreach (var l in Lines("/proc/self/status"))
            if (l.StartsWith("Uid:", StringComparison.Ordinal))
                return l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(1);
        return null;
    }

    private static bool Which(string cmd) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "/usr/bin:/bin").Split(':')
            .Any(d => d.Length > 0 && File.Exists(Path.Combine(d, cmd)));

    private static string[] Lines(string path)
    {
        try { return File.Exists(path) ? File.ReadAllLines(path) : []; }
        catch { return []; }
    }

    public static string FormatSize(double b)
    {
        const double K = 1024, M = K * 1024, G = M * 1024, T = G * 1024;
        if (b >= T) return (b / T).ToString("0.0") + " To";
        if (b >= 100 * G) return (b / G).ToString("0") + " Go";
        if (b >= G) return (b / G).ToString("0.0") + " Go";
        if (b >= M) return (b / M).ToString("0") + " Mo";
        if (b >= K) return (b / K).ToString("0") + " Ko";
        if (b > 0) return $"{(long)b} o";
        return "0";
    }
}
