using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using static Survolt.App.Ui;

namespace Survolt.App;

/// <summary>Petit affichage par-dessus le jeu. Les clics le traversent et il ne prend jamais le focus.</summary>
public sealed class Mini : Window
{
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr h, int i, int v);
    readonly TextBlock _fps = T("", "Chiffre", null, 27), _low = T("", "Petit"), _cpu = T("", "Mesure", null, 15), _gpu = T("", "Mesure", null, 15), _temp = T("", "Petit"); readonly StackPanel _game;

    public Mini()
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true; ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; IsHitTestVisible = false; Title = "Survolt mini";
        _game = V(0, _fps, _low);
        static StackPanel C(string l, TextBlock v) => V(3, T(l, "Legende", null, 9.5), v); var corps = H(20, _game, C("Processeur", _cpu), C("Graphique", _gpu), _temp.Al(v: VerticalAlignment.Bottom)); corps.Margin = new(16, 9, 18, 10);
        Content = new Grid { Children = { new Dalle { Fond = B("Voile"), Contour = B("Filet"), Coin = 9 }, corps } };
        SourceInitialized += (_, _) => { var h = new WindowInteropHelper(this).Handle; SetWindowLongW(h, -20, GetWindowLongW(h, -20) | 0x20 | 0x80 | 0x08000000); };
        SizeChanged += (_, _) => Place();
    }

    void Place()
    {
        var c = App.Moteur.Settings.MiniCoin; var a = SystemParameters.WorkArea; const double m = 14;
        Left = c.EndsWith("droite") ? a.Right - ActualWidth - m : a.Left + m; Top = c.StartsWith("bas") ? a.Bottom - ActualHeight - m : a.Top + m;
    }

    public void Tick()
    {
        var e = App.Moteur; bool want = e.Settings.MiniAffichage && (!e.Settings.MiniEnJeuSeulement || e.Plan.Game != null);
        if (!want) { if (IsVisible) Hide(); return; }
        var s = e.Monitor.Last; _cpu.Text = $"{s.Cpu:0} %"; _gpu.Text = $"{s.Gpu.Load:0} %"; _temp.Text = s.Gpu.Temp > 0 ? $"{s.Gpu.Temp:0} °C" : "";
        _game.Visibility = e.GameFps.Valid ? Visibility.Visible : Visibility.Collapsed; if (e.GameFps.Valid) { _fps.Text = $"{e.GameFps.Average:0} FPS"; _low.Text = $"creux à {e.GameFps.Low1:0}"; }
        if (!IsVisible) Show(); Place();
    }
}
