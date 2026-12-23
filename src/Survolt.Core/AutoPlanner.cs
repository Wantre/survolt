namespace Survolt.Core;

public enum Activity { Repos, Bureau, Navigation, Creation, Jeu }
/// <summary>Soute : en retrait comme Calme, et la carte graphique ne travaille pour lui que lorsque le jeu lui en laisse.</summary>
public enum Lane { Normal, Calme, Freine, Rapide, Sourdine, Soute }
public enum PowerMode { Habituel, Performance, Economie }
public enum AppRule { Auto, ToujoursCalmer, NePasToucher, ToujoursRapide }

public sealed record PlannerInput(
    double Now,                                       // secondes
    IReadOnlyDictionary<int, ProcInfo> Procs,
    int Foreground, bool Fullscreen, double IdleSeconds,
    double CpuTotal,
    IReadOnlyDictionary<int, double> GpuByPid,
    Func<ProcInfo, GameEntry?> FindGame,
    Func<string, AppRule> Rule,
    int OwnPid, int OwnSession, long Horloge = 0,      // Horloge : heure de Windows, pour l'âge des programmes
    IReadOnlySet<int>? Direct = null);                // Direct : la chaîne qui fabrique une diffusion en cours

public sealed class AutoPlan
{
    public Activity Activity;
    public PowerMode Power;
    public int GamePid; public GameEntry? Game;
    public int ForegroundPid; public string ForegroundName = "";
    public Dictionary<int, Lane> Lanes = new();
    public string Why = "";
}

/// <summary>Un état qui ne change d'avis que si la raison dure : un pic d'une seconde ne fait pas basculer le PC.</summary>
sealed class Tenue(double monter, double lacher)
{
    bool _etat, _vu; double _depuis;
    public bool Suivre(bool oui, bool non, double t)
    {
        if (!_vu) { _vu = true; _etat = oui; _depuis = t; return _etat; }
        if (_etat ? !non : !oui) _depuis = t; else if (t - _depuis >= (_etat ? lacher : monter)) { _etat = !_etat; _depuis = t; }
        return _etat;
    }
}

/// <summary>
/// Le cerveau du pilote automatique. Il ne touche à rien : il regarde et décide.
/// C'est ce qui permet de tester chaque décision.
/// </summary>
public sealed class AutoPlanner
{
    // Seuils du stabilisateur
    public double BusyCpu = 75, CalmCpu = 50, HogCpu = 8;
    public int BusyTicks = 3, CalmTicks = 5;
    public bool CalmBackgroundInGames = true, Stabilizer = true, ManagePower = true, EcoWhenIdle = true;
    public double GameLinger = 25;
    public double IdleAfter = 300;
    /// <summary>Systèmes maison confiés au cerveau : priorité à ce qui s'ouvre, horloge au pas, entretien de Windows en attente.</summary>
    public bool Tremplin, Metronome, Treve;
    /// <summary>Programmes qui montrent une fenêtre, familles comprises. Tenu à jour par le moteur.</summary>
    public HashSet<int> Visibles = [];
    public HashSet<int> Tremplins { get; } = [];
    readonly HashSet<(int, long)> _sourdine = [];
    public void OublierSourdine() { lock (_sourdine) _sourdine.Clear(); }

    int _busy, _calm; readonly Tenue _calme = new(30, 4), _effort = new(3, 20); // le repos s'installe en 30 s et se rompt en 4, l'effort arrive en 3 s et s'éteint en 20
    readonly Dictionary<int, int> _hogTicks = new();
    readonly HashSet<int> _braked = new();
    readonly HashSet<int> _recul = new(); // mis en retrait pendant la partie en cours
    readonly HashSet<int> _soute = new(); // calculs lourds sur la carte graphique, idem
    /// <summary>À partir de là, un programme de fond prend au jeu une part visible de la carte graphique. Une fenêtre encore à l'écran a droit à davantage.</summary>
    public const double GpuCache = 3, GpuVisible = 12;
    public bool Aiguillage = true;
    readonly Dictionary<int, int> _gpuTicks = new();
    int _gamePid; GameEntry? _game; double _gameSeen;

    /// <summary>
    /// Processus dont dépend le confort immédiat : son, voix, casque VR, capture, pilotes, sécurité.
    /// Les ralentir ferait plus de mal que de bien.
    /// </summary>
    static readonly HashSet<string> Vital = new(StringComparer.OrdinalIgnoreCase)
    {
        "Inactif", "Système", "System", "Registry", "Memory Compression", "Secure System", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "fontdrvhost",
        "dwm", "explorer", "sihost", "ctfmon", "TextInputHost", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "audiodg", "svchost", "conhost", "taskmgr", "RuntimeBroker", "dllhost", "ApplicationFrameHost", "LockApp",
        "Discord", "DiscordCanary", "DiscordPTB", "TeamSpeak", "ts3client_win64", "mumble", "voicemeeter", "voicemeeterpro", "voicemeeter8", "voicemeeter8x64", "Voicemod", "RtkAudUService64", "EqualizerAPO", "SteelSeriesSonar", "SteelSeriesEngine",
        "obs64", "obs32", "Streamlabs OBS", "Streamlabs Desktop", "XSplit.Core", "vMix64", "PRISMLiveStudio", "TikTok LIVE Studio", "TwitchStudio", "NVIDIA Overlay", "NVIDIA Broadcast", "nvcontainer", "nvsphelper64", "RadeonSoftware", "AMDRSServ",
        "vrserver", "vrcompositor", "vrmonitor", "vrdashboard", "OVRServer_x64", "OVRRedir", "VirtualDesktop.Streamer", "VirtualDesktop.Server", "ALVR Dashboard",
        "EasyAntiCheat", "EasyAntiCheat_EOS", "BEService", "BEService_x64", "vgc", "vgtray", "faceitclient", "MsMpEng", "NisSrv", "SecurityHealthService", "SecurityHealthSystray",
        "parsecd", "sunshine", "RemoteDesktop", "steamwebhelper_overlay", "gameoverlayui", "gameoverlayui64", "NordVPN", "nordvpn-service", "WireGuard", "joy2key", "DS4Windows",
    };
    static readonly HashSet<string> Browsers = new(StringComparer.OrdinalIgnoreCase)
    { "chrome", "msedge", "firefox", "brave", "opera", "opera_gx", "vivaldi", "comet", "arc", "zen", "librewolf", "waterfox", "thorium", "chromium", "ace" };
    static readonly HashSet<string> Creators = new(StringComparer.OrdinalIgnoreCase)
    { "blender", "Unity", "UnrealEditor", "devenv", "Code", "Cursor", "rider64", "idea64", "Photoshop", "Illustrator", "AfterFX", "Adobe Premiere Pro", "Resolve", "Audacity", "ableton live", "FL64", "RobloxStudioBeta", "Godot", "krita", "gimp-2.10", "Figma", "HandBrake", "Blockbench", "SubstancePainter" };
    static readonly HashSet<string> Players = new(StringComparer.OrdinalIgnoreCase)
    { "vlc", "mpc-hc64", "mpv", "PotPlayerMini64", "Netflix", "Video.UI", "Microsoft.Media.Player", "Spotify" };

    /// <summary>Programmes dont l'horloge précise est le métier : serveurs de jeu, encodeurs, langages.</summary>
    static readonly HashSet<string> Precis = new(StringComparer.OrdinalIgnoreCase) { "java", "javaw", "ffmpeg", "python", "pythonw", "blender", "obs-browser-page", "Reaper", "ableton live", "FL64", "Audacity" };
    /// <summary>Travaux d'entretien de Windows : utiles, jamais urgents.</summary>
    static readonly HashSet<string> Entretien = new(StringComparer.OrdinalIgnoreCase)
    { "TiWorker", "TrustedInstaller", "MoUsoCoreWorker", "UsoClient", "SearchIndexer", "SearchProtocolHost", "SearchFilterHost", "CompatTelRunner", "DeviceCensus", "WaaSMedicAgent", "mscorsvw", "ngen", "NGenTask", "defrag", "OneDriveStandaloneUpdater", "MicrosoftEdgeUpdate", "updater", "GoogleUpdater", "DiskSnapshot", "AggregatorHost" };
    public static bool EstEntretien(string name) => Entretien.Contains(name);
    public static bool IsVital(string name) => Vital.Contains(name);
    public static bool IsBrowser(string name) => Browsers.Contains(name);

    public AutoPlan Decide(PlannerInput x)
    {
        var plan = new AutoPlan { ForegroundPid = x.Foreground };
        x.Procs.TryGetValue(x.Foreground, out var fg);
        plan.ForegroundName = fg?.Name ?? "";

        DetectGame(x, fg);
        plan.GamePid = _gamePid; plan.Game = _game;

        bool calme = _calme.Suivre(x.CpuTotal < 25, x.CpuTotal > 35, x.Now), effort = _effort.Suivre(x.CpuTotal > 40, x.CpuTotal < 30, x.Now);
        plan.Activity =
            _gamePid != 0 ? Activity.Jeu :
            x.IdleSeconds > IdleAfter && calme ? Activity.Repos :
            fg != null && Browsers.Contains(fg.Name) ? Activity.Navigation :
            fg != null && Creators.Contains(fg.Name) ? Activity.Creation : Activity.Bureau;

        plan.Power = !ManagePower ? PowerMode.Habituel : plan.Activity switch
        {
            Activity.Jeu => PowerMode.Performance,
            Activity.Creation when effort => PowerMode.Performance,
            Activity.Repos when EcoWhenIdle => PowerMode.Economie,
            _ => PowerMode.Habituel,
        };

        // Ce qui est protégé : l'appli à l'écran, le jeu, leurs enfants, et le lanceur du jeu
        var keep = new HashSet<int>();
        if (fg != null) keep.UnionWith(ProcessTable.Family(x.Procs, fg.Pid));
        if (_gamePid != 0) { keep.UnionWith(ProcessTable.Family(x.Procs, _gamePid)); keep.UnionWith(ProcessTable.Ancestors(x.Procs, _gamePid)); }

        // Un direct ne se rattrape pas : on n'y touche jamais, sauf si l'utilisateur en a décidé autrement
        if (x.Direct != null) foreach (var d in x.Direct) if (x.Procs.TryGetValue(d, out var dp) && x.Rule(dp.Name) == AppRule.Auto) keep.Add(d);

        UpdateLoad(x, keep);
        lock (_sourdine) _sourdine.RemoveWhere(k => !x.Procs.TryGetValue(k.Item1, out var p) || p.Created != k.Item2); Tremplins.RemoveWhere(p => !x.Procs.ContainsKey(p));
        if (_gamePid == 0) { _recul.Clear(); _soute.Clear(); } else { _recul.RemoveWhere(p => !x.Procs.ContainsKey(p)); _soute.RemoveWhere(p => !x.Procs.ContainsKey(p) || keep.Contains(p)); }

        foreach (var p in x.Procs.Values)
        {
            if (p.Pid is 0 or 4 || p.Pid == x.OwnPid) continue;
            if (Treve && _gamePid != 0 && _game?.Boost != false && Entretien.Contains(p.Name)) { plan.Lanes[p.Pid] = Lane.Calme; continue; }
            if (p.Session != x.OwnSession) continue;
            var rule = x.Rule(p.Name);
            if (rule == AppRule.NePasToucher || Vital.Contains(p.Name)) continue;
            if (rule == AppRule.ToujoursRapide) { plan.Lanes[p.Pid] = Lane.Rapide; continue; }
            // Tremplin : ce qui vient de s'ouvrir passe devant, seulement si le PC est déjà chargé
            if (Tremplin && x.Horloge > 0 && x.CpuTotal > 60 && x.Horloge - p.Created is > 0 and < 100_000_000 && p.Pid != _gamePid && (keep.Contains(p.Pid) && _gamePid == 0 || x.Procs.TryGetValue(p.Parent, out var par) && par.Name.Equals("explorer", StringComparison.OrdinalIgnoreCase))) { plan.Lanes[p.Pid] = Lane.Rapide; Tremplins.Add(p.Pid); continue; }
            if (keep.Contains(p.Pid))
            {
                if (p.Pid == _gamePid) { if (_game?.SansContact != true && _game?.Boost != false) plan.Lanes[p.Pid] = Lane.Rapide; }
                continue;
            }
            if (rule == AppRule.ToujoursCalmer) { plan.Lanes[p.Pid] = Lane.Calme; continue; }
            // En jeu, seules les applis qui consomment vraiment sont déplacées : inutile de toucher à celles qui dorment.
            // Une fois en retrait, elles y restent jusqu'à la fin du jeu : pas de va-et-vient au moindre creux
            // Un rendu ou un calcul de fond peut prendre la moitié des images du jeu : la file de la carte graphique ne le sert plus qu'après
            if (_gamePid != 0 && Aiguillage && CalmBackgroundInGames && _game?.Boost != false && (_soute.Contains(p.Pid) || x.GpuByPid.GetValueOrDefault(p.Pid) is var gpu && gpu > (Visibles.Contains(p.Pid) ? GpuVisible : GpuCache))) { _soute.Add(p.Pid); plan.Lanes[p.Pid] = Lane.Soute; continue; }
            if (_gamePid != 0 && CalmBackgroundInGames && _game?.Boost != false && (p.CpuAvg > 0.15 || p.Cpu > 0.5 || _recul.Contains(p.Pid))) { _recul.Add(p.Pid); plan.Lanes[p.Pid] = Lane.Calme; continue; }
            if (_braked.Contains(p.Pid)) { plan.Lanes[p.Pid] = Lane.Freine; continue; }
            // Métronome : sans fenêtre visible, un programme n'a pas besoin d'accélérer l'horloge. Une fois au pas, il y reste tant qu'il est caché
            if (Metronome && !Visibles.Contains(p.Pid) && !Players.Contains(p.Name) && !Precis.Contains(p.Name)) lock (_sourdine) if (_sourdine.Contains(p.Key) || p.Reveils > 60 && p.CpuAvg < 3) { _sourdine.Add(p.Key); plan.Lanes[p.Pid] = Lane.Sourdine; }
        }

        plan.Why = Explain(plan);
        return plan;
    }

    void DetectGame(PlannerInput x, ProcInfo? fg)
    {
        if (fg != null && !Browsers.Contains(fg.Name) && !Players.Contains(fg.Name))
        {
            var g = x.FindGame(fg);
            // Jeu inconnu : plein écran et carte graphique occupée plusieurs secondes de suite
            double gpu = x.GpuByPid.GetValueOrDefault(fg.Pid);
            // Minecraft moddé tourne dans un Java anonyme, souvent en fenêtre : on accepte un seuil plus bas
            bool java = fg.Name is "javaw" or "java";
            int t = _gpuTicks[fg.Pid] = (java ? gpu > 10 : x.Fullscreen && gpu > 30) && !Creators.Contains(fg.Name) && !Vital.Contains(fg.Name) ? _gpuTicks.GetValueOrDefault(fg.Pid) + 1 : 0;
            if (g == null && t >= 5) g = java
                ? new GameEntry { Id = "minecraft", Nom = "Minecraft Java", Source = "Minecraft" }
                : new GameEntry { Id = "auto:" + fg.Name, Nom = fg.Name, Exe = fg.Path ?? "", Source = "Détecté" };
            if (g != null) { _gamePid = fg.Pid; _game = g; _gameSeen = x.Now; return; }
        }
        if (_gamePid == 0) return;
        // Alt+Tab : le jeu garde ses avantages un moment, et tant qu'il dessine encore
        bool alive = x.Procs.ContainsKey(_gamePid);
        bool drawing = ProcessTable.Family(x.Procs, _gamePid).Sum(p => x.GpuByPid.GetValueOrDefault(p)) > 15;
        if (alive && drawing) _gameSeen = x.Now;
        if (!alive || x.Now - _gameSeen > GameLinger) { _gamePid = 0; _game = null; }
    }

    void UpdateLoad(PlannerInput x, HashSet<int> keep)
    {
        _braked.RemoveWhere(p => !x.Procs.ContainsKey(p) || keep.Contains(p));
        if (!Stabilizer) { _braked.Clear(); return; }
        if (x.CpuTotal > BusyCpu) { _busy++; _calm = 0; } else if (x.CpuTotal < CalmCpu) { _calm++; _busy = 0; } else { _busy = 0; _calm = 0; }

        foreach (var p in x.Procs.Values)
        {
            if (keep.Contains(p.Pid) || p.Cpu < HogCpu) _hogTicks.Remove(p.Pid);
            else _hogTicks[p.Pid] = _hogTicks.GetValueOrDefault(p.Pid) + 1;
        }
        foreach (var k in _hogTicks.Keys.Where(k => !x.Procs.ContainsKey(k)).ToList()) _hogTicks.Remove(k);
        foreach (var k in _gpuTicks.Keys.Where(k => !x.Procs.ContainsKey(k)).ToList()) _gpuTicks.Remove(k);

        if (_busy >= BusyTicks) foreach (var (pid, n) in _hogTicks) if (n >= BusyTicks && !Demarre(x, pid) && x.FindGame(x.Procs[pid]) == null) _braked.Add(pid);
        if (_calm >= CalmTicks) _braked.Clear();
    }

    /// <summary>Un programme qui vient de s'ouvrir charge ses fichiers : le freiner à ce moment-là ferait attendre pour rien. Un jeu connu n'est jamais freiné, même derrière une autre fenêtre.</summary>
    static bool Demarre(PlannerInput x, int pid) => x.Horloge > 0 && x.Horloge - x.Procs[pid].Created is > 0 and < 900_000_000;

    static string Explain(AutoPlan p)
    {
        int calm = p.Lanes.Values.Count(l => l is Lane.Calme or Lane.Soute), brake = p.Lanes.Values.Count(l => l == Lane.Freine);
        return p.Activity switch
        {
            Activity.Jeu => $"{p.Game!.Nom} est prioritaire" + (calm > 0 ? $", {Fmt.Plural(calm, "programme de fond mis en retrait", "programmes de fond mis en retrait")}." : "."),
            Activity.Repos => "Tu n'es pas devant le PC, il se repose.",
            _ when brake > 0 => $"Processeur chargé : {Fmt.Plural(brake, "programme freiné", "programmes freinés")} pour garder {(p.ForegroundName.Length > 0 ? AppList.NiceName(p.ForegroundName, "") : "le bureau")} fluide.",
            Activity.Navigation => "Tu navigues. Rien ne gêne ton navigateur.",
            Activity.Creation => $"{AppList.NiceName(p.ForegroundName, "")} a la priorité.",
            _ => "Tout est calme. Je surveille.",
        };
    }
}
