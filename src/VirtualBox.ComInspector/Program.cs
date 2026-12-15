using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text.Json;
using System.Text.Json.Serialization;

if (args.Length == 0 || args[0] is "--help" or "-h")
{
    Console.WriteLine("VirtualBox.ComInspector --output <file.json> [--major <n>] [--minor <n>] [--lcid <n>]");
    return 0;
}
if (!OperatingSystem.IsWindows()) return Fail("COM type-library inspection is available only on Windows.");

try
{
    var options = ParseOptions(args);
    if (!options.TryGetValue("output", out var output) || string.IsNullOrWhiteSpace(output)) return Fail("A valid --output path is required.");
    var libId = new Guid("d7569351-1750-46f0-936e-bd127d5bc264");
    var major = ushort.Parse(options.GetValueOrDefault("major", "1"));
    var minor = ushort.Parse(options.GetValueOrDefault("minor", "3"));
    var lcid = int.Parse(options.GetValueOrDefault("lcid", "0"));
    var hr = NativeMethods.LoadRegTypeLib(ref libId, major, minor, lcid, out var typeLib);
    Marshal.ThrowExceptionForHR(hr);

    try
    {
        typeLib.GetLibAttr(out var libAttrPtr);
        LibraryRecord library;
        try
        {
            var attr = Marshal.PtrToStructure<TYPELIBATTR>(libAttrPtr);
            library = new LibraryRecord(attr.guid, unchecked((ushort)attr.wMajorVerNum), unchecked((ushort)attr.wMinorVerNum), attr.lcid, attr.syskind.ToString());
        }
        finally { typeLib.ReleaseTLibAttr(libAttrPtr); }

        var types = new List<TypeRecord>();
        for (var i = 0; i < typeLib.GetTypeInfoCount(); i++)
        {
            typeLib.GetTypeInfo(i, out var info);
            try { types.Add(InspectType(info)); }
            finally { if (Marshal.IsComObject(info)) Marshal.ReleaseComObject(info); }
        }

        var result = new InspectionManifest("1.1", library, DateTimeOffset.UtcNow, types,
            "TYPEDESC decoding covers scalar VARTYPEs, pointers, SAFEARRAYs, C arrays and referenced user-defined types. COM aliases and platform ABI details should still be cross-checked against generated MIDL declarations.");
        var fullPath = Path.GetFullPath(output);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });
        File.WriteAllText(fullPath, json + Environment.NewLine);
        Console.WriteLine($"Wrote {types.Count} COM types and {types.Sum(t => t.Functions.Count)} functions to {fullPath}");
        return 0;
    }
    finally { if (Marshal.IsComObject(typeLib)) Marshal.ReleaseComObject(typeLib); }
}
catch (Exception ex) { return Fail(ex.ToString()); }

static TypeRecord InspectType(ITypeInfo info)
{
    info.GetTypeAttr(out var typeAttrPtr);
    TYPEATTR attr;
    try { attr = Marshal.PtrToStructure<TYPEATTR>(typeAttrPtr); }
    finally { info.ReleaseTypeAttr(typeAttrPtr); }
    info.GetDocumentation(-1, out var typeName, out var typeDoc, out _, out _);
    var functions = new List<MemberRecord>();
    var variables = new List<MemberRecord>();

    for (var index = 0; index < attr.cFuncs; index++)
    {
        info.GetFuncDesc(index, out var ptr);
        try
        {
            var func = Marshal.PtrToStructure<FUNCDESC>(ptr);
            var names = new string[Math.Max(1, func.cParams + 1)];
            info.GetNames(func.memid, names, names.Length, out var count);
            var parameters = new List<ParameterRecord>();
            for (var p = 0; p < func.cParams; p++)
            {
                var elementPtr = IntPtr.Add(func.lprgelemdescParam, p * Marshal.SizeOf<ELEMDESC>());
                var element = Marshal.PtrToStructure<ELEMDESC>(elementPtr);
                parameters.Add(new ParameterRecord(p < count - 1 ? names[p + 1] : $"arg{p}",
                    TypeDescFormatter.Format(info, element.tdesc), element.desc.paramdesc.wParamFlags.ToString()));
            }
            functions.Add(new MemberRecord(count > 0 ? names[0] : $"memid_{func.memid}", func.memid,
                func.invkind.ToString(), func.funckind.ToString(), func.callconv.ToString(),
                TypeDescFormatter.Format(info, func.elemdescFunc.tdesc), func.wFuncFlags.ToString(), parameters));
        }
        finally { info.ReleaseFuncDesc(ptr); }
    }

    for (var index = 0; index < attr.cVars; index++)
    {
        info.GetVarDesc(index, out var ptr);
        try
        {
            var variable = Marshal.PtrToStructure<VARDESC>(ptr);
            info.GetDocumentation(variable.memid, out var name, out _, out _, out _);
            variables.Add(new MemberRecord(name, variable.memid, "Variable", variable.varkind.ToString(), null,
                TypeDescFormatter.Format(info, variable.elemdescVar.tdesc), variable.wVarFlags.ToString(), []));
        }
        finally { info.ReleaseVarDesc(ptr); }
    }
    return new TypeRecord(typeName, attr.guid, attr.typekind.ToString(), attr.cFuncs, attr.cVars, typeDoc, functions, variables);
}

static int Fail(string message) { Console.Error.WriteLine($"error: {message}"); return 1; }
static Dictionary<string, string> ParseOptions(string[] values)
{
    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i < values.Length; i++)
    {
        if (!values[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= values.Length || values[i + 1].StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException($"Invalid option near '{values[i]}'.");
        result[values[i][2..]] = values[++i];
    }
    return result;
}

internal static class NativeMethods
{
    [DllImport("oleaut32.dll", PreserveSig = true)]
    internal static extern int LoadRegTypeLib(ref Guid rguid, ushort wVerMajor, ushort wVerMinor, int lcid, out ITypeLib typeLib);
}

internal static class TypeDescFormatter
{
    public static string Format(ITypeInfo owner, TYPEDESC desc, int depth = 0)
    {
        if (depth > 16) return "<maximum-type-depth>";
        var vt = (VarEnum)desc.vt;
        var name = vt.ToString();
        switch (vt)
        {
            case VarEnum.VT_PTR:
                return $"{FormatNested(owner, desc.lpValue, depth)}*";
            case VarEnum.VT_SAFEARRAY:
                return $"SAFEARRAY<{FormatNested(owner, desc.lpValue, depth)}>";
            case VarEnum.VT_CARRAY:
                if (desc.lpValue == IntPtr.Zero) return "CARRAY<?>";
                var array = Marshal.PtrToStructure<ArrayDescHeader>(desc.lpValue);
                var boundsOffset = Marshal.SizeOf<ArrayDescHeader>();
                var boundSize = Marshal.SizeOf<SafeArrayBound>();
                var dimensions = string.Join(",", Enumerable.Range(0, array.DimensionCount).Select(i =>
                {
                    var bound = Marshal.PtrToStructure<SafeArrayBound>(IntPtr.Add(desc.lpValue, boundsOffset + i * boundSize));
                    return $"{bound.ElementCount}@{bound.LowerBound}";
                }));
                return $"CARRAY<{Format(owner, array.ElementType, depth + 1)}>[{dimensions}]";
            case VarEnum.VT_USERDEFINED:
                if (desc.lpValue == IntPtr.Zero) return "USERDEFINED<?>";
                owner.GetRefTypeInfo(unchecked((int)desc.lpValue.ToInt64()), out var referenced);
                try
                {
                    referenced.GetDocumentation(-1, out var referencedName, out _, out _, out _);
                    return $"USERDEFINED:{referencedName}";
                }
                finally { if (Marshal.IsComObject(referenced)) Marshal.ReleaseComObject(referenced); }
            default:
                return name;
        }
    }

    private static string FormatNested(ITypeInfo owner, IntPtr pointer, int depth)
    {
        if (pointer == IntPtr.Zero) return "?";
        var nested = Marshal.PtrToStructure<TYPEDESC>(pointer);
        return Format(owner, nested, depth + 1);
    }
}

internal sealed record InspectionManifest(string SchemaVersion, LibraryRecord Library, DateTimeOffset InspectedUtc, IReadOnlyList<TypeRecord> Types, string Limitations);
internal sealed record LibraryRecord(Guid Guid, ushort MajorVersion, ushort MinorVersion, int Lcid, string SystemKind);
internal sealed record TypeRecord(string Name, Guid Guid, string TypeKind, int FunctionCount, int VariableCount, string? Documentation, IReadOnlyList<MemberRecord> Functions, IReadOnlyList<MemberRecord> Variables);
internal sealed record MemberRecord(string Name, int MemberId, string InvocationKind, string FunctionKind, string? CallingConvention, string ReturnType, string Flags, IReadOnlyList<ParameterRecord> Parameters);
internal sealed record ParameterRecord(string Name, string Type, string Flags);

[StructLayout(LayoutKind.Sequential)]
internal struct ArrayDescHeader
{
    public TYPEDESC ElementType;
    public ushort DimensionCount;
}

[StructLayout(LayoutKind.Sequential)]
internal struct SafeArrayBound
{
    public uint ElementCount;
    public int LowerBound;
}
