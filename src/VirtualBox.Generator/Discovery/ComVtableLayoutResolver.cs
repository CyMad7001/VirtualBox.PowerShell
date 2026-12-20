namespace VirtualBox.Generator.Discovery;

/// <summary>Normalized evidence read from a VirtualBox.ComInspector inventory.</summary>
public sealed record ComTypeLibraryEvidence(
    string SchemaVersion,
    ComLibraryEvidence Library,
    IReadOnlyList<ComTypeEvidence> Types);

public sealed record ComLibraryEvidence(Guid Guid, ushort MajorVersion, ushort MinorVersion, int Lcid, string SystemKind);

public sealed record ComTypeEvidence(
    string Name,
    Guid Guid,
    string TypeKind,
    string TypeFlags,
    IReadOnlyList<ComImplementedInterfaceEvidence> ImplementedInterfaces,
    IReadOnlyList<ComFunctionEvidence> Functions,
    bool IsDualInterface = false,
    ComVtableInterfaceEvidence? VtableInterface = null,
    int? InstanceSizeBytes = null,
    int? AlignmentBytes = null,
    IReadOnlyList<ComVariableEvidence>? Variables = null);

public sealed record ComVtableInterfaceEvidence(
    string Name,
    Guid Guid,
    string TypeKind,
    string TypeFlags,
    IReadOnlyList<ComImplementedInterfaceEvidence> ImplementedInterfaces,
    IReadOnlyList<ComFunctionEvidence> Functions);

public sealed record ComImplementedInterfaceEvidence(string Name, Guid Guid, string TypeKind, string Flags);

public sealed record ComFunctionEvidence(
    string Name,
    int MemberId,
    string FunctionKind,
    int? VtableOffsetBytes,
    int? VtableSlot,
    string InvocationKind = "INVOKE_FUNC",
    string? CallingConvention = null,
    string? ReturnType = null,
    string? Flags = null,
    IReadOnlyList<ComFunctionParameterEvidence>? Parameters = null,
    int? OptionalParameterCount = null,
    IReadOnlyList<int>? StatusCodes = null,
    ComTypeDescriptorEvidence? TypeDescriptor = null);

/// <summary>Raw ELEMDESC parameter data retained from FUNCDESC.</summary>
public sealed record ComFunctionParameterEvidence(string Name, string Type, string Flags, ComTypeDescriptorEvidence? TypeDescriptor = null);

public sealed record ComVariableEvidence(string Name, int MemberId, string VariableKind, string Type,
    string Flags, ComTypeDescriptorEvidence? TypeDescriptor = null, int? FieldOffsetBytes = null, string? ConstantValue = null);

public sealed record ComTypeDescriptorEvidence(string Kind, string VarType, string? ReferencedTypeName = null,
    Guid? ReferencedTypeGuid = null, string? ReferencedTypeKind = null, ComTypeDescriptorEvidence? ElementType = null,
    IReadOnlyList<ComArrayDimensionEvidence>? Dimensions = null, ComTypeDescriptorEvidence? AliasTarget = null);

public sealed record ComArrayDimensionEvidence(uint ElementCount, int LowerBound);

public sealed record ComVtableSlot(
    int Slot,
    string Name,
    int? MemberId,
    Guid DeclaringInterfaceId,
    string DeclaringInterfaceName,
    bool IsInherited,
    bool IsRuntimeBaseMethod);

public sealed record ComResolvedInterfaceLayout(
    string Name,
    Guid InterfaceId,
    Guid? BaseInterfaceId,
    int? PointerSizeBytes,
    IReadOnlyList<ComVtableSlot> Slots,
    bool IsComplete,
    bool IsDispatchOnly,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics);

public sealed record ComVtableLayoutResolution(
    string SchemaVersion,
    Guid TypeLibraryId,
    IReadOnlyList<ComResolvedInterfaceLayout> Interfaces,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics);

/// <summary>
/// Resolves COM interface layouts using IIDs and FUNCDESC offsets supplied by the type library.
/// It never assigns a slot from method ordering or from an XIDL declaration.
/// </summary>
public static class ComVtableLayoutResolver
{
    public static readonly Guid IUnknownId = new("00000000-0000-0000-C000-000000000046");
    public static readonly Guid IDispatchId = new("00020400-0000-0000-C000-000000000046");
    public static readonly Guid IErrorInfoId = new("1CF2B120-547D-101B-8E65-08002B2BD119");

    public static ComVtableLayoutResolution Resolve(ComTypeLibraryEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(evidence.Library);
        ArgumentNullException.ThrowIfNull(evidence.Types);

        var diagnostics = new List<DiscoveryDiagnostic>();
        var byId = new Dictionary<Guid, ComTypeEvidence>();
        var duplicateIds = new HashSet<Guid>();
        var topLevelInterfaceIds = evidence.Types.Where(type => IsKind(type, "TKIND_INTERFACE"))
            .Select(type => type.Guid).ToHashSet();

        foreach (var type in evidence.Types.Where(type => type.IsDualInterface && type.VtableInterface is not null))
        {
            var dualView = type.VtableInterface!;
            if (dualView.Guid != type.Guid)
            {
                diagnostics.Add(new("COM409", "Error", $"Dual interface '{type.Name}' and its vtable view have different IIDs.", type.Name));
                continue;
            }
            if (!topLevelInterfaceIds.Contains(dualView.Guid))
                byId.TryAdd(dualView.Guid, new ComTypeEvidence(dualView.Name, dualView.Guid, dualView.TypeKind,
                    dualView.TypeFlags, dualView.ImplementedInterfaces, dualView.Functions));
        }

        foreach (var type in evidence.Types)
        {
            if (!IsKind(type, "TKIND_INTERFACE") && !IsKind(type, "TKIND_DISPATCH")) continue;
            if (type.IsDualInterface && IsKind(type, "TKIND_DISPATCH")) continue;
            if (type.Guid == Guid.Empty)
            {
                diagnostics.Add(new("COM401", "Error", $"Type '{type.Name}' has an empty GUID.", type.Name));
                continue;
            }
            if (!byId.TryAdd(type.Guid, type))
            {
                duplicateIds.Add(type.Guid);
                diagnostics.Add(new("COM402", "Error", $"Duplicate type-library GUID '{type.Guid}' is assigned to more than one type.", type.Name));
            }
        }

        var pointerSize = evidence.Library.SystemKind switch
        {
            "SYS_WIN16" => 2,
            "SYS_WIN32" => 4,
            "SYS_WIN64" => 8,
            _ => (int?)null
        };
        var resolved = new Dictionary<Guid, ComResolvedInterfaceLayout>();
        var visiting = new List<Guid>();

        ComResolvedInterfaceLayout Visit(ComTypeEvidence type)
        {
            if (resolved.TryGetValue(type.Guid, out var cached)) return cached;
            var cycleIndex = visiting.IndexOf(type.Guid);
            if (cycleIndex >= 0)
            {
                var cycle = visiting.Skip(cycleIndex).Append(type.Guid).Select(id => byId.TryGetValue(id, out var item) ? item.Name : id.ToString());
                var diagnostic = new DiscoveryDiagnostic("COM403", "Error", $"COM interface inheritance cycle detected: {string.Join(" -> ", cycle)}.", type.Name);
                diagnostics.Add(diagnostic);
                return new(type.Name, type.Guid, null, pointerSize, Array.Empty<ComVtableSlot>(), false, false, [diagnostic]);
            }

            if (IsKind(type, "TKIND_DISPATCH"))
            {
                if (type.IsDualInterface && type.VtableInterface is not null && type.VtableInterface.Guid == type.Guid &&
                    byId.TryGetValue(type.Guid, out var vtableType) && IsKind(vtableType, "TKIND_INTERFACE"))
                    return Visit(vtableType);

                var code = type.IsDualInterface ? "COM410" : "COM411";
                var message = type.IsDualInterface
                    ? $"Dual interface '{type.Name}' has no resolvable associated vtable interface."
                    : $"Dispatch-only interface '{type.Name}' has no vtable layout.";
                var diagnostic = new DiscoveryDiagnostic(code, type.IsDualInterface ? "Error" : "Info", message, type.Name);
                if (type.IsDualInterface) diagnostics.Add(diagnostic);
                var dispatch = new ComResolvedInterfaceLayout(type.Name, type.Guid, FindBaseId(type), pointerSize,
                    Array.Empty<ComVtableSlot>(), !type.IsDualInterface, !type.IsDualInterface,
                    type.IsDualInterface ? [diagnostic] : Array.Empty<DiscoveryDiagnostic>());
                resolved[type.Guid] = dispatch;
                return dispatch;
            }
            if (!IsKind(type, "TKIND_INTERFACE"))
                return new(type.Name, type.Guid, null, pointerSize, Array.Empty<ComVtableSlot>(), false, false, Array.Empty<DiscoveryDiagnostic>());

            visiting.Add(type.Guid);
            var localDiagnostics = new List<DiscoveryDiagnostic>();
            var baseReferences = type.ImplementedInterfaces
                .Where(item => IsKind(item, "TKIND_INTERFACE") || IsKind(item, "TKIND_DISPATCH"))
                .ToArray();
            var baseReference = baseReferences.FirstOrDefault(item => item.Guid == IUnknownId || item.Guid == IDispatchId)
                ?? baseReferences.FirstOrDefault(item => byId.ContainsKey(item.Guid))
                ?? baseReferences.FirstOrDefault();
            var inheritedSlots = new List<ComVtableSlot>();
            Guid? baseId = baseReference?.Guid ?? IUnknownId;
            bool complete = pointerSize.HasValue && !duplicateIds.Contains(type.Guid);

            if (baseReferences.Length > 1)
            {
                Add("COM404", "Error", $"Interface '{type.Name}' declares {baseReferences.Length} base-interface references; COM single inheritance cannot be resolved unambiguously.");
                complete = false;
            }

            if (baseReference is null)
            {
                inheritedSlots.AddRange(RuntimeBaseSlots(IUnknownId, "IUnknown"));
            }
            else if (baseReference.Guid == IUnknownId)
            {
                inheritedSlots.AddRange(RuntimeBaseSlots(IUnknownId, "IUnknown"));
            }
            else if (baseReference.Guid == IDispatchId)
            {
                inheritedSlots.AddRange(RuntimeBaseSlots(IDispatchId, "IDispatch"));
            }
            else if (baseReference.Guid == IErrorInfoId)
            {
                inheritedSlots.AddRange(RuntimeBaseSlots(IErrorInfoId, "IErrorInfo"));
            }
            else if (byId.TryGetValue(baseReference.Guid, out var baseType))
            {
                var baseLayout = Visit(baseType);
                inheritedSlots.AddRange(baseLayout.Slots.Select(slot => slot with { IsInherited = true }));
                if (!baseLayout.IsComplete || baseLayout.IsDispatchOnly) complete = false;
                foreach (var item in baseLayout.Diagnostics) localDiagnostics.Add(item);
            }
            else
            {
                Add("COM405", "Error", $"Base interface '{baseReference.Name}' ({baseReference.Guid}) for '{type.Name}' is not present in the inventory.");
                complete = false;
            }

            var slots = inheritedSlots.ToDictionary(slot => slot.Slot);
            foreach (var function in type.Functions)
            {
                if (function.FunctionKind is not ("FUNC_VIRTUAL" or "FUNC_PUREVIRTUAL")) continue;
                if (function.VtableSlot is not int slot)
                {
                    Add("COM406", "Error", $"Virtual function '{type.Name}.{function.Name}' has no validated vtable slot.");
                    complete = false;
                    continue;
                }
                if (function.VtableOffsetBytes is not int offset || pointerSize is not int width || offset < 0 || offset % width != 0 || offset / width != slot)
                {
                    Add("COM407", "Error", $"Virtual function '{type.Name}.{function.Name}' has an inconsistent or unverified vtable byte offset/slot.");
                    complete = false;
                    continue;
                }
                if (slots.ContainsKey(slot))
                {
                    Add("COM408", "Error", $"Vtable slot {slot} is already occupied while adding '{type.Name}.{function.Name}'.");
                    complete = false;
                    continue;
                }
                slots.Add(slot, new ComVtableSlot(slot, function.Name, function.MemberId, type.Guid, type.Name, false, false));
            }

            visiting.RemoveAt(visiting.Count - 1);
            var ordered = slots.Values.OrderBy(slot => slot.Slot).ToArray();
            var result = new ComResolvedInterfaceLayout(type.Name, type.Guid, baseId, pointerSize, ordered,
                complete && localDiagnostics.All(item => item.Severity != "Error"), false, localDiagnostics.ToArray());
            resolved[type.Guid] = result;
            return result;

            void Add(string code, string severity, string message)
            {
                var item = new DiscoveryDiagnostic(code, severity, message, type.Name);
                localDiagnostics.Add(item);
                diagnostics.Add(item);
            }
        }

        foreach (var type in evidence.Types.OrderBy(item => item.Name, StringComparer.Ordinal))
            if (type.Guid != Guid.Empty && (IsKind(type, "TKIND_INTERFACE") || IsKind(type, "TKIND_DISPATCH")))
                Visit(type);

        var layouts = resolved.Values.OrderBy(item => item.Name, StringComparer.Ordinal).ToArray();
        return new(evidence.SchemaVersion, evidence.Library.Guid, layouts,
            diagnostics.OrderBy(item => item.Code, StringComparer.Ordinal).ThenBy(item => item.Location, StringComparer.Ordinal).ToArray());
    }

    private static Guid? FindBaseId(ComTypeEvidence type) => type.ImplementedInterfaces
        .FirstOrDefault(item => IsKind(item, "TKIND_INTERFACE") || IsKind(item, "TKIND_DISPATCH"))?.Guid;

    private static bool IsKind(ComTypeEvidence type, string kind) => type.TypeKind.Equals(kind, StringComparison.OrdinalIgnoreCase);
    private static bool IsKind(ComImplementedInterfaceEvidence type, string kind) => type.TypeKind.Equals(kind, StringComparison.OrdinalIgnoreCase);

    private static IReadOnlyList<ComVtableSlot> RuntimeBaseSlots(Guid id, string name)
    {
        var methods = id == IDispatchId
            ? new[] { "QueryInterface", "AddRef", "Release", "GetTypeInfoCount", "GetTypeInfo", "GetIDsOfNames", "Invoke" }
            : id == IErrorInfoId
                ? new[] { "QueryInterface", "AddRef", "Release", "GetGUID", "GetSource", "GetDescription", "GetHelpFile", "GetHelpContext" }
                : new[] { "QueryInterface", "AddRef", "Release" };
        return methods.Select((method, slot) => new ComVtableSlot(slot, method, null, id, name, true, true)).ToArray();
    }
}
