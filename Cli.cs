namespace NettoyageWidget;

/// <summary>Options en ligne de commande propres à ce widget.</summary>
internal static class Cli
{
    public static int? Run(string[] args)
    {
        if (args.Length >= 1 && args[0] == "--nettoyer") return Clean(args.Skip(1).ToArray());
        if (args.Length == 0 || args[0] != "--scan") return null;

        // Analyse seule, affichée dans le terminal : rien n'est supprimé.
        foreach (var d in Cleaner.Disks())
            Console.WriteLine($"{d.Name,-28} {Cleaner.FormatSize(d.Free)} libres sur {Cleaner.FormatSize(d.Total)}");
        Console.WriteLine();
        var scan = Cleaner.Scan();
        foreach (var c in Cleaner.Categories)
        {
            var s = scan[c.Id];
            var size = s.Available ? $"{Cleaner.FormatSize(s.Bytes)} ({s.Files} fichiers)" : "absent";
            Console.WriteLine($"{c.Label + (c.Admin ? " [admin]" : ""),-36} {size}");
        }
        return 0;
    }

    /// <summary>
    /// Nettoyage sans fenêtre, pour les catégories de l'utilisateur seulement (pas de mot de passe).
    /// Exemple : nettoyage-widget --nettoyer corbeille,miniatures
    /// </summary>
    private static int Clean(string[] args)
    {
        var ids = string.Join(",", args).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var allowed = Cleaner.Categories.Where(c => !c.Admin).Select(c => c.Id).ToHashSet();
        var bad = ids.Where(i => !allowed.Contains(i)).ToList();
        if (ids.Length == 0 || bad.Count > 0)
        {
            Console.Error.WriteLine((bad.Count > 0 ? "Catégorie refusée : " + string.Join(", ", bad) + "\n" : "") +
                                    "Catégories possibles : " + string.Join(", ", allowed) +
                                    " (les catégories du système se nettoient depuis le widget).");
            return 2;
        }
        var before = Cleaner.Scan();
        var failed = Cleaner.CleanUser(ids);
        var after = Cleaner.Scan();
        long freed = ids.Sum(i => Math.Max(0, before[i].Bytes - after[i].Bytes));
        Console.WriteLine($"Libéré : {Cleaner.FormatSize(freed)}" + (failed > 0 ? $" · {failed} élément(s) impossible(s) à supprimer" : ""));
        return failed > 0 ? 1 : 0;
    }
}
