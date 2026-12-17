using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Kinforge.Sim;

/// <summary>
/// `tune`: the balance lab from the command line. Change any knob, run raids, camp fights or whole bot
/// campaigns over many seeds, and compare against the defaults on the same seeds.
/// </summary>
static class Tune
{
    const string Usage = @"Usage: dotnet run -c Release -- tune <raid|camp|campaign|knobs> [key=value ...]

  Knobs (any Balance field the lab exposes; 'tune knobs' lists them):
    HealerWounds=2  RustmawHp=15000  EnemyDamageMul=1.2 ...
    preset=my.txt          load knobs from a preset file (Id = value per line)
    save=my.txt            write the changed knobs to a preset file

  Setup:
    runs=40 seed=1000      seeds seed .. seed+runs-1 (campaign default runs=12)
    level=6 gear=2 doctrine=3 titan=1 paths=Bulwark,Warden,Blight
    commander=1            raid: phase-aware commander (0 holds Defensive Formation)
    camp=4 tier=1 stance=DefensiveFormation    camp: 0-5 (see 'tune knobs'), camp tier 1-4
    minutes=90 ready=6     campaign: time limit, raid level
    wipeloss=1             campaign: a wipe ends the run (0 = recover at the Cradle)

  Output:
    ab=0                   skip the run with defaults (just show the tuned numbers)
    sweep=HealerWounds:1,1.5,2,2.5    run once per value of one knob instead
    serial=1               one thread (slower; results are the same)";

    public static int Run(string[] args)
    {
        string what = args.Length > 1 ? args[1].ToLowerInvariant() : "help";
        if (what == "knobs") { ListKnobs(); return 0; }
        var s = new LabSetup();
        switch (what)
        {
            case "raid": s.Test = LabTest.Raid; break;
            case "camp": s.Test = LabTest.Camp; s.Doctrine = 2; s.Level = 5; break;
            case "campaign": s.Test = LabTest.Campaign; s.Runs = 12; s.FirstSeed = 1; break;
            default: Console.WriteLine(Usage); return what == "help" ? 0 : 1;
        }

        bool ab = true, parallel = true;
        string save = null, sweep = null;
        var errors = new List<string>();
        foreach (var a in args.Skip(2))
        {
            int eq = a.IndexOf('=');
            if (eq <= 0) { errors.Add($"'{a}': expected key=value"); continue; }
            string k = a.Substring(0, eq).Trim(), v = a.Substring(eq + 1).Trim();
            int I() => int.Parse(v, CultureInfo.InvariantCulture);
            bool B() => v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("on", StringComparison.OrdinalIgnoreCase);
            try
            {
                switch (k.ToLowerInvariant())
                {
                    case "runs": s.Runs = I(); continue;
                    case "seed": s.FirstSeed = I(); continue;
                    case "level": s.Level = I(); continue;
                    case "gear": s.Gear = I(); continue;
                    case "doctrine": s.Doctrine = I(); continue;
                    case "titan": s.Titan = B(); continue;
                    case "commander": s.PhaseCommander = B(); continue;
                    case "camp": s.Camp = I(); continue;
                    case "tier": s.CampTier = I(); continue;
                    case "stance": s.Stance = Enum.Parse<CommandType>(v, true); continue;
                    case "minutes": s.CampaignMinutes = I(); continue;
                    case "ready": s.ReadyLevel = I(); continue;
                    case "wipeloss": s.WipeEndsRun = B(); continue;
                    case "paths": s.Paths = v.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => Enum.Parse<PathId>(x.Trim(), true)).ToArray(); continue;
                    case "ab": ab = B(); continue;
                    case "serial": parallel = !B(); continue;
                    case "save": save = v; continue;
                    case "sweep": sweep = v; continue;
                    case "preset":
                        Tuning.Load(File.ReadAllText(v), errors);
                        continue;
                }
                if (Tuning.Find(k) == null) { errors.Add($"'{k}' is neither a setup option nor a knob ('tune knobs' lists them)"); continue; }
                Tuning.Set(k, float.Parse(v, CultureInfo.InvariantCulture));
            }
            catch (Exception e) when (e is FormatException || e is ArgumentException || e is IOException || e is OverflowException)
            {
                errors.Add($"'{a}': {e.Message}");
            }
        }
        if (errors.Count > 0)
        {
            foreach (var e in errors) Console.WriteLine("error: " + e);
            return 1;
        }
        if (save != null)
        {
            File.WriteAllText(save, Tuning.Save());
            Console.WriteLine($"saved {Tuning.ChangedCount} changed knob(s) to {save}");
        }

        var clock = System.Diagnostics.Stopwatch.StartNew();
        int lastPct = -1;
        void Progress(int done, int total)
        {
            int pct = total == 0 ? 100 : done * 100 / total;
            if (pct / 10 == lastPct / 10) return;
            lastPct = pct;
            Console.Error.Write($"\r  {done}/{total} runs ");
        }

        if (sweep != null) return Sweep(s, sweep, Progress, parallel);

        if (ab && Tuning.ChangedCount > 0)
        {
            var (a, b) = BalanceLab.Compare(s, Progress, null, parallel);
            Console.Error.Write("\r                    \r");
            Console.WriteLine(BalanceLab.CompareTable(a, b));
        }
        else
        {
            var r = BalanceLab.Run(s, Progress, null, parallel);
            Console.Error.Write("\r                    \r");
            Console.Write(r.Summary());
            Console.WriteLine($"  (win rate ±{r.WinMargin * 100f:0} points at 95% over {r.Count} seeds)");
        }
        Console.WriteLine($"  {clock.Elapsed.TotalSeconds:0.0} s");
        return 0;
    }

    static int Sweep(LabSetup s, string spec, Action<int, int> progress, bool parallel)
    {
        int colon = spec.IndexOf(':');
        var knob = colon > 0 ? Tuning.Find(spec.Substring(0, colon)) : null;
        if (knob == null) { Console.WriteLine("error: sweep=Knob:v1,v2,... (e.g. sweep=HealerWounds:1,1.5,2)"); return 1; }
        var values = spec.Substring(colon + 1).Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToList();
        var results = BalanceLab.Sweep(s, knob, values, progress, null, parallel);
        Console.Error.Write("\r                    \r");
        Console.WriteLine(s.Describe());
        Console.WriteLine($"Other changes: {Tuning.Describe()}");
        var metrics = BalanceLab.MetricsFor(s.Test);
        Console.Write($"  {knob.Id,-30}");
        foreach (float v in values) Console.Write($" {knob.Show(v) + (Math.Abs(v - knob.Default) < 1e-5f ? "*" : ""),9}");
        Console.WriteLine();
        foreach (var m in metrics)
        {
            Console.Write($"  {m.Name,-30}");
            foreach (var r in results) Console.Write($" {m.Show(m.Get(r)),9}");
            Console.WriteLine();
        }
        Console.WriteLine($"  (* = default; win rate ±{results.Max(r => r.WinMargin) * 100f:0} points at 95% over {s.Runs} seeds each)");
        return 0;
    }

    static void ListKnobs()
    {
        foreach (var g in Tuning.Groups)
        {
            Console.WriteLine($"{g}:");
            foreach (var k in Tuning.All.Where(k => k.Group == g))
                Console.WriteLine($"  {k.Id,-24} {k.Show(k.Value),8}   {k.Name}: {k.Help} (range {k.Show(k.Min)}-{k.Show(k.Max)})");
        }
        Console.WriteLine("Camps (camp=):");
        for (int i = 0; i < BalanceLab.CampNames.Length; i++) Console.WriteLine($"  {i}  {BalanceLab.CampNames[i]}");
        Console.WriteLine("Paths (paths=): " + string.Join(", ", Enum.GetNames(typeof(PathId)).Where(n => n != "None")));
    }
}
