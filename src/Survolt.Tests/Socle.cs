using System.Diagnostics;
using Microsoft.Win32;

namespace Survolt.Tests;

public static class Socle
{
    const string K = @"HKCU\Software\SurvoltTest";

    [Test("Processus : mêmes valeurs que Windows")]
    public static string Procs()
    {
        var t = new ProcessTable(); t.Refresh(); var me = Process.GetCurrentProcess();
        T.Vrai(t.Current.Count > 30, "trop peu de processus : " + t.Current.Count);
        var p = t.Current[me.Id];
        T.Egal(me.ProcessName, p.Name, "nom"); T.Egal(me.SessionId, p.Session, "session");
        T.Egal(me.StartTime.ToFileTime(), p.Created, "création");
        T.Proche(me.WorkingSet64 / 1e6, p.WorkingSet / 1e6, 15, "mémoire");
        return $"{t.Current.Count} processus";
    }

    [Test("Processus : charge calculée correctement")]
    public static string Cpu()
    {
        var t = new ProcessTable(); t.Refresh();
        var end = DateTime.Now.AddSeconds(1.5); var th = new Thread(() => { while (DateTime.Now < end) { } }); th.Start(); th.Join(); t.Refresh();
        double un = 100.0 / Environment.ProcessorCount, c = t.Current[Environment.ProcessId].Cpu;
        T.Vrai(c > un * 0.4 && c < un * 1.5, $"un cœur occupé = {un:0.0} %, mesuré {c:0.0} %"); return $"{c:0.0} % pour {un:0.0} % attendus";
    }

    [Test("Processus : une photo coûte moins de 40 ms", Reel = true)]
    public static string Cout() { var t = new ProcessTable(); t.Refresh(); var s = Stopwatch.StartNew(); for (int i = 0; i < 20; i++) t.Refresh(); double ms = s.Elapsed.TotalMilliseconds / 20; T.Vrai(ms < 40, $"{ms:0.0} ms"); return $"{ms:0.00} ms"; }

    [Test("Capteurs : valeurs plausibles", Reel = true)]
    public static string Capteurs()
    {
        using var m = new SystemMonitor(); m.Attendre(); Thread.Sleep(1000); m.Tick(); Thread.Sleep(1000); var s = m.Tick();
        T.Vrai(s.Cpu is > 0 and <= 100, "cpu " + s.Cpu); T.Vrai(s.CpuMhz is > 500 and < 7000, "MHz " + s.CpuMhz); T.Vrai(s.RamPct is > 5 and < 100, "ram");
        T.Vrai(s.DiskPct is >= 0 and <= 100, "disque"); if (Nvml.Available) T.Vrai(s.Gpu.Temp is > 15 and < 110 && s.Gpu.MemTotal > 0, "gpu");
        var sw = Stopwatch.StartNew(); m.Tick(); m.Tick(); double ms = sw.Elapsed.TotalMilliseconds / 2; T.Vrai(ms < 60, $"trop lent : {ms:0} ms");
        return $"CPU {s.Cpu:0}% {s.CpuMhz:0} MHz, GPU {s.Gpu.Load:0}% {s.Gpu.Temp:0}°C, RAM {s.RamPct:0}%, disque {s.DiskPct:0}% ; {ms:0.0} ms par relevé";
    }

    [Test("Processeur : voie de fond cohérente", Reel = true)]
    public static string Voie()
    {
        var l = CpuTopology.BackgroundLane(CpuTopology.Sets); T.Vrai(l.Length < CpuTopology.Sets.Count, "la voie de fond ne doit pas prendre tout le processeur");
        var deux = Enumerable.Range(0, 16).Select(i => new CpuSet((uint)(256 + i), i, i / 2, i / 8, 0)).ToList();
        T.Egal("264,265,266,267,268,269,270,271", string.Join(",", CpuTopology.BackgroundLane(deux)), "deux blocs");
        var hyb = Enumerable.Range(0, 12).Select(i => new CpuSet((uint)i, i, i, 0, i < 8 ? 1 : 0)).ToList();
        T.Egal("8,9,10,11", string.Join(",", CpuTopology.BackgroundLane(hyb)), "hybride");
        T.Egal(0, CpuTopology.BackgroundLane(Enumerable.Range(0, 4).Select(i => new CpuSet((uint)i, i, i, 0, 0)).ToList()).Length, "petit processeur");
        return $"{CpuTopology.Describe()}, {l.Length} fils pour le fond";
    }

    [Test("Journal : la valeur absente redevient absente")]
    public static void Absent()
    {
        Reg.DeleteTree(@"HKCU\Software\SurvoltTest"); var j = new Journal("t1.json");
        j.WriteReg("a", K, "x", RegData.Dword(1)); T.Egal("1", Reg.Text(K, "x")); j.UndoOwner("a"); T.Vrai(Reg.Read(K, "x") == null, "toujours là");
        T.Egal(0, j.Items.Count, "journal");
    }

    [Test("Journal : tous les types reviennent à l'identique")]
    public static void Types()
    {
        var j = new Journal("t2.json");
        var v = new (string, RegData, RegData)[] { ("d", RegData.Dword(0xFFFFFFFF), RegData.Dword(5)), ("q", new(RegistryValueKind.QWord, "18446744073709551615"), new(RegistryValueKind.QWord, "2")), ("s", RegData.Sz("é à"), RegData.Dword(3)), ("m", new(RegistryValueKind.MultiString, "a\nb"), new(RegistryValueKind.MultiString, "c")), ("b", new(RegistryValueKind.Binary, "00FF10"), new(RegistryValueKind.Binary, "01")), ("e", new(RegistryValueKind.ExpandString, "%TEMP%\\x"), RegData.Sz("y")) };
        foreach (var (n, a, _) in v) Reg.Write(K, n, a);
        foreach (var (n, _, b) in v) j.WriteReg("o", K, n, b);
        foreach (var (n, _, b) in v) T.Egal(b, Reg.Read(K, n)!, n);
        T.Vrai(j.UndoOwner("o").All(r => r == UndoResult.Restored), "annulation"); foreach (var (n, a, _) in v) T.Egal(a, Reg.Read(K, n)!, n);
    }

    [Test("Journal : reprend celui d'une autre copie de Survolt, sans écraser l'origine")]
    public static void Importe()
    {
        Change C(string cible, string vieux, string neuf) => new() { Owner = "x", Kind = "essai", Target = cible, Name = "v", Old = vieux, New = neuf };
        Store.Save("j-imp.json", new List<Change> { C("a", "1", "9") }); Store.Save("import-j-imp.json", new List<Change> { C("a", "5", "9"), C("b", "2", "4") });
        var j = new Journal("j-imp.json"); T.Egal(2, j.Items.Count); T.Egal("1", j.Items.First(c => c.Target == "a").Old, "origine écrasée"); T.Egal("2", j.Items.First(c => c.Target == "b").Old);
        T.Vrai(!File.Exists(Store.PathOf("import-j-imp.json")), "fichier repris deux fois"); T.Egal(2, new Journal("j-imp.json").Items.Count, "relu du disque");
    }

    [Test("Journal : relu depuis le disque après un plantage")]
    public static void Relu() { Reg.Write(K, "p", RegData.Dword(7)); new Journal("t3.json").WriteReg("o", K, "p", RegData.Dword(8)); new Journal("t3.json").UndoOwner("o"); T.Egal("7", Reg.Text(K, "p")); }

    [Test("Journal : l'origine survit à deux modifications")]
    public static void Double() { Reg.Write(K, "z", RegData.Dword(1)); var j = new Journal("t4.json"); j.WriteReg("o", K, "z", RegData.Dword(2)); j.WriteReg("o", K, "z", RegData.Dword(3)); j.UndoOwner("o"); T.Egal("1", Reg.Text(K, "z")); }

    [Test("Journal : un choix fait ailleurs est respecté")]
    public static void Ailleurs() { Reg.Write(K, "w", RegData.Dword(1)); var j = new Journal("t5.json"); j.WriteReg("o", K, "w", RegData.Dword(2)); Reg.Write(K, "w", RegData.Dword(9)); T.Egal(UndoResult.ChangedElsewhere, j.UndoOwner("o")[0]); T.Egal("9", Reg.Text(K, "w")); }

    static RegTweak Faux(uint on = 0, uint def = 1) => new() { Id = "t", Titre = "t", Effet = "", Categorie = "Jeux", Valeurs = [new(K, "tw", RegData.Dword(on), RegData.Dword(def))] };

    [Test("Réglage : allumer, éteindre, rallumer, éteindre")]
    public static void Cycle()
    {
        Reg.Write(K, "tw", RegData.Dword(0)); var j = new Journal("t6.json"); var t = Faux(); // déjà actif avant Survolt
        T.Egal(TweakState.Actif, t.Etat());
        for (int i = 0; i < 3; i++) { t.Annuler(j); T.Egal(TweakState.Inactif, t.Etat(), $"éteint {i}"); t.Appliquer(j); T.Egal(TweakState.Actif, t.Etat(), $"allumé {i}"); }
        T.Egal(0, j.Items.Count, "revenu à l'origine, rien à annuler");
    }

    [Test("Réglages : catalogue lisible, identifiants uniques, textes complets")]
    public static string Cata()
    {
        T.Egal(Catalogue.Tous.Count, Catalogue.Tous.Select(t => t.Id).Distinct().Count(), "doublons");
        foreach (var t in Catalogue.Tous) { T.Vrai(t.Effet.Length > 20 && t.Impact is >= 1 and <= 3 && Catalogue.Categories.Contains(t.Categorie), t.Id); t.Etat(); }
        // Tout réglage qui retire quelque chose doit le dire
        foreach (var t in Catalogue.Tous.Where(t => t.Niveau == Niveau.AuChoix && t.Id != "sys.cepc")) T.Vrai(t.Contrepartie != null, t.Id + " : contrepartie manquante");
        // Clé HKLM ou Policies sans droit admin déclaré = échec chez l'utilisateur
        foreach (var t in Catalogue.Tous.OfType<RegTweak>()) T.Egal(t.Valeurs.Any(v => v.Path.StartsWith("HKLM") || v.Path.Contains(@"\Policies\")), t.Admin, t.Id + " droit admin");
        return string.Join(", ", Catalogue.Tous.GroupBy(t => t.Etat()).Select(g => $"{g.Count()} {g.Key}"));
    }

    [Test("Réglages : chaîne DirectX modifiée sans perdre le reste")]
    public static void Merge() { T.Egal("VRROptimizeEnable=1;SwapEffectUpgradeEnable=1;", Catalogue.MergeFlags("SwapEffectUpgradeEnable=0;VRROptimizeEnable=1;", "SwapEffectUpgradeEnable", "1")); T.Egal("A=2;", Catalogue.MergeFlags(null, "A", "2")); }

    [Test("Énergie : plans lus correctement", Reel = true)]
    public static string Plans() { var a = Power.Active(); T.Vrai(a != Guid.Empty, "aucun plan actif"); T.Vrai(Power.List().Any(p => p.id == a), "plan actif absent de la liste"); return Power.NameOf(a); }

    [Test("NVIDIA : lecture des réglages du pilote", Reel = true)]
    public static string Nv()
    {
        if (!NvidiaDriver.Available) return "pas de NVIDIA";
        var ids = new[] { NvidiaDriver.PowerMode, NvidiaDriver.ShaderCacheSize, NvidiaDriver.PreRendered, NvidiaDriver.ThreadedGl, NvidiaDriver.FrameLimit };
        return "\n" + string.Join("\n", ids.Select(i => $"         {i:X8} {NvidiaDriver.SettingName(i) ?? "(sans nom public)"} = {NvidiaDriver.Get("", i)?.ToString("X") ?? "absent"}"));
    }

    [Test("NVIDIA : profil d'essai créé, écrit, relu, supprimé", Reel = true)]
    public static string NvEcrit()
    {
        if (!NvidiaDriver.Available) return "pas de NVIDIA";
        const string exe = @"C:\essai\survolt-essai-zz.exe", nom = "essai zz"; var res = new List<string>();
        try
        {
            foreach (var (id, v) in new[] { (NvidiaDriver.PowerMode, 1u), (NvidiaDriver.PreRendered, 1u), (NvidiaDriver.ShaderCacheSize, 0x2800u) })
            {
                NvidiaDriver.Set(exe, nom, id, v); T.Egal<uint?>(v, NvidiaDriver.GetOwn(exe, id), id.ToString("X")); NvidiaDriver.Set(exe, nom, id, null); T.Egal<uint?>(null, NvidiaDriver.GetOwn(exe, id), id.ToString("X") + " retiré"); res.Add(id.ToString("X"));
            }
        }
        catch (InvalidOperationException e) when (e.Message.Contains("administrateur")) { return e.Message; }
        finally { try { NvidiaDriver.DeleteProfile(nom); } catch { } }
        T.Vrai(NvidiaDriver.Get(exe, NvidiaDriver.PowerMode) == null, "profil d'essai toujours là"); return string.Join(", ", res) + " acceptés";
    }

    [Test("FPS : statistiques justes")]
    public static void Fps() { var f = Enumerable.Repeat(10.0, 99).Append(50.0).ToList(); var s = FpsStats.From(f); T.Proche(1000.0 * 100 / 1040, s.Average, 0.01); T.Proche(20, s.Low1, 0.01); T.Vrai(!FpsStats.From([]).Valid, "vide"); }

    [Test("FPS : un jeu à moteur web est compté sur l'enfant qui dessine")]
    public static void FpsEnfant()
    {
        static FpsStats S(double fps) => FpsStats.From(Enumerable.Repeat(1000 / fps, (int)fps).ToList()); var d = new Dictionary<int, FpsStats> { [11] = S(30), [12] = S(144) }; FpsStats L(int p) => d.GetValueOrDefault(p);
        T.Egal(12, FpsMeter.QuiDessine(10, [10, 11, 12], L), "enfant"); d[10] = S(60); T.Egal(10, FpsMeter.QuiDessine(10, [10, 11, 12], L), "le jeu dessine lui-même"); T.Egal(7, FpsMeter.QuiDessine(7, [7, 8], L), "aucune image"); T.Egal(0, FpsMeter.QuiDessine(0, [], L), "aucun jeu");
    }

    [Test("FPS : appli Electron réelle, de la fenêtre à l'image", Reel = true)]
    public static string FpsElectron()
    {
        using var m = new FpsMeter(); if (!m.Start()) return "refusé : " + m.Error; Thread.Sleep(5000); var t = new ProcessTable(); var ps = t.Refresh(); var vus = new List<string>();
        foreach (var n in new[] { "Discord", "comet", "claude", "Code" }) foreach (var p in System.Diagnostics.Process.GetProcessesByName(n).Where(p => p.MainWindowHandle != 0).Take(1))
        { int q = FpsMeter.QuiDessine(p.Id, ProcessTable.Family(ps, p.Id), x => m.Get(x, 4)); var f = m.Get(q, 4); vus.Add($"{n} fenêtre {p.Id} {(m.Get(p.Id, 4).Valid ? "avec" : "sans")} image, compté sur {q} : {f.Average:0} FPS"); }
        return string.Join(" ; ", vus);
    }

    [Test("FPS : traces Windows reçues", Reel = true)]
    public static string Etw() { using var m = new FpsMeter(); if (!m.Start()) return "refusé : " + m.Error; Thread.Sleep(4000); var a = m.GetAll(); m.Stop(); T.Vrai(!m.Running, "arrêt"); return string.Join(", ", a.Select(x => { try { return $"{Process.GetProcessById(x.Key).ProcessName} {x.Value.Average:0}"; } catch { return "?"; } })); }
}
