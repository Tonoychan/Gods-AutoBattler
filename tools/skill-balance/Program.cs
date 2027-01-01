// Skill balance check (2027-01-01). Random matchups of 5 launch heroes (level 30, rarity 3, innates on): one random hero carries
// the tested skill, the other side's random hero the benchmark (equip: Twin Strike; innate: Queen's Decree); each matchup is
// played both ways round. 50% = as strong as an average skill; the target band is 40-60% at skill levels 1, 6 and 11.
// Tune (finds numbers for skills outside the band, writes <outDir>/<id>.json):
//   dotnet run -c Release --project tools/skill-balance -- 01_TwinStrike server/skill-combat.json <ids,comma> <outDir> 300 1
// Verify only (prints the win rate in column 5):
//   dotnet run -c Release --project tools/skill-balance -- 01_TwinStrike server/skill-combat.json <ids,comma> <outDir> 400 11 verify
using System.Text.Json.Nodes;

using BattleSim;
// Tune.dll benchSkill skillJson ids(comma) outDir N
string bench = args[0], srcPath = args[1], outDir = args[3];
var ids = args[2].Split(',');
int N = int.Parse(args[4]);
int level = args.Length > 5 ? int.Parse(args[5]) : 1;
double kMin = 0.25, kMax = 2.5;
bool verify = args.Length > 6 && args[6] == "verify";
string BenchFor(string id) => char.IsDigit(id[0]) ? bench : "QueensDecree";
var currentId = new ThreadLocal<string?>();

string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../server")) + Path.DirectorySeparatorChar;
var pool = System.Text.Json.JsonDocument.Parse(File.ReadAllText(root + "hero-combat.json").TrimStart('\uFEFF')).RootElement.GetProperty("heroes")
    .EnumerateArray().Where(h => h.TryGetProperty("playable", out var p) && p.GetBoolean()).Select(h => h.GetProperty("id").GetString()!).ToArray();
var heroes = HeroCombatCatalog.Load(root + "hero-combat.json");
string srcText = File.ReadAllText(srcPath).TrimStart('\uFEFF');
Directory.CreateDirectory(outDir);

// power fields of one skill, in a private copy of the document (shared effects cloned for this skill)
(JsonNode doc, List<(JsonObject o, string k, double v)> power, List<(JsonObject o, string k, double v)> trig) Prepare(string id)
{
    var doc = JsonNode.Parse(srcText)!;
    var skills = doc["skills"]!.AsArray();
    var effects = doc["effects"]!.AsArray();
    var s = skills.First(x => (string)x!["id"]! == id)!.AsObject();
    var power = new List<(JsonObject, string, double)>();
    var trig = new List<(JsonObject, string, double)>();
    var t = s["trigger"]?.AsObject();
    if (t != null && t["chancePercent"] is JsonValue tc && (double)tc > 0 && (double)tc < 100) trig.Add((t, "chancePercent", (double)tc));
    void Scan(JsonNode n, bool inEffect)
    {
        if (n is JsonObject o)
        {
            foreach (var kv in o.ToList())
            {
                if (kv.Value is JsonValue v && v.TryGetValue(out double d) && d != 0)
                {
                    bool p = kv.Key switch
                    {
                        "multiplier" or "healthPercentOfCaster" or "critChance" or "critDamage" or "dodgeChance" or "points" => true,
                        "percent" => inEffect,
                        "healthPercent" => (string?)o["type"] is "ReviveAction" or "ExecuteAction",
                        "chancePercent" => d < 100 && o != t,
                        _ => false,
                    };
                    if (p) power.Add((o, kv.Key, d));
                }
                else if (kv.Value != null && kv.Key != "trigger" && kv.Key != "targeting" && kv.Key != "color") Scan(kv.Value, inEffect);
            }
        }
        else if (n is JsonArray a) foreach (var x in a) if (x != null) Scan(x, inEffect);
    }
    Scan(s["actions"]!, false);
    // effects this skill applies: clone when another skill uses them too
    foreach (var act in s["actions"]!.AsArray())
    {
        var eid = (string?)act?["effectId"];
        if (string.IsNullOrEmpty(eid)) continue;
        bool shared = skills.Any(x => (string)x!["id"]! != id && x!.ToJsonString().Contains($"\"effectId\":\"{eid}\""));
        var e = effects.First(x => (string)x!["id"]! == eid)!.AsObject();
        if (shared)
        {
            e = JsonNode.Parse(e.ToJsonString())!.AsObject();
            e["id"] = eid + "__" + id;
            effects.Add(e);
            act!["effectId"] = eid + "__" + id;
        }
        Scan(e["components"]!, true);
    }
    return (doc, power, trig);
}

double Cap(string key, double orig, double v) => key switch
{
    "chancePercent" or "critChance" => Math.Min(100, v),
    "dodgeChance" => Math.Min(75, v),
    "percent" when orig < 0 => Math.Max(-90, v),
    "healthPercent" => Math.Clamp(v, 1, 100),
    _ => v,
};

double Eval(JsonNode doc, string path)
{
    File.WriteAllText(path, doc.ToJsonString());
    var cat = SkillCombatCatalog.Load(path);
    string id = path.Split('#')[0];
    double w = 0;
    for (int seed = 1; seed <= N; seed++)
    {
        var rng = new Random(seed * 7919);
        string[] a = pool.OrderBy(_ => rng.Next()).Take(5).ToArray(), b = pool.OrderBy(_ => rng.Next()).Take(5).ToArray();
        int ca = rng.Next(5), cb = rng.Next(5);
        var r1 = QuickBattleSim.RunMelee(Team(true, a, currentId.Value!, ca), Team(false, b, BenchFor(currentId.Value!), cb), new MeleeSimRequest { Seed = seed, MaxRounds = 30 }, heroes, cat);
        var r2 = QuickBattleSim.RunMelee(Team(true, b, currentId.Value!, cb), Team(false, a, BenchFor(currentId.Value!), ca), new MeleeSimRequest { Seed = seed, MaxRounds = 30 }, heroes, cat);
        foreach (var r in new[] { r1, r2 })
            w += r.Outcome == SimBattleRunner.Outcome.LeftWon ? 1 : r.Outcome == SimBattleRunner.Outcome.Draw ? 0.5 : 0;
    }
    return w / (2.0 * N);
}

// random matchups: each seed draws two teams of 5 launch heroes (level 30, rarity 3, no innates) and a carrier on each side;
// the tested skill's side vs the benchmark's side, played both ways round so team luck cancels out
FightUnit Unit(bool left, int i, string hero, string? skill)
{
    heroes.TryGet(hero, out var e);
    var st = Progression.Stats(e!.BaseStats, 30, (Rarity)3);
    int hp = Progression.MaxHealth(e.MaxHealth, 30, (Rarity)3);
    var u = new FightUnit { Id = (left ? "L" : "R") + i, HeroId = hero, IsLeft = left, Column = i < 2 ? 0 : 1, Row = i < 2 ? i : i - 2,
        Stats = st, MaxHp = hp, Hp = hp, Level = 30, Rarity = 3, UseUnique = true, UniqueSkillLevel = level };
    if (skill != null)
    {
        if (!char.IsDigit(skill[0])) u.UniqueSkillId = skill;
        else { u.EquippedSkillIds = new[] { skill }; u.EquippedSkillLevels = new[] { level }; }
    }
    return u;
}
List<FightUnit> Team(bool left, string[] picks, string? skill, int carrier) => Enumerable.Range(0, 5).Select(i => Unit(left, i, picks[i], i == carrier ? skill : null)).ToList();

var results = new System.Collections.Concurrent.ConcurrentBag<string>();
Parallel.ForEach(ids, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, id =>
{
    currentId.Value = id;
    var (doc, power, trig) = Prepare(id);
    string tmp = Path.Combine(outDir, id + "#work.json");
    string knob = power.Count > 0 ? "power" : trig.Count > 0 ? "trigger" : "none";
    var fields = power.Count > 0 ? power : trig;
    if (fields.Count == 0) { results.Add($"{id}\tnone\t-\t-\t{Eval(doc, tmp):P1}\t"); return; }
    void Set(double k) { foreach (var (o, key, v) in fields) o[key] = Math.Round(Cap(key, v, v * k), 3); }
    double Try(double k) { Set(k); return Eval(doc, tmp); }
    double k = 1, rate = Try(1), start = rate;
    bool Out(double r) => r < 0.46 || r > 0.60;
    (double k, double r) Search(double r0)
    {
        double lo = kMin, hi = kMax, kk = 1, rr = r0;
        double target = r0 > 0.60 ? 0.57 : 0.48;   // strong: just inside the band; weak: lifted to worth taking
        double rl = Try(lo), rh = Try(hi);
        if (rh < target) return (hi, rh);
        if (rl > target) return (lo, rl);
        for (int it = 0; it < 10; it++)
        {
            kk = Math.Sqrt(lo * hi);
            rr = Try(kk);
            if (Math.Abs(rr - target) <= 0.02) break;
            if (rr > target) hi = kk; else lo = kk;
        }
        return (kk, rr);
    }
    if (Out(rate) && !verify)
    {
        (k, rate) = Search(rate);
        if (Out(rate) && fields == power && trig.Count > 0)
        {
            Set(1);
            fields = trig; knob = "trigger";
            (k, rate) = Search(start);
        }
    }
    Set(k);
    File.WriteAllText(Path.Combine(outDir, id + ".json"), doc.ToJsonString());
    string vals = string.Join(" ", fields.Select(f => $"{f.k}:{f.v}->{f.o[f.k]}"));
    results.Add($"{id}\t{knob}\t{k:0.###}\t{start:P1}\t{rate:P1}\t{vals}");
});
foreach (var r in results.OrderBy(x => x)) Console.WriteLine(r);


