using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

if (args.Length == 0 || args[0] is "--help" or "-h")
{
    Console.WriteLine("VirtualBox.ComInspector --output <file.json> [--file <typelib.dll|tlb>] [--major <n>] [--minor <n>] [--lcid <n>]");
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
    var sourceFile = options.GetValueOrDefault("file");
    ITypeLib typeLib;
    int hr;
    if (string.IsNullOrWhiteSpace(sourceFile))
        hr = NativeMethods.LoadRegTypeLib(ref libId, major, minor, lcid, out typeLib);
    else
        hr = NativeMethods.LoadTypeLibEx(Path.GetFullPath(sourceFile), NativeMethods.RegKind.None, out typeLib);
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

        var pointerSizeBytes = library.SystemKind switch
        {
            "SYS_WIN16" => 2,
            "SYS_WIN32" => 4,
            "SYS_WIN64" => 8,
            _ => (int?)null
        };
        var types = new List<TypeRecord>();
        for (var i = 0; i < typeLib.GetTypeInfoCount(); i++)
        {
            typeLib.GetTypeInfo(i, out var info);
            try { types.Add(InspectType(info, pointerSizeBytes)); }
            finally { if (Marshal.IsComObject(info)) Marshal.ReleaseComObject(info); }
        }

        var result = new InspectionManifest("1.4", library, DateTimeOffset.UtcNow, types,
            "TYPEDESC is emitted as recursive structured evidence with referenced type GUIDs/kinds, pointer and array element descriptors, and C-array bounds. TYPEATTR instance size/alignment and VARDESC instance-field offsets/constants are recorded. Implemented-interface references, dual-interface vtable views, and FUNCDESC byte offsets are recorded. Vtable slots are emitted only for virtual functions when the type library declares a supported Windows target ABI and the byte offset is pointer-aligned; inherited layout must be validated against the referenced base interface. COM aliases and platform ABI details should still be cross-checked against generated MIDL declarations.");
        var fullPath = Path.GetFullPath(output);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });
        File.WriteAllText(fullPath, json + Environment.NewLine);
        if (string.IsNullOrWhiteSpace(sourceFile))
            Console.WriteLine($"Loaded COM type library {libId} v{major}.{minor} from registry.");
        else
            Console.WriteLine($"Loaded COM type library from {Path.GetFullPath(sourceFile)} without registration.");
        Console.WriteLine($"Wrote {types.Count} COM types and {types.Sum(t => t.Functions.Count)} functions to {fullPath}");
        return 0;
    }
    finally { if (Marshal.IsComObject(typeLib)) Marshal.ReleaseComObject(typeLib); }
}
catch (Exception ex) { return Fail(ex.ToString()); }

static TypeRecord InspectType(ITypeInfo info, int? pointerSizeBytes, bool inspectDualView = true)
{
    info.GetTypeAttr(out var typeAttrPtr);
    TYPEATTR attr;
    try { attr = Marshal.PtrToStructure<TYPEATTR>(typeAttrPtr); }
    finally { info.ReleaseTypeAttr(typeAttrPtr); }
    info.GetDocumentation(-1, out var typeName, out var typeDoc, out _, out _);
    var functions = new List<MemberRecord>();
    var variables = new List<VariableRecord>();
    var implementedInterfaces = new List<ImplementedInterfaceRecord>();

    for (var index = 0; index < attr.cImplTypes; index++)
    {
        info.GetRefTypeOfImplType(index, out var referenceHandle);
        info.GetRefTypeInfo(referenceHandle, out var implementedInfo);
        try
        {
            implementedInfo.GetTypeAttr(out var implementedAttrPtr);
            TYPEATTR implementedAttr;
            try { implementedAttr = Marshal.PtrToStructure<TYPEATTR>(implementedAttrPtr); }
            finally { implementedInfo.ReleaseTypeAttr(implementedAttrPtr); }
            implementedInfo.GetDocumentation(-1, out var implementedName, out _, out _, out _);
            info.GetImplTypeFlags(index, out var implementationFlags);
            implementedInterfaces.Add(new ImplementedInterfaceRecord(implementedName, implementedAttr.guid,
                implementedAttr.typekind.ToString(), implementationFlags.ToString()));
        }
        finally { if (Marshal.IsComObject(implementedInfo)) Marshal.ReleaseComObject(implementedInfo); }
    }

    var isDualInterface = (attr.wTypeFlags & TYPEFLAGS.TYPEFLAG_FDUAL) != 0;
    VtableInterfaceRecord? vtableInterface = null;
    if (isDualInterface && inspectDualView)
    {
        info.GetRefTypeOfImplType(-1, out var vtableReferenceHandle);
        info.GetRefTypeInfo(vtableReferenceHandle, out var vtableInfo);
        try
        {
            var vtableType = InspectType(vtableInfo, pointerSizeBytes, false);
            vtableInterface = new VtableInterfaceRecord(vtableType.Name, vtableType.Guid, vtableType.TypeKind,
                vtableType.TypeFlags, vtableType.ImplementedInterfaces, vtableType.Functions);
        }
        finally { if (Marshal.IsComObject(vtableInfo)) Marshal.ReleaseComObject(vtableInfo); }
    }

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
                    TypeDescFormatter.Format(info, element.tdesc), element.desc.paramdesc.wParamFlags.ToString(),
                    TypeDescFormatter.Describe(info, element.tdesc)));
            }
            var statusCodes = new List<int>();
            if (func.lprgscode != IntPtr.Zero)
                for (var statusIndex = 0; statusIndex < func.cScodes; statusIndex++)
                    statusCodes.Add(Marshal.ReadInt32(func.lprgscode, statusIndex * sizeof(int)));
            var isVirtual = func.funckind is FUNCKIND.FUNC_VIRTUAL or FUNCKIND.FUNC_PUREVIRTUAL;
            int? vtableOffsetBytes = isVirtual ? func.oVft : null;
            int? vtableSlot = vtableOffsetBytes is int offset && pointerSizeBytes is int pointerSize &&
                offset >= 0 && offset % pointerSize == 0 ? offset / pointerSize : null;
            functions.Add(new MemberRecord(count > 0 ? names[0] : $"memid_{func.memid}", func.memid,
                func.invkind.ToString(), func.funckind.ToString(), func.callconv.ToString(),
                TypeDescFormatter.Format(info, func.elemdescFunc.tdesc), func.wFuncFlags.ToString(), parameters,
                vtableOffsetBytes, vtableSlot, func.cParamsOpt, statusCodes, TypeDescFormatter.Describe(info, func.elemdescFunc.tdesc)));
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
            variables.Add(new VariableRecord(name, variable.memid, variable.varkind.ToString(),
                TypeDescFormatter.Format(info, variable.elemdescVar.tdesc), variable.wVarFlags.ToString(),
                TypeDescFormatter.Describe(info, variable.elemdescVar.tdesc),
                variable.varkind == VARKIND.VAR_PERINSTANCE ? variable.desc.oInst : null,
                variable.varkind == VARKIND.VAR_CONST && variable.desc.lpvarValue != IntPtr.Zero
                    ? Convert.ToString(Marshal.GetObjectForNativeVariant(variable.desc.lpvarValue), CultureInfo.InvariantCulture) : null));
        }
        finally { info.ReleaseVarDesc(ptr); }
    }
    return new TypeRecord(typeName, attr.guid, attr.typekind.ToString(), attr.wTypeFlags.ToString(),
        attr.cFuncs, attr.cVars, typeDoc, implementedInterfaces, functions, variables, isDualInterface, vtableInterface,
        attr.cbSizeInstance, attr.cbAlignment);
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
    internal enum RegKind { Default = 0, Register = 1, None = 2 }

    [DllImport("oleaut32.dll", PreserveSig = true)]
    internal static extern int LoadRegTypeLib(ref Guid rguid, ushort wVerMajor, ushort wVerMinor, int lcid, out ITypeLib typeLib);

    [DllImport("oleaut32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    internal static extern int LoadTypeLibEx(string fileName, RegKind regKind, out ITypeLib typeLib);
}

internal static class TypeDescFormatter
{
    public static TypeDescriptorRecord Describe(ITypeInfo owner, TYPEDESC desc, int depth = 0)
    {
        if (depth > 24) return new("DepthLimit", ((VarEnum)desc.vt).ToString());
        var vt = (VarEnum)desc.vt;
        switch (vt)
        {
            case VarEnum.VT_PTR:
                return new("Pointer", vt.ToString(), ElementType: DescribeNested(owner, desc.lpValue, depth));
            case VarEnum.VT_SAFEARRAY:
                return new("SafeArray", vt.ToString(), ElementType: DescribeNested(owner, desc.lpValue, depth));
            case VarEnum.VT_CARRAY:
                if (desc.lpValue == IntPtr.Zero) return new("CArray", vt.ToString());
                var array = Marshal.PtrToStructure<ArrayDescHeader>(desc.lpValue);
                var boundsOffset = Marshal.SizeOf<ArrayDescHeader>();
                var boundSize = Marshal.SizeOf<SafeArrayBound>();
                var dimensions = Enumerable.Range(0, array.DimensionCount).Select(i =>
                {
                    var bound = Marshal.PtrToStructure<SafeArrayBound>(IntPtr.Add(desc.lpValue, boundsOffset + i * boundSize));
                    return new ArrayDimensionRecord(bound.ElementCount, bound.LowerBound);
                }).ToArray();
                return new("CArray", vt.ToString(), ElementType: Describe(owner, array.ElementType, depth + 1), Dimensions: dimensions);
            case VarEnum.VT_USERDEFINED:
                if (desc.lpValue == IntPtr.Zero) return new("UserDefined", vt.ToString());
                owner.GetRefTypeInfo(unchecked((int)desc.lpValue.ToInt64()), out var referenced);
                try
                {
                    referenced.GetTypeAttr(out var attrPtr);
                    TYPEATTR attr;
                    try { attr = Marshal.PtrToStructure<TYPEATTR>(attrPtr); }
                    finally { referenced.ReleaseTypeAttr(attrPtr); }
                    referenced.GetDocumentation(-1, out var name, out _, out _, out _);
                    var alias = attr.typekind == TYPEKIND.TKIND_ALIAS
                        ? Describe(referenced, attr.tdescAlias, depth + 1) : null;
                    return new("UserDefined", vt.ToString(), name, attr.guid, attr.typekind.ToString(), AliasTarget: alias);
                }
                finally { if (Marshal.IsComObject(referenced)) Marshal.ReleaseComObject(referenced); }
            default:
                return new("Scalar", vt.ToString());
        }
    }

    private static TypeDescriptorRecord DescribeNested(ITypeInfo owner, IntPtr pointer, int depth) =>
        pointer == IntPtr.Zero ? new("Unknown", "VT_EMPTY") : Describe(owner, Marshal.PtrToStructure<TYPEDESC>(pointer), depth + 1);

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
internal sealed record TypeRecord(string Name, Guid Guid, string TypeKind, string TypeFlags, int FunctionCount, int VariableCount, string? Documentation, IReadOnlyList<ImplementedInterfaceRecord> ImplementedInterfaces, IReadOnlyList<MemberRecord> Functions, IReadOnlyList<VariableRecord> Variables, bool IsDualInterface, VtableInterfaceRecord? VtableInterface, int InstanceSizeBytes, int AlignmentBytes);
internal sealed record VtableInterfaceRecord(string Name, Guid Guid, string TypeKind, string TypeFlags, IReadOnlyList<ImplementedInterfaceRecord> ImplementedInterfaces, IReadOnlyList<MemberRecord> Functions);
internal sealed record ImplementedInterfaceRecord(string Name, Guid Guid, string TypeKind, string Flags);
internal sealed record MemberRecord(string Name, int MemberId, string InvocationKind, string FunctionKind, string? CallingConvention, string ReturnType, string Flags, IReadOnlyList<ParameterRecord> Parameters, int? VtableOffsetBytes = null, int? VtableSlot = null, int? OptionalParameterCount = null, IReadOnlyList<int>? StatusCodes = null, TypeDescriptorRecord? TypeDescriptor = null, int? FieldOffsetBytes = null, string? ConstantValue = null);
internal sealed record VariableRecord(string Name, int MemberId, string VariableKind, string Type, string Flags, TypeDescriptorRecord? TypeDescriptor = null, int? FieldOffsetBytes = null, string? ConstantValue = null);
internal sealed record ParameterRecord(string Name, string Type, string Flags, TypeDescriptorRecord? TypeDescriptor = null);
internal sealed record TypeDescriptorRecord(string Kind, string VarType, string? ReferencedTypeName = null, Guid? ReferencedTypeGuid = null, string? ReferencedTypeKind = null, TypeDescriptorRecord? ElementType = null, IReadOnlyList<ArrayDimensionRecord>? Dimensions = null, TypeDescriptorRecord? AliasTarget = null);
internal sealed record ArrayDimensionRecord(uint ElementCount, int LowerBound);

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
