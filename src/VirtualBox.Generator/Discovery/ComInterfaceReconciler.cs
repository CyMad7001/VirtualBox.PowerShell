namespace VirtualBox.Generator.Discovery;

public sealed record ComInterfaceReconciliation(
    bool IsCompatible,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics);

/// <summary>Checks XIDL interface identity and inheritance against type-library evidence.</summary>
public static class ComInterfaceReconciler
{
    public static ComInterfaceReconciliation Reconcile(ApiManifest xidl, ComTypeLibraryEvidence com)
    {
        ArgumentNullException.ThrowIfNull(xidl);
        ArgumentNullException.ThrowIfNull(com);

        var diagnostics = new List<DiscoveryDiagnostic>();
        var comInterfaces = new List<ApiInterface>();
        foreach (var candidate in xidl.Interfaces)
        {
            var applicability = ComXidlTargetPolicy.Classify(candidate.Metadata);
            if (applicability == ComXidlTargetApplicability.Applicable)
                comInterfaces.Add(candidate);
            else if (applicability == ComXidlTargetApplicability.Unknown)
                diagnostics.Add(new DiscoveryDiagnostic("COM954", "Error",
                    $"XIDL interface '{candidate.Name}' uses an unsupported conditional target and cannot be reconciled to Windows COM.", candidate.Name));
        }
        var xidlByName = comInterfaces.GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var comById = com.Types.Where(item => item.Guid != Guid.Empty)
            .GroupBy(item => item.Guid).ToDictionary(group => group.Key, group => group.ToArray());

        foreach (var item in comInterfaces.OrderBy(item => item.Name, StringComparer.Ordinal))
        {
            if (!Guid.TryParse(item.Uuid, out var interfaceId) || interfaceId == Guid.Empty)
            {
                Add("COM501", "Error", $"XIDL interface '{item.Name}' does not declare a valid UUID.", item.Name);
                continue;
            }

            if (!comById.TryGetValue(interfaceId, out var matches))
            {
                Add("COM502", "Error", $"XIDL interface '{item.Name}' ({interfaceId}) has no matching COM type-library IID.", item.Name);
                continue;
            }
            if (matches.Length != 1)
            {
                Add("COM503", "Error", $"COM IID '{interfaceId}' is assigned to {matches.Length} type-library entries.", item.Name);
                continue;
            }

            var comType = matches[0];
            var isInterface = comType.TypeKind.Equals("TKIND_INTERFACE", StringComparison.OrdinalIgnoreCase) ||
                (comType.TypeKind.Equals("TKIND_DISPATCH", StringComparison.OrdinalIgnoreCase) && comType.IsDualInterface);
            if (!isInterface)
            {
                Add("COM504", "Error", $"XIDL interface '{item.Name}' maps to non-vtable COM type '{comType.Name}' ({comType.TypeKind}).", item.Name);
                continue;
            }
            if (!comType.Name.Equals(item.Name, StringComparison.OrdinalIgnoreCase))
                Add("COM505", "Warning", $"XIDL interface '{item.Name}' maps by IID to COM type '{comType.Name}'. Names differ, but the IID remains authoritative.", item.Name);

            IReadOnlyList<ComImplementedInterfaceEvidence> actualBases;
            if (comType.IsDualInterface)
            {
                if (comType.VtableInterface is null)
                {
                    Add("COM506", "Error", $"Dual COM interface '{comType.Name}' has no captured vtable view.", item.Name);
                    continue;
                }
                if (comType.VtableInterface.Guid != comType.Guid)
                {
                    Add("COM507", "Error", $"Dual COM interface '{comType.Name}' and its vtable view have different IIDs.", item.Name);
                    continue;
                }
                actualBases = comType.VtableInterface.ImplementedInterfaces;
            }
            else
            {
                actualBases = comType.ImplementedInterfaces;
            }

            var expectedBaseId = ResolveExpectedBase(item, xidlByName, diagnostics);
            if (expectedBaseId is Guid expected)
            {
                var actualIds = actualBases.Select(baseItem => baseItem.Guid).ToHashSet();
                if (actualIds.Count == 0 && expected == ComVtableLayoutResolver.IUnknownId)
                    actualIds.Add(ComVtableLayoutResolver.IUnknownId); // COM's implicit IUnknown root.
                if (comType.IsDualInterface && expected == ComVtableLayoutResolver.IUnknownId && actualIds.Contains(ComVtableLayoutResolver.IDispatchId))
                    actualIds.Add(ComVtableLayoutResolver.IUnknownId); // A dual interface exposes IDispatch over the IUnknown COM root.
                if (string.Equals(item.Extends, "$errorinfo", StringComparison.OrdinalIgnoreCase) && expected == ComVtableLayoutResolver.IErrorInfoId &&
                    (actualIds.Count == 0 || (comType.IsDualInterface && actualIds.Contains(ComVtableLayoutResolver.IDispatchId))))
                    actualIds.Add(ComVtableLayoutResolver.IErrorInfoId); // IErrorInfo is a system interface, not always emitted in the local typelib.
                if (!actualIds.Contains(expected))
                    Add("COM508", "Error", $"XIDL interface '{item.Name}' extends IID '{expected}', but the COM type library does not reference that base IID.", item.Name);
            }
            else if (string.IsNullOrWhiteSpace(item.Extends))
            {
                var nonImplicitBases = actualBases.Where(baseItem => baseItem.Guid != ComVtableLayoutResolver.IUnknownId).ToArray();
                if (nonImplicitBases.Length > 0)
                    Add("COM509", "Error", $"COM interface '{comType.Name}' declares base interface '{nonImplicitBases[0].Name}', but XIDL '{item.Name}' has no extends declaration.", item.Name);
            }
        }

        return new ComInterfaceReconciliation(
            !DiscoveryDiagnosticPolicy.HasBlocking(diagnostics),
            diagnostics.OrderBy(item => item.Code, StringComparer.Ordinal)
                .ThenBy(item => item.Location, StringComparer.Ordinal).ToArray());

        void Add(string code, string severity, string message, string location) =>
            diagnostics.Add(new DiscoveryDiagnostic(code, severity, message, location));
    }

    private static Guid? ResolveExpectedBase(
        ApiInterface item,
        IReadOnlyDictionary<string, ApiInterface> xidlByName,
        ICollection<DiscoveryDiagnostic> diagnostics)
    {
        if (string.IsNullOrWhiteSpace(item.Extends)) return null;
        if (item.Extends.Equals("IUnknown", StringComparison.OrdinalIgnoreCase) ||
            item.Extends.Equals("$unknown", StringComparison.OrdinalIgnoreCase))
            return ComVtableLayoutResolver.IUnknownId;
        if (item.Extends.Equals("IDispatch", StringComparison.OrdinalIgnoreCase))
            return ComVtableLayoutResolver.IDispatchId;
        if (string.Equals(item.Extends, "$errorinfo", StringComparison.OrdinalIgnoreCase))
            return ComVtableLayoutResolver.IErrorInfoId;
        if (!xidlByName.TryGetValue(item.Extends, out var baseInterface))
        {
            diagnostics.Add(new("COM510", "Error", $"XIDL base interface '{item.Extends}' for '{item.Name}' is not declared in the manifest.", item.Name));
            return null;
        }
        if (!Guid.TryParse(baseInterface.Uuid, out var baseId) || baseId == Guid.Empty)
        {
            diagnostics.Add(new("COM511", "Error", $"XIDL base interface '{item.Extends}' has no valid UUID.", item.Name));
            return null;
        }
        return baseId;
    }
}
