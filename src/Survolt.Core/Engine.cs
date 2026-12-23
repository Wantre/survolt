using System.Diagnostics;

namespace Survolt.Core;

public sealed class Settings
{
    public bool Auto { get; set; } = true;
    public bool CalmerEnJeu { get; set; } = true;
    public bool Stabilisateur { get; set; } = true;
    public bool PlanEnergie { get; set; } = true;
    public bool EcoAuRepos { get; set; } = true;
    /// <summary>Se tenir à jour depuis la page des versions.</summary>
    public bool MisesAJour { get; set; } = true;
    /// <summary>Demandé à l'installation : examiner, chronométrer et optimiser à la première ouverture.</summary>
    public bool PremierDiagnostic { get; set; }
    /// <summary>Aller jusqu'aux réglages du niveau Maximum.</summary>
    public bool NiveauMax { get; set; }
    /// <summary>Réglages choisis à l'installation, posés au premier lancement.</summary>
    public List<string> APoser { get; set; } = [];
    public bool FermerReduit { get; set; } = true;
    public bool MiniAffichage { get; set; }
    public bool MiniEnJeuSeulement { get; set; } = true;
    public string MiniCoin { get; set; } = "haut-gauche";
    public bool SceneAnimee { get; set; } = true;
    public bool Lancement { get; set; } = true;
    public bool RetourProposer { get; set; } = true;
    public bool PremierLancement { get; set; } = true;
    public Dictionary<string, AppRule> Regles { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string? PlanHabituel { get; set; }
}

public sealed class Gains
{
    public Releve? Avant { get; set; }
    public Releve? Apres { get; set; }
    public ChargeResult? Charge { get; set; }
    public long OctetsLiberes { get; set; }
    public double RechercheRapport { get; set; }
    public double SecondesEnJeu { get; set; }
    public int Freinages { get; set; }
}

public sealed record AutoEvent(DateTime When, string Text, string Icon);

/// <summary>Chef d'orchestre : une boucle par seconde relie capteurs, cerveau et exécution.</summary>
public sealed class Engine : IDisposable
{
    public Settings Settings { get; } = Store.Load<Settings>("reglages.json");
    public Gains Gains { get; } = Store.Load<Gains>("gains.json");
    public Journal Journal { get; } = new();
    public GameLibrary Games { get; } = new();
    public ProcessTable Procs { get; } = new();
    public SystemMonitor Monitor { get; } = new();
    public Governor Governor { get; } = new();
    public FpsMeter Fps { get; } = new();
    public FileIndex Index { get; } = new();
    public AutoPlanner Planner { get; } = new();
    public AutoPlan Plan { get; private set; } = new() { Why = "Je prends mes marques." };
    public FpsStats GameFps { get; private set; }
    public List<AutoEvent> Events { get; } = [];
    public List<HealthIssue>? Issues { get; private set; }
    public AbTest? Ab { get; private set; }
    /// <summary>Levé après chaque tour de boucle, hors du fil de l'interface.</summary>
    public event Action? Ticked;
    /// <summary>Personne ne regarde : hors jeu, un battement toutes les 2 secondes suffit et coûte deux fois moins.</summary>
    public bool Discret { get; set; }
    public event Action<GameEntry>? GameStarted, GameEnded;

    readonly CancellationTokenSource _stop = new();
    readonly int _own = Environment.ProcessId, _session = Process.GetCurrentProcess().SessionId;
    Thread? _loop; GameSession? _run; GameEntry? _runGame; double _gpuSum, _cpuSum; int _sumN;
    readonly List<double> _runFrames = []; long _runStamp; PowerMode _power = PowerMode.Habituel; bool _powerTouched;
    /// <summary>Vrai pendant un test : le pilote n'interfère pas.</summary>
    public volatile bool Suspended;

    public Engine() { Catalogue.RegisterHandlers(Journal); Systemes = new(this); Diagnostic = new(this); Majs = new(this); }

    public void Start()
    {
        int n = Governor.Recover();
        if (n > 0) Say($"{Fmt.Plural(n, "programme rendu à son état", "programmes rendus à leur état")} d'origine après un arrêt brutal", "\uE777");
        // Notre plan encore actif sans raison : la session précédente n'a pas pu le rendre
        if (Power.Active() == Power.Survolt && !Journal.Owns("energie.plan") && Guid.TryParse(Settings.PlanHabituel, out var g)) Power.SetActive(g);
        if (Settings.APoser.Count > 0) { foreach (var x in Catalogue.Tous.Where(x => Settings.APoser.Contains(x.Id))) try { x.Appliquer(Journal); } catch (Exception q) { Log.Write($"{x.Titre} : {q.Message}"); } Settings.APoser = []; SaveSettings(); }
        SyncOptions(); Procs.Refresh(); if (Exemple.Actif) lock (Events) Events.AddRange(Exemple.Evenements());
        _loop = new Thread(Loop) { IsBackground = true, Name = "Pilote", Priority = ThreadPriority.AboveNormal }; _loop.Start();
        if (!Exemple.Actif) Task.Run(() => { Games.Scan(); });
    }

    public void SyncOptions()
    {
        Planner.CalmBackgroundInGames = Settings.CalmerEnJeu; Planner.Stabilizer = Settings.Stabilisateur;
        Planner.ManagePower = Settings.PlanEnergie; Planner.EcoWhenIdle = Settings.EcoAuRepos;
    }
    /// <summary>Survolt fait quelque chose qu'il ne faut pas couper.</summary>
    public bool Travaille => Suspended || Ab != null || Systemes.Renaissance.EnCours || Systemes.Ronde.EnCours != null || Systemes.Mirage.Courant != null;
    public void SaveSettings() { SyncOptions(); Store.Save("reglages.json", Settings); }
    public void SaveGains() => Store.Save("gains.json", Gains);
    public AppRule RuleOf(string exe) => Settings.Regles.GetValueOrDefault(exe);
    public void SetRule(string exe, AppRule r) { if (r == AppRule.Auto) Settings.Regles.Remove(exe); else Settings.Regles[exe] = r; SaveSettings(); }

    public void Say(string text, string icon = "\uE945")
    {
        lock (Events) { Events.Insert(0, new(DateTime.Now, text, icon)); if (Events.Count > 80) Events.RemoveAt(80); }
        Log.Write("Auto : " + text);
    }

    void Loop()
    {
        while (!_stop.IsCancellationRequested)
        {
            long t = Stopwatch.GetTimestamp();
            try { Tick(); } catch (Exception e) { Log.Write("Boucle : " + e); }
            try { Ticked?.Invoke(); } catch (Exception e) { Log.Write("Affichage : " + e.Message); }
            int wait = (Discret && Plan.Activity != Activity.Jeu && Ab == null ? 2000 : 1000) - (int)Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            _stop.Token.WaitHandle.WaitOne(Math.Max(200, wait));
        }
    }

    void Tick()
    {
        var s = Monitor.Tick(); var procs = Procs.Refresh(); if (Exemple.Actif) { Plan = Exemple.Plan(); return; }
        var (fg, full) = Native.Foreground();
        if (procs.TryGetValue(fg, out var fp)) Procs.PathOf(fp);
        if (_tour++ % 4 == 0) Voir(procs);
        if (Antenne.Regarder(procs)) Say("Un direct est en cours : je ne ralentis rien de ce qui le fabrique", "\uE714");
        var plan = Planner.Decide(new(Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency, procs, fg, full, Native.IdleSeconds(), s.Cpu, Monitor.GpuByPid,
            p => Games.Find(Procs.PathOf(p)), RuleOf, _own, _session, DateTime.UtcNow.ToFileTimeUtc(), Antenne.Pids));
        if (plan.Game != null && plan.Game.Id.StartsWith("auto:")) plan.Game = Games.Keep(plan.Game);
        else if (plan.Game?.Id == "minecraft") plan.Game = Games.All.FirstOrDefault(g => g.Id == "minecraft") ?? plan.Game;

        TrackGame(plan, s);
        Plan = plan; Systemes.Battre(Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency, s, procs, plan, Native.IdleSeconds());
        Majs.Battre(Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency, plan.Game == null && Antenne.Pids.Count == 0);
        if (Suspended || Ab != null) return;
        if (!Settings.Auto) { if (Governor.Active.Count > 0) Governor.RestoreAll(); SetPower(PowerMode.Habituel); return; }

        if (plan.Game == null) { _recul.Clear(); _evtRecul = null; }
        Governor.Leviers = Chercher(plan);
        var log = Governor.Apply(plan.Lanes, procs);
        foreach (var g in log.Where(x => x.ok).GroupBy(x => x.lane))
        {
            var names = g.Select(x => x.name).Distinct().ToList(); var list = string.Join(", ", names.Take(3).Select(n => AppList.NiceName(n, ""))) + (names.Count > 3 ? $" et {names.Count - 3} autres" : "");
            if (g.Key == Lane.Soute) { Systemes.Compter("aiguillage", names.Count); Say($"La carte graphique sert d'abord {plan.Game?.Nom ?? "le jeu"}. {list} {(names.Count > 1 ? "passent" : "passe")} après", "\uE7F4"); }
            else if (g.Key == Lane.Calme && plan.Game != null) Reculer(names);
            else if (g.Key == Lane.Calme) Say($"Mis en retrait : {list}", "\uE708");
            else if (g.Key == Lane.Freine) { Gains.Freinages += names.Count; Say($"Freiné, il prenait trop de processeur : {list}", "\uEC4A"); }
            else if (g.Key == Lane.Rapide && plan.Game == null) Systemes.Compter("tremplin", 1);
            else if (g.Key == Lane.Rapide) Say($"Prioritaire : {list}", "\uE945");
        }
        if (plan.Game != null && log.Any(x => x.lane == Lane.Rapide && !x.ok)) Say($"{plan.Game.Nom} est protégé, j'agis seulement autour de lui", "\uEA18");
        SetPower(Governor.Leviers.Plan || plan.Power != PowerMode.Performance ? plan.Power : PowerMode.Habituel, Systemes.Chercheur.EnEssai != null); Defendre();
    }

    /// <summary>Le chercheur n'essaie rien tant que le jeu n'est pas devant, mesurable et libre de monter : à la fréquence de l'écran, tout se vaut.</summary>
    Leviers Chercher(AutoPlan plan)
    {
        if (plan.Game == null || !Systemes.Actif("chercheur")) return Leviers.Defaut; var g = plan.Game; bool propice = g.Boost && plan.ForegroundPid == plan.GamePid && GameFps.Valid && GameFps.Average < DisplayInfo.Hz * .96 && Systemes.Mirage.Courant == null;
        return Systemes.Chercheur.Battre(Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency, g.Id, g.Nom, propice, l => l switch { Levier.Coeurs => Governor.LaneSize > 0 && Governor.UseLane && plan.Lanes.Values.Any(x => x is Lane.Calme or Lane.Soute), Levier.Bloc => Governor.BlocSize > 0 && !g.SansContact, Levier.Plan => Settings.PlanEnergie && !Journal.Owns("energie.plan"), _ => !g.SansContact }, m => FpsStats.From(Fps.FramesSince(PidImage, m)) is { Valid: true } s ? s.Average : 0);
    }

    int _tour; public Antenne Antenne { get; } = new();
    /// <summary>Un navigateur montre une fenêtre mais travaille dans vingt autres processus : toute la famille compte comme visible.</summary>
    void Voir(IReadOnlyDictionary<int, ProcInfo> procs)
    {
        var l = Fenetres.Lire().Visibles; var enfants = procs.Values.ToLookup(p => p.Parent); var tout = new HashSet<int>(); var q = new Queue<ProcInfo>();
        foreach (var pid in l) { if (!procs.TryGetValue(pid, out var r) || AutoPlanner.IsVital(r.Name) && r.Name.Equals("explorer", StringComparison.OrdinalIgnoreCase)) continue; while (procs.TryGetValue(r.Parent, out var par) && par.Created <= r.Created && par.Pid != r.Pid && par.Name.Equals(r.Name, StringComparison.OrdinalIgnoreCase)) r = par; q.Enqueue(r); }
        while (q.Count > 0) { var x = q.Dequeue(); if (!tout.Add(x.Pid)) continue; foreach (var k in enfants[x.Pid]) if (k.Created >= x.Created) q.Enqueue(k); }
        Planner.Visibles = tout;
    }

    readonly HashSet<string> _recul = new(StringComparer.OrdinalIgnoreCase); AutoEvent? _evtRecul;
    /// <summary>Une seule ligne de journal par partie : elle se complète au lieu de se répéter.</summary>
    void Reculer(List<string> noms)
    {
        var neufs = noms.Select(n => AppList.NiceName(n, "")).Where(_recul.Add).ToList(); if (neufs.Count == 0) return;
        var t = $"En retrait pendant le jeu : {string.Join(", ", _recul.Take(3))}" + (_recul.Count > 3 ? $" et {Fmt.Plural(_recul.Count - 3, "autre", "autres")}" : "");
        lock (Events)
        {
            int i = _evtRecul == null ? -1 : Events.IndexOf(_evtRecul); _evtRecul = new(i < 0 ? DateTime.Now : _evtRecul!.When, t, "\uE708");
            if (i >= 0) Events[i] = _evtRecul; else { Events.Insert(0, _evtRecul); if (Events.Count > 80) Events.RemoveAt(80); }
        }
        Log.Write("Auto : en retrait pendant le jeu : " + string.Join(", ", neufs));
    }

    /// <summary>
    /// Un autre optimiseur (Razer Cortex par exemple) peut écraser le plan en pleine partie, ou remettre le nôtre après coup.
    /// On corrige deux fois au plus, et seulement juste après notre propre changement : un choix fait à la main n'est jamais contredit.
    /// </summary>
    public static bool PlanAReprendre(Guid actif, PowerMode voulu, double secondes, int fois)
        => fois < 2 && secondes is > 2 and < 60 && (voulu == PowerMode.Performance ? actif != Power.Survolt : voulu == PowerMode.Habituel && actif == Power.Survolt);
    DateTime _planLe = DateTime.MinValue; int _planFois;
    void Defendre()
    {
        double s = (DateTime.Now - _planLe).TotalSeconds; if (s is <= 2 or >= 60 || _power == PowerMode.Habituel && Journal.Owns("energie.plan") || !PlanAReprendre(Power.Active(), _power, s, _planFois)) return;
        var g = _power == PowerMode.Performance ? Power.EnsurePerformancePlan() : Guid.TryParse(Settings.PlanHabituel, out var h) ? h : Power.Balanced; _planFois++;
        if (Power.SetActive(g)) Say($"Un autre programme avait changé le plan d'alimentation, je remets « {Power.NameOf(g)} »", "\uE7A7");
    }

    void SetPower(PowerMode m, bool muet = false)
    {
        if (m == _power) return; _planLe = DateTime.Now; _planFois = 0;
        if (m == PowerMode.Habituel) { RestorePower(muet); _power = m; return; }
        var cur = Power.Active();
        if (!_powerTouched) { Settings.PlanHabituel = cur.ToString(); Store.Save("reglages.json", Settings); }
        var want = m == PowerMode.Performance ? Power.EnsurePerformancePlan() : Power.Exists(Power.Balanced) ? Power.Balanced : cur;
        if (want != cur && Power.SetActive(want)) { _powerTouched = true; if (!muet) Say(m == PowerMode.Performance ? "Pleine puissance activée" : "PC inactif, je baisse la consommation", m == PowerMode.Performance ? "\uE945" : "\uE708"); }
        _power = m;
    }

    void RestorePower(bool muet = false)
    {
        if (!_powerTouched) return;
        // Si quelqu'un a changé de plan entre-temps, son choix passe avant le nôtre
        var cur = Power.Active();
        if ((cur == Power.Survolt || cur == Power.Balanced || cur == Power.High) && Guid.TryParse(Settings.PlanHabituel, out var g) && Power.SetActive(g) && !muet) Say($"Retour au plan « {Power.NameOf(g)} »", "\uE7A7");
        _powerTouched = false;
    }

    void TrackGame(AutoPlan plan, Sample s)
    {
        if (plan.Game?.Id != _runGame?.Id)
        {
            if (_runGame != null) EndRun();
            if (plan.Game != null)
            {
                _runGame = plan.Game; _run = new() { Debut = DateTime.Now, Boost = Settings.Auto && plan.Game.Boost }; _gpuSum = _cpuSum = 0; _sumN = 0; _runFrames.Clear();
                Fps.Start(); _runStamp = Stopwatch.GetTimestamp();
                Say($"{plan.Game.Nom} détecté", "\uE7FC"); GameStarted?.Invoke(plan.Game);
            }
        }
        if (_run == null || _runGame == null) return;
        long now = Stopwatch.GetTimestamp();
        int image = QuiDessine(plan.GamePid); var frames = Fps.FramesSince(image, _runStamp); _runStamp = now;
        if (plan.ForegroundPid == plan.GamePid) { _runFrames.AddRange(frames); _gpuSum += s.Gpu.Load; _cpuSum += s.CpuMaxCore; _sumN++; }
        if (_runFrames.Count > 400_000) _runFrames.RemoveRange(0, 100_000);
        GameFps = Fps.Get(image, 2);
        Gains.SecondesEnJeu++;
    }

    /// <summary>Processus dont on compte les images : le jeu, ou celui de ses enfants qui dessine.</summary>
    public int PidImage => QuiDessine(Plan.GamePid);
    int QuiDessine(int jeu) => FpsMeter.QuiDessine(jeu, ProcessTable.Family(Procs.Current, jeu), p => Fps.Get(p, 2));

    void EndRun()
    {
        var (g, r) = (_runGame!, _run!); _run = null; _runGame = null; GameFps = default;
        r.Minutes = (DateTime.Now - r.Debut).TotalMinutes;
        var st = FpsStats.From(_runFrames);
        if (st.Frames > 300) { r.Fps = st.Average; r.Low1 = st.Low1; }
        if (_sumN > 0) { r.GpuPct = _gpuSum / _sumN; r.CpuMaxCore = _cpuSum / _sumN; }
        g.MinutesTotal += r.Minutes; g.Dernier = DateTime.Now;
        if (r.Minutes > 0.5) { g.Sessions.Add(r); if (g.Sessions.Count > 60) g.Sessions.RemoveAt(0); }
        Games.Save(); SaveGains(); Fps.Stop();
        Say($"{g.Nom} fermé" + (r.Fps > 0 ? $", {r.Fps:0} FPS en moyenne" : ""), "\uE7FC"); GameEnded?.Invoke(g);
    }

    public Systemes Systemes { get; } public Diagnostic Diagnostic { get; } public MisesAJour Majs { get; }

    public Goulot.Limite LiveLimit()
    {
        var s = Monitor.Snapshot().TakeLast(8).ToArray(); if (s.Length < 4 || Plan.Game == null || !GameFps.Valid) return Goulot.Limite.Inconnu;
        int hz = DisplayInfo.Hz;
        return Goulot.Trouver(GameFps.Average, s.Average(x => x.Gpu.Load), s.Average(x => x.CpuMaxCore), s[^1].Gpu.MemTotal > 0 ? 100.0 * s[^1].Gpu.MemUsed / s[^1].Gpu.MemTotal : 0, hz);
    }

    public void ScanHealth(IProgress<string>? p = null) => Issues = Health.Scan(Procs, p);
    /// <summary>Le diagnostic complet ajoute ses points à ceux de l'examen de santé : l'accueil et la page montrent la même liste.</summary>
    internal void NoterPoints(List<HealthIssue> l) => Issues = l.OrderByDescending(i => i.Gravite).ToList();

    // ---------------- optimisation en un clic ----------------
    public List<Tweak> Pending(bool max) => Exemple.Actif ? Exemple.Proposes() : Catalogue.Tous.Where(t => (t.Niveau == Niveau.Recommande || (max && t.Niveau == Niveau.Maximum)) && t.Etat() == TweakState.Inactif).ToList();

    public (int ok, int admin, List<string> errors) ApplyAll(bool max, IProgress<(string, double)>? p = null)
    {
        var l = Pending(max); int ok = 0, adm = 0; var err = new List<string>();
        for (int i = 0; i < l.Count; i++)
        {
            p?.Report((l[i].Titre, (i + 1.0) / l.Count));
            try { l[i].Appliquer(Journal); if (l[i].Etat() == TweakState.Actif) ok++; else err.Add(l[i].Titre + " : Windows n'a pas gardé le réglage"); }
            catch (UnauthorizedAccessException) { adm++; }
            catch (Exception e) { err.Add($"{l[i].Titre} : {e.Message}"); }
        }
        if (ok > 0) Say($"{Fmt.Plural(ok, "réglage appliqué", "réglages appliqués")}", "\uE73E");
        return (ok, adm, err);
    }

    /// <summary>Rend le PC tel qu'il était avant Survolt.</summary>
    public (int ok, int kept, int failed) UndoEverything()
    {
        Governor.RestoreAll(); int ok = 0, kept = 0, bad = 0;
        foreach (var c in Journal.Items.Reverse()) switch (Journal.Undo(c)) { case UndoResult.Restored: ok++; break; case UndoResult.ChangedElsewhere: kept++; break; default: bad++; break; }
        SetPower(PowerMode.Habituel); if (Power.Active() != Power.Survolt) Power.DeleteSurvoltPlan();
        Say($"Tout est revenu comme avant ({ok} valeurs rendues)", "\uE7A7");
        return (ok, kept, bad);
    }

    public AbTest StartAb() { var t = new AbTest(this, Plan.GamePid, Plan.Game!); Ab = t; t.Done += () => { Ab = null; }; t.Start(); return t; }

    public void Dispose()
    {
        _stop.Cancel(); _loop?.Join(3000);
        if (_runGame != null) EndRun();
        Systemes.Dispose(); Governor.RestoreAll(); RestorePower(); Fps.Dispose(); SaveGains(); Monitor.Dispose();
    }
}

/// <summary>Preuve en jeu : boost coupé puis actif, en alternance ABBA, sur les FPS réels.</summary>
public sealed class AbTest(Engine e, int pid, GameEntry game)
{
    public const double WindowSeconds = 12, Settle = 3;
    static readonly bool[] Order = [false, true, true, false, false, true, true, false];
    public string Status { get; private set; } = "Préparation"; public double Progress { get; private set; }
    public AbResult? Result { get; private set; } public string? Error { get; private set; }
    public GameEntry Game => game; public event Action? Done;
    readonly CancellationTokenSource _cts = new();
    public void Cancel() => _cts.Cancel();
    public void Start() => Task.Run(Run);

    async Task Run()
    {
        try
        {
            if (!e.Fps.Start()) { Error = e.Fps.Error; return; }
            var plan = e.Plan.Lanes.ToDictionary(); var windows = new List<(bool on, FpsStats st)>(); var original = Power.Active();
            for (int i = 0; i < Order.Length; i++)
            {
                bool on = Order[i]; Status = on ? "Avec Survolt" : "Sans Survolt";
                e.Governor.Apply(on ? plan : new Dictionary<int, Lane>(), e.Procs.Current);
                if (e.Settings.PlanEnergie) Power.SetActive(on ? Power.EnsurePerformancePlan() : Guid.TryParse(e.Settings.PlanHabituel, out var g) ? g : original);
                await Task.Delay(TimeSpan.FromSeconds(Settle), _cts.Token);
                long t = Stopwatch.GetTimestamp();
                for (int k = 0; k < WindowSeconds * 4; k++)
                {
                    await Task.Delay(250, _cts.Token); Progress = (i + k / (WindowSeconds * 4)) / Order.Length;
                    if (!e.Procs.Current.ContainsKey(pid)) { Error = "Le jeu s'est fermé pendant le test."; return; }
                }
                var st = FpsStats.From(e.Fps.FramesSince(e.PidImage, t)); if (st.Valid) windows.Add((on, st));
            }
            Power.SetActive(original);
            if (windows.Count < 6) { Error = "Pas assez d'images mesurées. Reste dans la partie pendant le test."; return; }
            Result = Judge(windows); game.Preuve = Result; e.Games.Save(); Status = "Terminé"; Progress = 1;
        }
        catch (OperationCanceledException) { Error = "Test arrêté."; }
        catch (Exception x) { Error = x.Message; Log.Write("Test A/B : " + x); }
        finally { Done?.Invoke(); }
    }

    /// <summary>L'écart n'est « fiable » que s'il dépasse nettement les variations naturelles du jeu.</summary>
    public static AbResult Judge(List<(bool on, FpsStats st)> w)
    {
        var a = w.Where(x => !x.on).Select(x => x.st.Average).ToList(); var b = w.Where(x => x.on).Select(x => x.st.Average).ToList();
        double noise = Math.Sqrt(Math.Pow(Stats.StdDev(a), 2) / a.Count + Math.Pow(Stats.StdDev(b), 2) / b.Count), diff = Math.Abs(b.Average() - a.Average());
        return new()
        {
            Quand = DateTime.Now, FpsSans = a.Average(), FpsAvec = b.Average(), LowSans = w.Where(x => !x.on).Average(x => x.st.Low1), LowAvec = w.Where(x => x.on).Average(x => x.st.Low1),
            Fiable = diff > 2.5 * noise && diff / a.Average() > 0.01,
        };
    }
}
