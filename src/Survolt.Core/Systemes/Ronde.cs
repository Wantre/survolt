namespace Survolt.Core;

public sealed class CarnetRonde { public Dictionary<string, DateTime> Faites { get; set; } = new(); public DateTime? Derniere { get; set; } public long Rendus { get; set; } public int Fichiers { get; set; } public List<string> Bilan { get; set; } = []; }

/// <summary>
/// Ronde : le ménage se fait quand personne n'est là. Dix minutes sans toucher au PC, aucun jeu, aucun direct : elle passe, une tâche à la fois.
/// Au premier mouvement de souris, elle s'arrête et reprendra plus tard. Elle ne jette que des restes vieux d'une semaine, dans des dossiers connus.
/// </summary>
public sealed class Ronde(Action<string, string> dire, Action<string, double> compter)
{
    public sealed record Tache(string Id, string Nom, double Jours, bool Admin, Func<CancellationToken, string?> Faire);
    readonly CarnetRonde _c = Store.Load<CarnetRonde>("ronde.json"); CancellationTokenSource? _s; double _essai = double.MinValue; public CarnetRonde Carnet => _c; public string? EnCours { get; private set; } public IReadOnlyList<Tache> Taches { get; private set; } = [];

    public static bool Moment(double inactif, bool jeu, bool direct, double cpu, double disque) => !jeu && !direct && inactif > 600 && cpu < 45 && disque < 35;
    public void Preparer(params Tache[] autres) => Taches = [new("menage", "Ménage", 7, false, Nettoyer), new("ssd", "Entretien du SSD", 30, true, Ssd), .. autres];
    public bool Due(Tache t, DateTime m) => (!t.Admin || Native.IsAdmin) && (!_c.Faites.TryGetValue(t.Id, out var d) || (m - d).TotalDays >= t.Jours);

    public void Battre(double t, double inactif, bool jeu, bool direct, Sample s)
    {
        if (_s is { } x) { if (inactif < 4 || jeu) x.Cancel(); return; }
        if (t - _essai < 60 || !Moment(inactif, jeu, direct, s.Cpu, s.DiskPct)) return; _essai = t; if (Taches.FirstOrDefault(k => Due(k, DateTime.Now)) is not { } a) return; Lancer(a);
    }
    /// <summary>Fait passer toutes les tâches tout de suite, à la demande.</summary>
    public async Task<List<string>> Tout() { var l = new List<string>(); foreach (var a in Taches.Where(a => !a.Admin || Native.IsAdmin)) if (await Lancer(a) is { } r) l.Add(r); return l; }
    Task<string?> Lancer(Tache a)
    {
        var s = _s = new(); EnCours = a.Nom; return Task.Run(() =>
        {
            string? r = null; try { var th = Thread.CurrentThread; var p = th.Priority; th.Priority = ThreadPriority.Lowest; try { r = a.Faire(s.Token); } finally { th.Priority = p; } } catch (OperationCanceledException) { } catch (Exception e) { Log.Write($"Ronde, {a.Nom} : {e.Message}"); }
            if (!s.IsCancellationRequested) { lock (_c) { _c.Faites[a.Id] = DateTime.Now; _c.Derniere = DateTime.Now; if (r != null) { _c.Bilan.Insert(0, r); while (_c.Bilan.Count > 12) _c.Bilan.RemoveAt(12); } Store.Save("ronde.json", _c); } if (r != null) dire("Ronde : " + char.ToLower(r[0]) + r[1..], "\uE8FB"); }
            EnCours = null; _s = null; return r;
        });
    }
    /// <summary>Restes que la ronde a le droit de jeter : les mêmes que le ménage proposé d'office, jamais plus jeunes qu'une semaine, jamais un cache de navigateur.</summary>
    public static List<CleanItem> Restes() { var l = Cleaner.Items([]).Where(i => i.ParDefaut && !i.Corbeille && (!i.Admin || Native.IsAdmin)).ToList(); foreach (var i in l) if (i.Age < TimeSpan.FromDays(7)) i.Age = TimeSpan.FromDays(7); return l; }
    string? Nettoyer(CancellationToken ct)
    {
        long o = 0; int n = 0; foreach (var i in Restes()) foreach (var d in i.Dossiers()) { var r = Cleaner.CleanDir(d, i.Age, ct); o += r.Libere; n += r.Fichiers; if (ct.IsCancellationRequested) break; }
        lock (_c) { _c.Rendus += o; _c.Fichiers += n; } compter("ronde", o); return n == 0 ? null : $"{Fmt.Bytes(o)} de restes jetés, {n:N0} fichiers vieux de plus d'une semaine.";
    }
    static string? Ssd(CancellationToken ct) { var l = Environment.SystemDirectory[..2]; return Shell.Run("defrag.exe", $"{l} /L", 600_000).code != 0 ? null : $"Zones libres du SSD {l} signalées au disque."; }
    public void Arreter() => _s?.Cancel();
}

/// <summary>Douane : rien ne s'ajoute au démarrage de Windows sans que tu l'apprennes.</summary>
public sealed class Douane
{
    public sealed class Registre { public HashSet<string> Connus { get; set; } = []; public Dictionary<string, DateTime> Arrivees { get; set; } = new(); }
    readonly Registre _r = Store.Load<Registre>("douane.json"); double _prochain = 40; public List<(StartupItem i, DateTime quand)> Nouveaux { get; private set; } = [];
    public static string Cle(StartupItem i) => $"{i.Source}|{i.TaskPath ?? i.ValueName}";
    /// <summary>Compare le démarrage à ce qui est connu. Au tout premier passage, tout ce qui est là est réputé voulu.</summary>
    public static List<StartupItem> Comparer(Registre r, List<StartupItem> l, DateTime m)
    {
        bool premier = r.Connus.Count == 0; var neufs = l.Where(i => i.Actif && r.Connus.Add(Cle(i))).ToList(); foreach (var i in l) r.Connus.Add(Cle(i)); if (premier) return []; foreach (var i in neufs) r.Arrivees[Cle(i)] = m; foreach (var k in r.Arrivees.Where(x => (m - x.Value).TotalDays > 30).Select(x => x.Key).ToList()) r.Arrivees.Remove(k); return neufs;
    }
    public void Battre(double t, double debut, IEnumerable<ProcInfo> procs, Action<string, string> dire)
    {
        if (t - debut < _prochain) return; _prochain = t - debut + 600; var p = procs.ToList(); Task.Run(() =>
        {
            try { var l = Startup.Scan(p); int avant = _r.Connus.Count; var n = Comparer(_r, l, DateTime.Now); foreach (var i in n) dire($"Douane : {i.Nom} vient de s'ajouter au démarrage de Windows", "\uE7BA"); if (avant != _r.Connus.Count) Store.Save("douane.json", _r); Nouveaux = l.Where(i => i.Actif && _r.Arrivees.ContainsKey(Cle(i))).Select(i => (i, _r.Arrivees[Cle(i)])).OrderByDescending(x => x.Item2).ToList(); } catch (Exception e) { Log.Write("Douane : " + e.Message); }
        });
    }
    public int Surveilles => _r.Connus.Count;
}
