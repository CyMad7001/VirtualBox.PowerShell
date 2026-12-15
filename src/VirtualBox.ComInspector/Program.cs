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
    if (!options.TryGetValue("output", out var output) || string.IsNullOrWhiteSpace(output))
        return Fail("A valid --output path is required.");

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
            library = new LibraryRecord(attr.guid, attr.wMajorVerNum, attr.wMinorVerNum, attr.lcid, attr.syskind.ToString());
        }
        finally { typeLib.ReleaseTLibAttr(libAttrPtr); }

        var types = new List<TypeRecord>();
        for (var i = 0; i < typeLib.GetTypeInfoCount(); i++)
        {
            typeLib.GetTypeInfo(i, out var info);
            try
            {
                info.GetTypeAttr(out var typeAttrPtr);
                TYPEATTR attr;
                try { attr = Marshal.PtrToStructure<TYPEATTR>(typeAttrPtr); }
                finally { info.ReleaseTypeAttr(typeAttrPtr); }

                info.GetDocumentation(-1, out var typeName, out var typeDoc, out _, out _);
                var functions = new List<MemberRecord>();
                var variables = new List<MemberRecord>();
                for (var memberIndex = 0; memberIndex < attr.cFuncs; memberIndex++)
                {
                    info.GetFuncDesc(memberIndex, out var funcPtr);
                    try
                    {
                        var func = Marshal.PtrToStructure<FUNCDESC>(funcPtr);
                        var names = new string[Math.Max(1, func.cParams + 1)];
                        info.GetNames(func.memid, names, names.Length, out var namesCount);
                        var parameters = new List<ParameterRecord>();
                        for (var p = 0; p < func.cParams; p++)
                        {
                            var elementPtr = IntPtr.Add(func.lprgelemdescParam, p * Marshal.SizeOf<ELEMDESC>());
                            var element = Marshal.PtrToStructure<ELEMDESC>(elementPtr);
                            parameters.Add(new ParameterRecord(p < namesCount - 1 ? names[p + 1] : $"arg{p}",
                                element.tdesc.vt.ToString(), element.desc.paramdesc.wParamFlags.ToString()));
                        }
                        functions.Add(new MemberRecord(namesCount > 0 ? names[0] : $"memid_{func.memid}", func.memid,
                            func.invkind.ToString(), func.funckind.ToString(), func.callconv.ToString(),
                            func.elemdescFunc.tdesc.vt.ToString(), func.wFuncFlags.ToString(), parameters));
                    }
                    finally { info.ReleaseFuncDesc(funcPtr); }
                }
                for (var memberIndex = 0; memberIndex < attr.cVars; memberIndex++)
                {
                    info.GetVarDesc(memberIndex, out var varPtr);
                    try
                    {
                        var variable = Marshal.PtrToStructure<VARDESC>(varPtr);
                        info.GetDocumentation(variable.memid, out var memberName, out _, out _, out _);
                        variables.Add(new MemberRecord(memberName, variable.memid, "Variable", variable.varkind.ToString(),
                            null, variable.elemdescVar.tdesc.vt.ToString(), variable.wVarFlags.ToString(), []));
                    }
                    finally { info.ReleaseVarDesc(varPtr); }
                }
                types.Add(new TypeRecord(typeName, attr.guid, attr.typekind.ToString(), attr.cFuncs, attr.cVars,
                    typeDoc, functions, variables));
            }
            finally { if (Marshal.IsComObject(info)) Marshal.ReleaseComObject(info); }
        }

        var result = new InspectionManifest("1.0", library, DateTimeOffset.UtcNow, types,
            "Member names, DISPIDs, invocation kinds, function flags, parameter names/directions and top-level VARTYPEs are captured. Nested TYPEDESC decoding and referenced-type resolution are subsequent work.");
        var fullPath = Path.GetFullPath(output);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });
        File.WriteAllText(fullPath, json + Environment.NewLine);
        Console.WriteLine($"Wrote {types.Count} COM types to {fullPath}");
    }
    finally { if (Marshal.IsComObject(typeLib)) Marshal.ReleaseComObject(typeLib); }
    return 0;
}
catch (Exception ex) { return Fail(ex.ToString()); }

static int Fail(string message) { Console.Error.WriteLine($"error: {message}"); return 1; }
static Dictionary<string, string> ParseOptions(string[] args)
{
    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i < args.Length; i++)
    {
        if (!args[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException($"Invalid option near '{args[i]}'.");
        result[args[i][2..]] = args[++i];
    }
    return result;
}

internal static class NativeMethods
{
    [DllImport("oleaut32.dll", PreserveSig = true)]
    internal static extern int LoadRegTypeLib(ref Guid rguid, ushort wVerMajor, ushort wVerMinor, int lcid, out ITypeLib typeLib);
}

internal sealed record InspectionManifest(string SchemaVersion, LibraryRecord Library, DateTimeOffset InspectedUtc, IReadOnlyList<TypeRecord> Types, string Limitations);
internal sealed record LibraryRecord(Guid Guid, ushort MajorVersion, ushort MinorVersion, int Lcid, string SystemKind);
internal sealed record TypeRecord(string Name, Guid Guid, string TypeKind, int FunctionCount, int VariableCount, string? Documentation, IReadOnlyList<MemberRecord> Functions, IReadOnlyList<MemberRecord> Variables);
internal sealed record MemberRecord(string Name, int MemberId, string InvocationKind, string FunctionKind, string? CallingConvention, string ReturnVariantType, string Flags, IReadOnlyList<ParameterRecord> Parameters);
internal sealed record ParameterRecord(string Name, string VariantType, string Flags);
