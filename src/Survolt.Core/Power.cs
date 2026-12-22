using System.Runtime.InteropServices;
using System.Text;

namespace Survolt.Core;

/// <summary>Plans d'alimentation Windows, dont le plan « Survolt ».</summary>
public static unsafe class Power
{
    public static readonly Guid Balanced = new("381b4222-f694-41f0-9685-ff5bb260df2e");
    public static readonly Guid High = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    public static readonly Guid Survolt = new("5e7a0c1d-3b52-4f7e-9a61-7d2c5b90e401");

    static readonly Guid SubCpu = new("54533251-82be-4824-96c1-47b60b740d00");
    static readonly (Guid sub, Guid setting, uint value)[] Settings =
    [
        (SubCpu, new("893dee8e-2bef-41e0-89c6-b55d0929964c"), 100), // état minimal
        (SubCpu, new("bc5038f7-23e0-4960-96da-33abaf5935ec"), 100), // état maximal
        (SubCpu, new("0cc5b647-c1df-4637-891a-dec35c318583"), 100), // aucun cœur endormi
        (SubCpu, new("36687f9e-e3a5-4dbf-b1dc-15eb381c6863"), 0),   // préférence : performance
        (SubCpu, new("be337238-0d82-4146-a960-4f3749d470c7"), 2),   // turbo agressif
        (new("501a4d13-42af-4429-9fd1-a8218c268e20"), new("ee12f906-d277-404b-b6da-e5fa1a576df5"), 0), // PCIe éveillé
        (new("2a737441-1930-4402-8d77-b2bebba308a3"), new("48e6b7a6-50f5-4782-a5d4-53bb8f07e226"), 0), // USB éveillé
        (new("0012ee47-9041-4b5d-9b77-535fba8b1442"), new("6738e2c4-e8a5-4a42-b16a-e040e769756e"), 0), // disque éveillé
    ];

    public static Guid Active()
    {
        if (Native.PowerGetActiveScheme(IntPtr.Zero, out var p) != 0) return Guid.Empty;
        var g = *(Guid*)p; Native.LocalFree(p); return g;
    }
    public static bool SetActive(Guid g) => Native.PowerSetActiveScheme(IntPtr.Zero, ref g) == 0;

    public static List<(Guid id, string name)> List()
    {
        var res = new List<(Guid, string)>();
        for (uint i = 0; ; i++)
        {
            Guid g; uint n = 16;
            if (Native.PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 16, i, (byte*)&g, ref n) != 0) break;
            res.Add((g, NameOf(g)));
        }
        return res;
    }

    public static string NameOf(Guid g)
    {
        uint n = 1024; byte* b = stackalloc byte[1024];
        return Native.PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, b, ref n) == 0 ? new string((char*)b) : g.ToString();
    }

    public static bool Exists(Guid g) => List().Any(x => x.id == g);

    /// <summary>Crée le plan Survolt s'il manque. Renvoie le meilleur plan utilisable.</summary>
    public static Guid EnsurePerformancePlan()
    {
        if (Exists(Survolt)) return Survolt;
        var src = Exists(High) ? High : Balanced;
        var dest = Survolt; IntPtr pd = (IntPtr)(&dest);
        uint r = Native.PowerDuplicateScheme(IntPtr.Zero, ref src, ref pd);
        if (r != 0) { Log.Write($"Plan Survolt non créé ({r}), utilisation de {NameOf(src)}"); return src; }
        var g = Survolt;
        fixed (byte* n = Encoding.Unicode.GetBytes("Survolt\0")) Native.PowerWriteFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, n, 16);
        foreach (var s in Settings) { var sub = s.sub; var st = s.setting; Native.PowerWriteACValueIndex(IntPtr.Zero, ref g, ref sub, ref st, s.value); }
        return Survolt;
    }

    public static void DeleteSurvoltPlan() { var g = Survolt; if (Exists(g) && Active() != g) Native.PowerDeleteScheme(IntPtr.Zero, ref g); }
}
