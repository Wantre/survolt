using System.Runtime.InteropServices;

namespace Survolt.Core;

/// <summary>Le strict nécessaire de Direct3D 11, appelé sans bibliothèque. Les numéros sont les rangs des fonctions dans les tables de Windows.</summary>
public sealed unsafe class Graphique : IDisposable
{
    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr carte, int type, IntPtr sw, uint flags, int* niv, uint n, uint sdk, out IntPtr dev, out int obtenu, out IntPtr ctx);
    public IntPtr Dev { get; } public IntPtr Ctx { get; } public bool Logiciel { get; }
    readonly Dictionary<string, IntPtr> _prog = new(); readonly IntPtr _const, _doux;
    static void** T(IntPtr o) => *(void***)o;
    public static void Ok(int r, string quoi) { if (r < 0) throw new InvalidOperationException($"{quoi} : la carte graphique a refusé (0x{r:X8})"); }
    public static void Lacher(ref IntPtr o) { if (o != 0) Marshal.Release(o); o = 0; }

    public Graphique(bool logiciel = false, IntPtr carte = 0)
    {
        Logiciel = logiciel; int niv = 0xb000; Ok(D3D11CreateDevice(carte, carte != 0 ? 0 : logiciel ? 5 : 1, 0, 0x20, &niv, 1, 7, out var d, out _, out var c), "Direct3D 11"); Dev = d; Ctx = c;
        uint* b = stackalloc uint[6] { 256, 2, 4, 0x10000, 0, 0 }; IntPtr o; Ok(((delegate* unmanaged<IntPtr, void*, void*, IntPtr*, int>)T(Dev)[3])(Dev, b, null, &o), "tampon"); _const = o; // dynamique, constantes, écriture
        float* s = stackalloc float[13]; uint* u = (uint*)s; u[0] = 0x15; u[1] = u[2] = u[3] = 3; s[4] = 0; u[5] = 1; u[6] = 1; s[7] = s[8] = s[9] = s[10] = 0; s[11] = 0; s[12] = 0; Ok(((delegate* unmanaged<IntPtr, void*, IntPtr*, int>)T(Dev)[23])(Dev, s, &o), "échantillonneur"); _doux = o;
        foreach (var n in new[] { "Lumiere", "Moitie", "Reduire", "Relief", "Chercher", "Accorder", "Extraire", "Redresser", "Etaler", "Croiser", "Calmer", "Poser", "Voter", "Vider", "Semer", "Choisir", "Trier", "Plein", "Peindre", "Copier", "Jeu" })
        {
            using var f = typeof(Graphique).Assembly.GetManifestResourceStream(n + ".cso")!; var a = new byte[f.Length]; f.ReadExactly(a); int rang = n == "Plein" ? 12 : n is "Peindre" or "Copier" or "Jeu" ? 15 : 18; fixed (byte* p = a) Ok(((delegate* unmanaged<IntPtr, void*, nuint, IntPtr, IntPtr*, int>)T(Dev)[rang])(Dev, p, (nuint)a.Length, 0, &o), n); _prog[n] = o;
        }
    }

    public sealed class Image(int l, int h) : IDisposable { public IntPtr Tex, Srv, Uav, Rtv; public int L => l; public int H => h; public void Dispose() { Lacher(ref Srv); Lacher(ref Uav); Lacher(ref Rtv); Lacher(ref Tex); } }
    public const int BGRA = 87, RGBA8 = 28, RGBA16F = 10, R16F = 54, R32U = 42;

    public Image Creer(int l, int h, int format, bool calcul = false, bool cible = false)
    {
        var i = new Image(l, h); uint* d = stackalloc uint[11] { (uint)l, (uint)h, 1, 1, (uint)format, 1, 0, 0, 8u | (calcul ? 0x80u : 0) | (cible ? 0x20u : 0), 0, 0 }; IntPtr o; Ok(((delegate* unmanaged<IntPtr, void*, void*, IntPtr*, int>)T(Dev)[5])(Dev, d, null, &o), "image"); i.Tex = o;
        i.Srv = Vue(7, i.Tex); if (calcul) i.Uav = Vue(8, i.Tex); if (cible) i.Rtv = Vue(9, i.Tex); return i;
    }
    public IntPtr Vue(int rang, IntPtr tex) { IntPtr o; Ok(((delegate* unmanaged<IntPtr, IntPtr, void*, IntPtr*, int>)T(Dev)[rang])(Dev, tex, null, &o), "vue"); return o; }

    public void Constantes(ReadOnlySpan<float> v)
    {
        void** m = stackalloc void*[2]; Ok(((delegate* unmanaged<IntPtr, IntPtr, uint, int, uint, void*, int>)T(Ctx)[14])(Ctx, _const, 0, 4, 0, m), "réglages"); fixed (float* p = v) Buffer.MemoryCopy(p, m[0], 256, v.Length * 4); ((delegate* unmanaged<IntPtr, IntPtr, uint, void>)T(Ctx)[15])(Ctx, _const, 0);
    }
    /// <summary>Lance un calcul sur toute l'image de sortie.</summary>
    public void Calculer(string prog, Image sortie, int l, int h, params ReadOnlySpan<IntPtr> entrees) => Calculer2(prog, sortie, null, l, h, entrees);
    public void Calculer2(string prog, Image sortie, Image? seconde, int l, int h, params ReadOnlySpan<IntPtr> entrees)
    {
        IntPtr c = _const, s = _doux; IntPtr* u = stackalloc IntPtr[2] { sortie.Uav, seconde?.Uav ?? 0 }; const int N = 8; IntPtr* e = stackalloc IntPtr[N]; for (int i = 0; i < N; i++) e[i] = i < entrees.Length ? entrees[i] : 0; var t = T(Ctx);
        ((delegate* unmanaged<IntPtr, IntPtr, IntPtr*, uint, void>)t[69])(Ctx, _prog[prog], null, 0); ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, void>)t[71])(Ctx, 0, 1, &c); ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, void>)t[70])(Ctx, 0, 1, &s);
        ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, void>)t[67])(Ctx, 0, N, e); ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, uint*, void>)t[68])(Ctx, 0, 2, u, null); ((delegate* unmanaged<IntPtr, uint, uint, uint, void>)t[41])(Ctx, (uint)(l + 7) / 8, (uint)(h + 7) / 8, 1);
        u[0] = u[1] = 0; ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, uint*, void>)t[68])(Ctx, 0, 2, u, null); for (int i = 0; i < N; i++) e[i] = 0; ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, void>)t[67])(Ctx, 0, N, e);
    }
    /// <summary>Peint toute la cible avec un programme de couleur.</summary>
    public void Peindre(string prog, IntPtr cible, int l, int h, params ReadOnlySpan<IntPtr> entrees)
    {
        IntPtr c = _const, s = _doux, z = 0; IntPtr* e = stackalloc IntPtr[8]; for (int i = 0; i < 8; i++) e[i] = i < entrees.Length ? entrees[i] : 0; var t = T(Ctx); float* v = stackalloc float[6] { 0, 0, l, h, 0, 1 };
        ((delegate* unmanaged<IntPtr, uint, IntPtr*, IntPtr, void>)t[33])(Ctx, 1, &cible, 0); ((delegate* unmanaged<IntPtr, uint, void*, void>)t[44])(Ctx, 1, v); ((delegate* unmanaged<IntPtr, IntPtr, void>)t[17])(Ctx, 0); ((delegate* unmanaged<IntPtr, int, void>)t[24])(Ctx, 4);
        ((delegate* unmanaged<IntPtr, IntPtr, IntPtr*, uint, void>)t[11])(Ctx, _prog["Plein"], null, 0); ((delegate* unmanaged<IntPtr, IntPtr, IntPtr*, uint, void>)t[9])(Ctx, _prog[prog], null, 0); ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, void>)t[16])(Ctx, 0, 1, &c); ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, void>)t[10])(Ctx, 0, 1, &s);
        ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, void>)t[8])(Ctx, 0, 8, e); ((delegate* unmanaged<IntPtr, uint, uint, void>)t[13])(Ctx, 3, 0); for (int i = 0; i < 8; i++) e[i] = 0; ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, void>)t[8])(Ctx, 0, 8, e); ((delegate* unmanaged<IntPtr, uint, IntPtr*, IntPtr, void>)t[33])(Ctx, 1, &z, 0);
    }
    public void Copier(IntPtr vers, IntPtr de) => ((delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)T(Ctx)[47])(Ctx, vers, de);
    /// <summary>Copie un morceau : la bordure d'une fenêtre ne fait pas partie du jeu.</summary>
    public void CopierZone(IntPtr vers, IntPtr de, int x, int y, int l, int h) { uint* b = stackalloc uint[6] { (uint)x, (uint)y, 0, (uint)(x + l), (uint)(y + h), 1 }; ((delegate* unmanaged<IntPtr, IntPtr, uint, uint, uint, uint, IntPtr, uint, void*, void>)T(Ctx)[46])(Ctx, vers, 0, 0, 0, 0, de, 0, b); }
    public void Envoyer(Image i, ReadOnlySpan<byte> points) { fixed (byte* p = points) ((delegate* unmanaged<IntPtr, IntPtr, uint, void*, void*, uint, uint, void>)T(Ctx)[48])(Ctx, i.Tex, 0, null, p, (uint)(i.L * 4), 0); }
    public void Pousser() => ((delegate* unmanaged<IntPtr, void>)T(Ctx)[111])(Ctx);

    /// <summary>Relit une image vers le processeur. Lent : réservé aux contrôles.</summary>
    public byte[] Lire(IntPtr tex, int l, int h, int format = BGRA, int octets = 4)
    {
        uint* d = stackalloc uint[11] { (uint)l, (uint)h, 1, 1, (uint)format, 1, 0, 3, 0, 0x20000, 0 }; IntPtr o; Ok(((delegate* unmanaged<IntPtr, void*, void*, IntPtr*, int>)T(Dev)[5])(Dev, d, null, &o), "relecture"); Copier(o, tex); void** m = stackalloc void*[2]; Ok(((delegate* unmanaged<IntPtr, IntPtr, uint, int, uint, void*, int>)T(Ctx)[14])(Ctx, o, 0, 1, 0, m), "relecture");
        var r = new byte[l * h * octets]; uint pas = *(uint*)(m + 1); for (int y = 0; y < h; y++) Marshal.Copy((IntPtr)((byte*)m[0] + y * pas), r, y * l * octets, l * octets); ((delegate* unmanaged<IntPtr, IntPtr, uint, void>)T(Ctx)[15])(Ctx, o, 0); Marshal.Release(o); return r;
    }

    /// <summary>Petite image relue sans faire attendre la carte graphique : on demande, on repasse plus tard.</summary>
    public sealed class Relecture : IDisposable
    {
        readonly Graphique _g; IntPtr _t; readonly int _l, _h, _o; public Relecture(Graphique g, int l, int h, int format, int octets) { _g = g; _l = l; _h = h; _o = octets; uint* d = stackalloc uint[11] { (uint)l, (uint)h, 1, 1, (uint)format, 1, 0, 3, 0, 0x20000, 0 }; IntPtr o; Ok(((delegate* unmanaged<IntPtr, void*, void*, IntPtr*, int>)T(g.Dev)[5])(g.Dev, d, null, &o), "relecture"); _t = o; }
        public void Demander(Image i) => _g.Copier(_t, i.Tex);
        /// <summary>Faux si la carte n'a pas fini et que l'on ne veut pas attendre.</summary>
        public bool Prendre(Span<byte> vers, bool attendre)
        {
            void** m = stackalloc void*[2]; int r = ((delegate* unmanaged<IntPtr, IntPtr, uint, int, uint, void*, int>)T(_g.Ctx)[14])(_g.Ctx, _t, 0, 1, attendre ? 0u : 0x100000u, m); if (r == unchecked((int)0x887A000A)) return false; Ok(r, "relecture"); uint pas = *(uint*)(m + 1); for (int y = 0; y < _h; y++) new ReadOnlySpan<byte>((byte*)m[0] + y * pas, _l * _o).CopyTo(vers[(y * _l * _o)..]); ((delegate* unmanaged<IntPtr, IntPtr, uint, void>)T(_g.Ctx)[15])(_g.Ctx, _t, 0); return true;
        }
        public void Dispose() => Lacher(ref _t);
    }

    // ---------------- chronomètre de la carte
    IntPtr Question(int type) { uint* d = stackalloc uint[2] { (uint)type, 0 }; IntPtr o; Ok(((delegate* unmanaged<IntPtr, void*, IntPtr*, int>)T(Dev)[24])(Dev, d, &o), "chronomètre"); return o; }
    void Debut(IntPtr q) => ((delegate* unmanaged<IntPtr, IntPtr, void>)T(Ctx)[27])(Ctx, q); void Fin(IntPtr q) => ((delegate* unmanaged<IntPtr, IntPtr, void>)T(Ctx)[28])(Ctx, q);
    bool Reponse(IntPtr q, void* p, uint n) { var c = System.Diagnostics.Stopwatch.StartNew(); while (c.ElapsedMilliseconds < 4000) { if (((delegate* unmanaged<IntPtr, IntPtr, void*, uint, uint, int>)T(Ctx)[29])(Ctx, q, p, n, 0) == 0) return true; Thread.Yield(); } return false; }
    /// <summary>Temps passé par la carte graphique sur ce travail, en millisecondes.</summary>
    public double Chronometrer(Action travail) { IntPtr dj = Question(3), a = Question(2), b = Question(2); try { Debut(dj); Fin(a); travail(); Fin(b); Fin(dj); Pousser(); ulong* f = stackalloc ulong[2]; ulong ta, tb; return Reponse(b, &tb, 8) && Reponse(a, &ta, 8) && Reponse(dj, f, 16) && (f[1] & 0xFFFFFFFF) == 0 ? (tb - ta) * 1000.0 / f[0] : -1; } finally { Lacher(ref dj); Lacher(ref a); Lacher(ref b); } }

    public void Dispose() { ((delegate* unmanaged<IntPtr, void>)T(Ctx)[110])(Ctx); foreach (var p in _prog.Values) Marshal.Release(p); Marshal.Release(_const); Marshal.Release(_doux); Marshal.Release(Ctx); Marshal.Release(Dev); }
}
