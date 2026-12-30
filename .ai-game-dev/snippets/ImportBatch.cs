using System.Linq;
public static class ImportBatch
{
    // items "Production:Shiva_v3,...": imports items [from, from+count) of the list; returns a short log
    public static string Run(string list, int from, int count)
    {
        var items = list.Split(',').Skip(from).Take(count);
        var sb = new System.Text.StringBuilder();
        foreach (var it in items)
        {
            var (g, f) = (it.Split(':')[0], it.Split(':')[1]);
            string root = g == "Production" ? ProductionSpriteImporter.Root : g == "Villains" ? ProductionSpriteImporter.VillainRoot
                        : g == "Beasts" ? ProductionSpriteImporter.MobRoot : ProductionSpriteImporter.BeastRoot;
            var log = ProductionSpriteImporter.Import(f, null, root);
            var warn = log.Split('\n').Where(l => l.Contains("⚠")).ToList();
            sb.Append($"{f}: {(warn.Count == 0 ? "ok" : string.Join(" | ", warn))}\n");
        }
        return sb.ToString();
    }
}
