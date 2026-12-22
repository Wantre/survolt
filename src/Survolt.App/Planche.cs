using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Survolt.App.Ui;

namespace Survolt.App;

/// <summary>
/// Page type : un mot géant, une phrase, l'arc des sections à gauche et une seule section à droite.
/// « feuille » pose le contenu sur une dalle blanche, comme une épreuve imprimée.
/// </summary>
public abstract class Planche : UserControl, IPage
{
    protected readonly Engine _m = App.Moteur; protected readonly TextBlock Phrase = T("", "Phrase");
    protected readonly StackPanel Actions = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
    public ArcMenu Arc { get; } readonly Border _corps = new(); readonly Titre _titre; readonly bool _feuille;

    protected Planche(string titre, bool feuille, params string[] sections)
    {
        _titre = new Titre(titre, 80) { HorizontalAlignment = HorizontalAlignment.Left }; _feuille = feuille; Arc = new ArcMenu(sections, Choisir);
        if (feuille) { _corps.Background = B("Glace"); _corps.Padding = new(38, 28, 40, 0); }
        var tete = V(20, _titre, new Border { MinHeight = 40, Child = Cols("* auto", 24, Phrase.Al(v: VerticalAlignment.Bottom).Rg(1), Actions.Rg(3)) }); tete.Margin = new(40, 26, 40, 22);
        Content = new Grid { Children = { Rows("auto *", 0, tete, _corps), Arc } };
        Loaded += (_, _) => Marges(); SizeChanged += (_, _) => Marges();
    }
    void Marges() { double h = App.Fenetre.Scene.ActualHeight; if (h > 10) _corps.Margin = new(Lieux.Colonne(h), 0, _feuille ? 0 : 40, 0); }

    /// <summary>L'utilisateur a choisi une section sur l'arc.</summary>
    protected abstract void Choisir(int i);
    /// <summary>Remplace la section affichée.</summary>
    protected void Section(UIElement contenu) => _corps.Child = contenu;
    /// <summary>Section défilante : le bas s'efface doucement au lieu d'être coupé net.</summary>
    protected ScrollViewer Page(UIElement contenu)
    {
        var s = Scroll(contenu); if (contenu is FrameworkElement f && f.Margin == default) f.Margin = new(0, 0, 14, 34);
        s.OpacityMask = new LinearGradientBrush([new(Colors.Black, 0), new(Colors.Black, .94), new(Colors.Transparent, 1)], 90); return s;
    }
    protected static StackPanel Pile() => new();
    public virtual void Ouvrir(string? arg) { }
    public virtual void Tick() { }
    public virtual void Fermer() { }
}
