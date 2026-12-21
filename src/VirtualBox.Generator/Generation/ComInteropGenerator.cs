using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using VirtualBox.Generator.Discovery;

namespace VirtualBox.Generator.Generation;

/// <summary>
/// Emits low-level, HRESULT-preserving COM interface declarations from a reconciled
/// VirtualBox type library. Pointer-like Automation values remain IntPtr so this layer
/// never silently applies an incorrect managed marshaling convention.
/// </summary>
public static class ComInteropGenerator
{
    private sealed record ManagedType(string Name, int IntrinsicPointerDepth = 0, bool IsRawByteBuffer = false);
    private sealed record InterfaceInput(ApiInterface Api, ComTypeEvidence Com, ComResolvedInterfaceLayout Layout,
        IReadOnlyList<ComFunctionEvidence> Functions, string? BaseInterfaceName);

    private static readonly HashSet<string> CSharpKeywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class",
        "const", "continue", "decimal", "default", "delegate", "do", "double", "else", "enum", "event",
        "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto", "if",
        "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace", "new",
        "null", "object", "operator", "out", "override", "params", "private", "protected", "public",
        "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static",
        "string", "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong",
        "unchecked", "unsafe", "ushort", "using", "virtual", "void", "volatile", "while"
    };

    public static string Generate(ApiManifest manifest, ComTypeLibraryEvidence evidence,
        ComVtableLayoutResolution layouts, ComMethodReconciliation methods, bool isCompatible,
        string namespaceName = "VirtualBox.Interop.Generated")
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(methods);
        if (!isCompatible)
            throw new InvalidOperationException("COM interop generation is blocked because the XIDL/COM reconciliation report is not compatible.");
        if (!methods.IsCompatible || methods.Diagnostics.Any(IsError))
            throw new InvalidOperationException("COM method reconciliation contains blocking diagnostics.");
        if (layouts.Diagnostics.Any(IsError))
            throw new InvalidOperationException("COM vtable layout resolution contains blocking diagnostics.");
        if (evidence.Library is null || evidence.Library.Guid == Guid.Empty || layouts.TypeLibraryId != evidence.Library.Guid)
            throw new InvalidOperationException("The COM vtable layout does not belong to the supplied type library.");
        if (!string.IsNullOrWhiteSpace(manifest.Library?.Uuid) &&
            (!Guid.TryParse(manifest.Library.Uuid, out var xidlLibraryId) || xidlLibraryId != evidence.Library.Guid))
            throw new InvalidOperationException("The XIDL and COM type-library identities do not match.");

        namespaceName = ValidateNamespace(namespaceName);
        var enumNames = manifest.Enums
            .Where(item => ComXidlTargetPolicy.Classify(item.Metadata) == ComXidlTargetApplicability.Applicable)
            .Select(item => item.Name).ToHashSet(StringComparer.Ordinal);
        var comTypesByGuid = evidence.Types.Where(item => item.Guid != Guid.Empty)
            .GroupBy(item => item.Guid).ToDictionary(group => group.Key, group => group.ToArray());
        var comTypesByName = evidence.Types.GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var generatedInterfaceNames = manifest.Interfaces
            .Where(item => ComXidlTargetPolicy.Classify(item.Metadata) == ComXidlTargetApplicability.Applicable)
            .Select(item => item.Name).ToHashSet(StringComparer.Ordinal);
        var inputs = new List<InterfaceInput>();

        foreach (var api in manifest.Interfaces.OrderBy(item => item.Name, StringComparer.Ordinal))
        {
            var applicability = ComXidlTargetPolicy.Classify(api.Metadata);
            if (applicability == ComXidlTargetApplicability.Excluded) continue;
            if (applicability == ComXidlTargetApplicability.Unknown)
                throw new InvalidOperationException($"Interface '{api.Name}' has an unsupported XIDL target.");
            if (!Guid.TryParse(api.Uuid, out var iid))
                throw new InvalidOperationException($"COM interface '{api.Name}' has no valid XIDL IID.");
            if (!comTypesByGuid.TryGetValue(iid, out var candidates) || candidates.Length != 1)
                throw new InvalidOperationException($"COM interface '{api.Name}' does not map to exactly one type-library entry.");

            var comType = candidates[0];
            if (comType.TypeKind is not ("TKIND_INTERFACE" or "TKIND_DISPATCH"))
                throw new InvalidOperationException($"COM interface '{api.Name}' maps to unsupported type kind '{comType.TypeKind}'.");
            var layout = layouts.Interfaces.SingleOrDefault(item => item.InterfaceId == iid)
                ?? throw new InvalidOperationException($"COM interface '{api.Name}' has no resolved vtable layout.");
            if (!layout.IsComplete || layout.IsDispatchOnly)
                throw new InvalidOperationException($"COM interface '{api.Name}' does not have a complete callable vtable layout.");

            var functions = comType.IsDualInterface ? comType.VtableInterface?.Functions : comType.Functions;
            if (functions is null)
                throw new InvalidOperationException($"COM interface '{api.Name}' has no captured vtable functions.");
            var ownFunctions = functions.Where(IsVtableFunction).OrderBy(item => item.VtableSlot).ToArray();
            if (ownFunctions.Any(item => item.VtableSlot is null))
                throw new InvalidOperationException($"COM interface '{api.Name}' contains a function without a verified vtable slot.");
            if (ownFunctions.Select(item => item.VtableSlot!.Value).Distinct().Count() != ownFunctions.Length)
                throw new InvalidOperationException($"COM interface '{api.Name}' contains duplicate vtable slots.");
            var ownSlots = layout.Slots.Where(item => item.DeclaringInterfaceId == iid && !item.IsInherited && !item.IsRuntimeBaseMethod)
                .Select(item => item.Slot).ToHashSet();
            if (ownFunctions.Any(item => !ownSlots.Contains(item.VtableSlot!.Value)))
                throw new InvalidOperationException($"COM interface '{api.Name}' has a function not represented in its resolved vtable layout.");

            ValidateApiMemberMatches(api, methods);
            var baseName = ResolveBaseInterfaceName(layout, comTypesByGuid, generatedInterfaceNames);
            inputs.Add(new InterfaceInput(api, comType, layout, ownFunctions, baseName));
        }

        if (inputs.Count == 0)
            throw new InvalidOperationException("No Windows COM interfaces were eligible for interop generation.");

        var builder = new StringBuilder();
        builder.AppendLine("// <auto-generated />");
        builder.AppendLine("// Generated from reconciled VirtualBox XIDL and COM type-library evidence.");
        builder.AppendLine("// Low-level ABI surface: HRESULT is preserved and pointer-like values use IntPtr.");
        builder.AppendLine("#nullable enable");
        builder.AppendLine("using System;");
        builder.AppendLine("using System.Runtime.CompilerServices;");
        builder.AppendLine("using System.Runtime.InteropServices;");
        builder.AppendLine();
        builder.AppendLine($"namespace {namespaceName};");
        builder.AppendLine();
        EmitMetadata(builder, manifest, evidence);
        EmitEnums(builder, manifest);
        EmitVariant(builder);
        if (generatedInterfaceNames.Contains("IErrorInfo"))
            throw new InvalidOperationException("The XIDL surface unexpectedly declares IErrorInfo, which is reserved for the standard COM base interface.");
        EmitIErrorInfo(builder);
        foreach (var input in inputs)
            EmitInterface(builder, input, manifest, evidence, enumNames, comTypesByName);
        EmitFactory(builder, manifest, evidence, generatedInterfaceNames);
        return builder.ToString();
    }

    private static void ValidateApiMemberMatches(ApiInterface api, ComMethodReconciliation methods)
    {
        foreach (var method in api.Methods)
        {
            if (ComXidlTargetPolicy.Classify(method.Metadata) == ComXidlTargetApplicability.Excluded) continue;
            var match = methods.Matches.SingleOrDefault(item => !item.IsPropertyAccessor &&
                item.InterfaceName == api.Name && item.XidlMemberName == method.Name);
            if (match is null || !match.IsCompatible || match.VtableSlot is null)
                throw new InvalidOperationException($"XIDL method '{api.Name}.{method.Name}' has no compatible verified COM vtable match.");
        }
        foreach (var attribute in api.Attributes)
        {
            if (ComXidlTargetPolicy.Classify(attribute.Metadata) == ComXidlTargetApplicability.Excluded) continue;
            if (!string.IsNullOrWhiteSpace(attribute.Getter))
                RequireAccessor(attribute.Name + ".get");
            if (!string.IsNullOrWhiteSpace(attribute.Setter))
                RequireAccessor(attribute.Name + ".set");

            void RequireAccessor(string name)
            {
                var match = methods.Matches.SingleOrDefault(item => item.IsPropertyAccessor &&
                    item.InterfaceName == api.Name && item.XidlMemberName == name);
                if (match is null || !match.IsCompatible || match.VtableSlot is null)
                    throw new InvalidOperationException($"XIDL accessor '{api.Name}.{name}' has no compatible verified COM vtable match.");
            }
        }
    }

    private static string? ResolveBaseInterfaceName(ComResolvedInterfaceLayout layout,
        IReadOnlyDictionary<Guid, ComTypeEvidence[]> typesByGuid, IReadOnlySet<string> generatedNames)
    {
        if (layout.BaseInterfaceId is not Guid baseId || baseId == ComVtableLayoutResolver.IUnknownId ||
            baseId == ComVtableLayoutResolver.IDispatchId) return null;
        if (baseId == ComVtableLayoutResolver.IErrorInfoId)
            return "IErrorInfo";
        if (!typesByGuid.TryGetValue(baseId, out var candidates) || candidates.Length != 1)
            throw new InvalidOperationException($"Interface '{layout.Name}' has an unresolved custom base interface '{baseId}'.");
        var baseName = candidates[0].Name;
        if (!generatedNames.Contains(baseName))
            throw new InvalidOperationException($"Base interface '{baseName}' for '{layout.Name}' is not part of the generated COM surface.");
        return EscapeIdentifier(baseName);
    }

    private static void EmitMetadata(StringBuilder builder, ApiManifest manifest, ComTypeLibraryEvidence evidence)
    {
        builder.AppendLine("/// <summary>Identity of the VirtualBox COM contract used to generate this assembly.</summary>");
        builder.AppendLine("public static class VirtualBoxComMetadata");
        builder.AppendLine("{");
        builder.AppendLine($"    public const string VirtualBoxVersion = \"{EscapeString(manifest.VirtualBoxVersion)}\";");
        builder.AppendLine($"    public static readonly Guid TypeLibraryId = new Guid(\"{evidence.Library.Guid:D}\");");
        builder.AppendLine($"    public const int TypeLibraryMajorVersion = {evidence.Library.MajorVersion};");
        builder.AppendLine($"    public const int TypeLibraryMinorVersion = {evidence.Library.MinorVersion};");
        builder.AppendLine("}");
        builder.AppendLine();
    }

    private static void EmitEnums(StringBuilder builder, ApiManifest manifest)
    {
        foreach (var item in manifest.Enums.Where(value => ComXidlTargetPolicy.Classify(value.Metadata) == ComXidlTargetApplicability.Applicable)
                     .OrderBy(value => value.Name, StringComparer.Ordinal))
        {
            builder.AppendLine($"/// <summary>{EscapeXml(item.Description ?? item.Name)}</summary>");
            builder.AppendLine($"public enum {EscapeIdentifier(item.Name)} : int");
            builder.AppendLine("{");
            foreach (var value in item.Values)
            {
                if (string.IsNullOrWhiteSpace(value.Value))
                    throw new InvalidOperationException($"Enum value '{item.Name}.{value.Name}' has no numeric XIDL value.");
                builder.AppendLine($"    {EscapeIdentifier(value.Name)} = {EnumLiteral(value.Value)},");
            }
            builder.AppendLine("}");
            builder.AppendLine();
        }
    }

    private static void EmitVariant(StringBuilder builder)
    {
        builder.AppendLine("/// <summary>Raw 16-byte Automation VARIANT layout for low-level calls.</summary>");
        builder.AppendLine("[StructLayout(LayoutKind.Explicit, Size = 16)]");
        builder.AppendLine("public struct ComVariant");
        builder.AppendLine("{");
        builder.AppendLine("    [FieldOffset(0)] public ushort Vt;");
        builder.AppendLine("    [FieldOffset(2)] public ushort Reserved1;");
        builder.AppendLine("    [FieldOffset(4)] public ushort Reserved2;");
        builder.AppendLine("    [FieldOffset(6)] public ushort Reserved3;");
        builder.AppendLine("    [FieldOffset(8)] public long Int64Value;");
        builder.AppendLine("    [FieldOffset(8)] public double DoubleValue;");
        builder.AppendLine("    [FieldOffset(8)] public IntPtr PointerValue;");
        builder.AppendLine("}");
        builder.AppendLine();
    }

    private static void EmitIErrorInfo(StringBuilder builder)
    {
        builder.AppendLine("/// <summary>Standard COM IErrorInfo base interface.</summary>");
        builder.AppendLine("[ComImport]");
        builder.AppendLine("[Guid(\"1CF2B120-547D-101B-8E65-08002B2BD119\")]");
        builder.AppendLine("[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]");
        builder.AppendLine("public interface IErrorInfo");
        builder.AppendLine("{");
        builder.AppendLine("    [MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]");
        builder.AppendLine("    [PreserveSig]");
        builder.AppendLine("    int GetGUID([Out] out Guid pGuid);");
        builder.AppendLine("    [MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]");
        builder.AppendLine("    [PreserveSig]");
        builder.AppendLine("    int GetSource([Out] out IntPtr pBstrSource);");
        builder.AppendLine("    [MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]");
        builder.AppendLine("    [PreserveSig]");
        builder.AppendLine("    int GetDescription([Out] out IntPtr pBstrDescription);");
        builder.AppendLine("    [MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]");
        builder.AppendLine("    [PreserveSig]");
        builder.AppendLine("    int GetHelpFile([Out] out IntPtr pBstrHelpFile);");
        builder.AppendLine("    [MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]");
        builder.AppendLine("    [PreserveSig]");
        builder.AppendLine("    int GetHelpContext([Out] out uint pdwHelpContext);");
        builder.AppendLine("}");
        builder.AppendLine();
    }

    private static void EmitInterface(StringBuilder builder, InterfaceInput input, ApiManifest manifest,
        ComTypeLibraryEvidence evidence, IReadOnlySet<string> enumNames,
        IReadOnlyDictionary<string, ComTypeEvidence> comTypesByName)
    {
        var interfaceType = input.Com.IsDualInterface ? "InterfaceIsDual" :
            input.Com.TypeKind.Equals("TKIND_INTERFACE", StringComparison.OrdinalIgnoreCase) ? "InterfaceIsIUnknown" : "InterfaceIsIDispatch";
        var inheritance = input.BaseInterfaceName is null ? string.Empty : " : " + input.BaseInterfaceName;
        builder.AppendLine($"/// <summary>Raw COM vtable for {EscapeXml(input.Api.Name)}.</summary>");
        builder.AppendLine("[ComImport]");
        builder.AppendLine($"[Guid(\"{input.Com.Guid:D}\")]");
        builder.AppendLine($"[InterfaceType(ComInterfaceType.{interfaceType})]");
        builder.AppendLine($"public interface {EscapeIdentifier(input.Api.Name)}{inheritance}");
        builder.AppendLine("{");
        var signatures = new HashSet<string>(StringComparer.Ordinal);
        foreach (var function in input.Functions)
        {
            if (!string.Equals(function.ReturnType, "VT_HRESULT", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"COM method '{input.Api.Name}.{function.Name}' has unsupported return type '{function.ReturnType}'; HRESULT preservation is required.");
            if (!string.Equals(function.CallingConvention, "CC_STDCALL", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"COM method '{input.Api.Name}.{function.Name}' has unsupported calling convention '{function.CallingConvention}'; stdcall is required.");
            var parameters = function.Parameters ?? Array.Empty<ComFunctionParameterEvidence>();
            var declarations = parameters.Select((parameter, index) => BuildParameter(parameter, index, manifest, evidence, enumNames, comTypesByName)).ToArray();
            var methodName = IsIdentifier(function.Name) ? EscapeIdentifier(function.Name) : "ComMethod" + function.VtableSlot!.Value.ToString(CultureInfo.InvariantCulture);
            var signature = methodName + "(" + string.Join(",", declarations.Select(item => item.SignatureKey)) + ")";
            if (!signatures.Add(signature))
            {
                methodName += "_Slot" + function.VtableSlot!.Value.ToString(CultureInfo.InvariantCulture);
                signature = methodName + "(" + string.Join(",", declarations.Select(item => item.SignatureKey)) + ")";
                if (!signatures.Add(signature))
                    throw new InvalidOperationException($"COM interface '{input.Api.Name}' contains an unrepresentable duplicate method signature at slot {function.VtableSlot}.");
            }
            if (input.Com.IsDualInterface)
                builder.AppendLine($"    [DispId({function.MemberId})]");
            builder.AppendLine("    [MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]");
            builder.AppendLine("    [PreserveSig]");
            builder.AppendLine($"    int {methodName}({string.Join(", ", declarations.Select(item => item.Declaration))});");
        }
        builder.AppendLine("}");
        builder.AppendLine();
    }

    private static (string Declaration, string SignatureKey) BuildParameter(ComFunctionParameterEvidence parameter,
        int index, ApiManifest manifest, ComTypeLibraryEvidence evidence, IReadOnlySet<string> enumNames,
        IReadOnlyDictionary<string, ComTypeEvidence> comTypesByName)
    {
        var pointerDepth = CountPointerDepth(parameter.Type);
        var descriptor = parameter.TypeDescriptor;
        var descriptorPointerDepth = 0;
        while (descriptor is not null && descriptor.Kind.Equals("Pointer", StringComparison.OrdinalIgnoreCase))
        {
            descriptorPointerDepth++;
            descriptor = descriptor.ElementType ?? throw new InvalidOperationException($"Parameter '{parameter.Name}' has an incomplete pointer TYPEDESC.");
        }
        if (parameter.TypeDescriptor is not null && descriptorPointerDepth != pointerDepth)
            throw new InvalidOperationException($"Parameter '{parameter.Name}' pointer TYPEDESC depth ({descriptorPointerDepth}) differs from its formatted COM type ('{parameter.Type}').");

        var managed = ResolveManagedType(descriptor, parameter.Type, manifest, enumNames, comTypesByName, pointerDepth);
        var extraPointerDepth = pointerDepth - managed.IntrinsicPointerDepth;
        if (extraPointerDepth < 0)
            throw new InvalidOperationException($"Parameter '{parameter.Name}' has fewer pointer levels than its native type requires.");
        var direction = ReadDirection(parameter.Flags);
        var name = IsIdentifier(parameter.Name) ? EscapeIdentifier(parameter.Name) : "arg" + index.ToString(CultureInfo.InvariantCulture);
        string modifier;
        string attributes;

        if (managed.IsRawByteBuffer && extraPointerDepth == 0)
        {
            modifier = string.Empty;
            attributes = direction switch
            {
                ApiParameterDirection.In => "[In] ",
                ApiParameterDirection.Out => "[Out] ",
                ApiParameterDirection.InOut => "[In, Out] ",
                _ => string.Empty
            };
        }
        else if (extraPointerDepth == 0)
        {
            if (direction is ApiParameterDirection.Out or ApiParameterDirection.InOut)
                throw new InvalidOperationException($"Parameter '{parameter.Name}' is marked {direction} but its COM signature has no output pointer level.");
            modifier = string.Empty;
            attributes = direction == ApiParameterDirection.In ? "[In] " : string.Empty;
        }
        else if (extraPointerDepth == 1)
        {
            modifier = direction == ApiParameterDirection.Out ? "out " : "ref ";
            attributes = direction switch
            {
                ApiParameterDirection.In => "[In] ",
                ApiParameterDirection.Out => "[Out] ",
                ApiParameterDirection.InOut => "[In, Out] ",
                _ => string.Empty
            };
        }
        else
        {
            throw new InvalidOperationException($"Parameter '{parameter.Name}' requires {extraPointerDepth} explicit pointer levels beyond its native base type; this generator currently supports at most one additional level.");
        }

        var declaration = attributes + modifier + managed.Name + " " + name;
        var signatureKey = attributes + modifier + managed.Name;
        return (declaration, signatureKey);
    }

    private static ManagedType ResolveManagedType(ComTypeDescriptorEvidence? descriptor, string typeText,
        ApiManifest manifest, IReadOnlySet<string> enumNames, IReadOnlyDictionary<string, ComTypeEvidence> comTypesByName,
        int pointerDepth)
    {
        if (descriptor is null)
        {
            var baseText = typeText.Trim();
            if (pointerDepth > 0) baseText = baseText[..^pointerDepth].Trim();
            if (baseText.StartsWith("SAFEARRAY<", StringComparison.OrdinalIgnoreCase)) return new("IntPtr");
            if (baseText.StartsWith("USERDEFINED:", StringComparison.OrdinalIgnoreCase))
            {
                var name = baseText["USERDEFINED:".Length..].Trim();
                if (enumNames.Contains(name)) return new(EscapeIdentifier(name));
                if (comTypesByName.TryGetValue(name, out var comType) && comType.TypeKind is "TKIND_INTERFACE" or "TKIND_DISPATCH")
                    return new("IntPtr", 1);
                return name.Equals("GUID", StringComparison.OrdinalIgnoreCase) ? new("Guid") : new("int");
            }
            if (baseText.StartsWith("VT_", StringComparison.OrdinalIgnoreCase))
            {
                var scalar = MapScalar(baseText);
                return baseText.Equals("VT_UI1", StringComparison.OrdinalIgnoreCase) && pointerDepth > 0
                    ? new("IntPtr", 1, true) : new(scalar);
            }
            throw new InvalidOperationException($"Parameter type '{typeText}' has no structured TYPEDESC and cannot be mapped safely.");
        }

        switch (descriptor.Kind)
        {
            case "Scalar":
                if (descriptor.VarType.Equals("VT_UI1", StringComparison.OrdinalIgnoreCase) && pointerDepth > 0)
                    return new("IntPtr", 1, true);
                return new(MapScalar(descriptor.VarType));
            case "SafeArray":
            case "CArray":
                return new("IntPtr");
            case "UserDefined":
            {
                var name = descriptor.ReferencedTypeName ?? string.Empty;
                var kind = descriptor.ReferencedTypeKind;
                if (string.IsNullOrWhiteSpace(kind) && comTypesByName.TryGetValue(name, out var resolved)) kind = resolved.TypeKind;
                if (kind is "TKIND_INTERFACE" or "TKIND_DISPATCH") return new("IntPtr", 1);
                if (kind == "TKIND_COCLASS") return new("IntPtr", 1);
                if (name.Equals("GUID", StringComparison.OrdinalIgnoreCase)) return new("Guid");
                if (enumNames.Contains(name)) return new(EscapeIdentifier(name));
                if (kind == "TKIND_ENUM") return new("int");
                if (kind == "TKIND_ALIAS")
                {
                    if (descriptor.AliasTarget?.Kind == "Scalar") return new(MapScalar(descriptor.AliasTarget.VarType));
                    if (descriptor.AliasTarget?.Kind == "UserDefined" && descriptor.AliasTarget.ReferencedTypeKind == "TKIND_ENUM")
                        return new(enumNames.Contains(name) ? EscapeIdentifier(name) : "int");
                    if (descriptor.AliasTarget?.Kind == "Pointer") return new("IntPtr");
                    return new("int");
                }
                if (kind is "TKIND_RECORD" or "TKIND_UNION")
                {
                    if (pointerDepth > 0) return new("IntPtr", 1);
                    throw new InvalidOperationException($"By-value COM record '{name}' has no generated structure layout.");
                }
                if (manifest.Structs.Any(item => item.Name == name))
                {
                    if (pointerDepth > 0) return new("IntPtr", 1);
                    throw new InvalidOperationException($"By-value XIDL structure '{name}' has no generated COM layout.");
                }
                return new("IntPtr");
            }
            default:
                throw new InvalidOperationException($"Unsupported COM TYPEDESC kind '{descriptor.Kind}' for '{typeText}'.");
        }
    }

    private static string MapScalar(string vartype) => vartype.ToUpperInvariant() switch
    {
        "VT_I1" => "sbyte",
        "VT_UI1" => "byte",
        "VT_I2" => "short",
        "VT_UI2" => "ushort",
        "VT_I4" or "VT_INT" or "VT_ERROR" or "VT_HRESULT" => "int",
        "VT_UI4" or "VT_UINT" => "uint",
        "VT_I8" or "VT_CY" => "long",
        "VT_UI8" => "ulong",
        "VT_R4" => "float",
        "VT_R8" or "VT_DATE" => "double",
        "VT_BOOL" => "short",
        "VT_DECIMAL" => "decimal",
        "VT_VARIANT" => "ComVariant",
        "VT_BSTR" or "VT_UNKNOWN" or "VT_DISPATCH" or "VT_LPSTR" or "VT_LPWSTR" or "VT_SAFEARRAY" or "VT_VOID" or "VT_EMPTY" or "VT_NULL" => "IntPtr",
        _ => throw new InvalidOperationException($"Unsupported COM scalar VARTYPE '{vartype}'.")
    };

    private static ApiParameterDirection ReadDirection(string flags)
    {
        var input = HasFlag(flags, "FIN");
        var output = HasFlag(flags, "FOUT");
        return input && output ? ApiParameterDirection.InOut : output ? ApiParameterDirection.Out :
            input ? ApiParameterDirection.In : ApiParameterDirection.Unspecified;
    }

    private static bool HasFlag(string flags, string name) => flags.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Any(item => item.Equals("PARAMFLAG_" + name, StringComparison.OrdinalIgnoreCase));

    private static int CountPointerDepth(string type)
    {
        var trimmed = type.TrimEnd();
        var count = 0;
        for (var i = trimmed.Length - 1; i >= 0 && trimmed[i] == '*'; i--) count++;
        return count;
    }

    private static bool IsVtableFunction(ComFunctionEvidence function) =>
        function.FunctionKind is "FUNC_VIRTUAL" or "FUNC_PUREVIRTUAL";

    private static bool IsError(DiscoveryDiagnostic diagnostic) =>
        diagnostic.Severity.Equals("Error", StringComparison.OrdinalIgnoreCase);

    private static void EmitFactory(StringBuilder builder, ApiManifest manifest, ComTypeLibraryEvidence evidence,
        IReadOnlySet<string> generatedInterfaceNames)
    {
        var coclasses = manifest.Coclasses
            .Where(item => ComXidlTargetPolicy.Classify(item) == ComXidlTargetApplicability.Applicable)
            .Where(item => Guid.TryParse(item.Uuid, out _))
            .OrderBy(item => item.Name, StringComparer.Ordinal).ToArray();
        builder.AppendLine("/// <summary>Creates the registered VirtualBox COM coclasses.</summary>");
        builder.AppendLine("public static class VirtualBoxComFactory");
        builder.AppendLine("{");
        builder.AppendLine("    private static T Create<T>(Guid classId) where T : class");
        builder.AppendLine("    {");
        builder.AppendLine("        var comType = Type.GetTypeFromCLSID(classId, true) ?? throw new InvalidOperationException($\"COM class '{classId}' is not registered.\");");
        builder.AppendLine("        var instance = Activator.CreateInstance(comType) ?? throw new InvalidOperationException($\"COM class '{classId}' could not be activated.\");");
        builder.AppendLine("        return (T)instance;");
        builder.AppendLine("    }");
        foreach (var coclass in coclasses)
        {
            var defaultInterface = coclass.Interfaces.SingleOrDefault(item => item.IsDefault)?.Name;
            if (defaultInterface is not null && !generatedInterfaceNames.Contains(defaultInterface))
                throw new InvalidOperationException($"Coclass '{coclass.Name}' has a default interface '{defaultInterface}' that was not generated.");
            var returnType = defaultInterface is null ? "object" : EscapeIdentifier(defaultInterface);
            builder.AppendLine($"    public static {returnType} Create{EscapeIdentifier(coclass.Name)}() => Create<{returnType}>(new Guid(\"{Guid.Parse(coclass.Uuid!):D}\"));");
        }
        builder.AppendLine("    public static void Release(object? instance)");
        builder.AppendLine("    {");
        builder.AppendLine("        if (instance is not null && Marshal.IsComObject(instance)) Marshal.ReleaseComObject(instance);");
        builder.AppendLine("    }");
        builder.AppendLine("}");
        builder.AppendLine();
    }

    private static string EnumLiteral(string value)
    {
        var text = value.Trim();
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            var digits = text[2..];
            if (!uint.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
                throw new InvalidOperationException($"Enum literal '{value}' is not a supported 32-bit hexadecimal value.");
            return $"unchecked((int)0x{digits}u)";
        }
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var signed))
            return signed.ToString(CultureInfo.InvariantCulture);
        if (uint.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unsigned))
            return $"unchecked((int)0x{unsigned:X8}u)";
        throw new InvalidOperationException($"Enum literal '{value}' is not a supported 32-bit integer.");
    }

    private static string ValidateNamespace(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("A generated C# namespace is required.", nameof(value));
        var segments = value.Split('.');
        if (segments.Any(segment => !IsIdentifier(segment.TrimStart('@'))))
            throw new ArgumentException($"'{value}' is not a valid C# namespace.", nameof(value));
        return string.Join('.', segments.Select(segment => EscapeIdentifier(segment.TrimStart('@'))));
    }

    private static bool IsIdentifier(string value)
    {
        if (string.IsNullOrEmpty(value) || !(char.IsLetter(value[0]) || value[0] == '_')) return false;
        return value.Skip(1).All(character => char.IsLetterOrDigit(character) || character == '_');
    }

    private static string EscapeIdentifier(string value)
    {
        if (!IsIdentifier(value)) throw new InvalidOperationException($"'{value}' is not a valid C# identifier.");
        return CSharpKeywords.Contains(value) ? "@" + value : value;
    }

    private static string EscapeString(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\r", "\\r", StringComparison.Ordinal)
        .Replace("\n", "\\n", StringComparison.Ordinal);

    private static string EscapeXml(string value) => value.Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
}
