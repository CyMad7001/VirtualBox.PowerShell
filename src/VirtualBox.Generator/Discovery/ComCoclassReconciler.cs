namespace VirtualBox.Generator.Discovery;

public sealed record ComCoclassInterfaceMatch(
    string Name,
    Guid? InterfaceId,
    bool ExpectedDefault,
    bool? ActualDefault,
    bool IsMatched);

public sealed record ComCoclassMatch(
    string Name,
    Guid? ClassId,
    bool IsMatched,
    IReadOnlyList<ComCoclassInterfaceMatch> Interfaces);

public sealed record ComCoclassReconciliation(
    bool IsCompatible,
    bool IsLibraryCompatible,
    int MatchedCoclasses,
    IReadOnlyList<ComCoclassMatch> Coclasses,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics);

/// <summary>Reconciles XIDL LIBID/CLSID/default-interface declarations with actual type-library coclass evidence.</summary>
public static class ComCoclassReconciler
{
    public static ComCoclassReconciliation Reconcile(ApiManifest xidl, ComTypeLibraryEvidence com)
    {
        ArgumentNullException.ThrowIfNull(xidl);
        ArgumentNullException.ThrowIfNull(com);

        var diagnostics = new List<DiscoveryDiagnostic>();
        var libraryCompatible = true;
        var expectedLibraryId = Guid.Empty;

        if (xidl.Library is null)
        {
            libraryCompatible = false;
            Add("COM930", "Error", "XIDL manifest does not contain a type-library declaration.", null);
        }
        else
        {
            if (!Guid.TryParse(xidl.Library.Uuid, out expectedLibraryId) || expectedLibraryId == Guid.Empty)
            {
                libraryCompatible = false;
                Add("COM931", "Error", "XIDL type-library declaration does not contain a valid LIBID.", xidl.Library.Name);
            }
            else if (expectedLibraryId != com.Library.Guid)
            {
                libraryCompatible = false;
                Add("COM932", "Error", $"XIDL LIBID '{expectedLibraryId}' does not match COM type-library LIBID '{com.Library.Guid}'.", xidl.Library.Name);
            }

            if (!Version.TryParse(xidl.Library.Version, out var version) || version.Major < 0 || version.Minor < 0)
            {
                libraryCompatible = false;
                Add("COM933", "Error", "XIDL type-library version is missing or malformed.", xidl.Library.Name);
            }
            else if (version.Major != com.Library.MajorVersion || version.Minor != com.Library.MinorVersion)
            {
                libraryCompatible = false;
                Add("COM934", "Error", $"XIDL type-library version '{version.Major}.{version.Minor}' does not match COM version '{com.Library.MajorVersion}.{com.Library.MinorVersion}'.", xidl.Library.Name);
            }
        }

        var comInterfaces = new List<ApiInterface>();
        foreach (var candidate in xidl.Interfaces)
        {
            var applicability = ComXidlTargetPolicy.Classify(candidate.Metadata);
            if (applicability == ComXidlTargetApplicability.Applicable)
                comInterfaces.Add(candidate);
            else if (applicability == ComXidlTargetApplicability.Unknown)
                Add("COM954", "Error", $"XIDL interface '{candidate.Name}' uses an unsupported conditional target and cannot be reconciled to Windows COM.", candidate.Name);
        }
        var interfacesByName = comInterfaces
            .GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var applicableCoclasses = new List<ApiCoclass>();
        foreach (var candidate in xidl.Coclasses)
        {
            var applicability = ComXidlTargetPolicy.Classify(candidate.Metadata);
            if (applicability == ComXidlTargetApplicability.Applicable)
                applicableCoclasses.Add(candidate);
            else if (applicability == ComXidlTargetApplicability.Unknown)
                Add("COM954", "Error", $"XIDL coclass '{candidate.Name}' uses an unsupported conditional target and cannot be reconciled to Windows COM.", candidate.Name);
        }
        var coclassesById = com.Types
            .Where(item => item.Guid != Guid.Empty)
            .GroupBy(item => item.Guid)
            .ToDictionary(group => group.Key, group => group.ToArray());
        var matches = new List<ComCoclassMatch>();
        var matchedCoclasses = 0;

        foreach (var coclass in applicableCoclasses.OrderBy(item => item.Name, StringComparer.Ordinal))
        {
            if (!Guid.TryParse(coclass.Uuid, out var classId) || classId == Guid.Empty)
            {
                Add("COM940", "Error", $"XIDL coclass '{coclass.Name}' does not declare a valid CLSID.", coclass.Name);
                matches.Add(new ComCoclassMatch(coclass.Name, null, false, Array.Empty<ComCoclassInterfaceMatch>()));
                continue;
            }

            if (!coclassesById.TryGetValue(classId, out var classTypes))
            {
                Add("COM941", "Error", $"XIDL coclass '{coclass.Name}' ({classId}) has no matching COM CLSID.", coclass.Name);
                matches.Add(new ComCoclassMatch(coclass.Name, classId, false, Array.Empty<ComCoclassInterfaceMatch>()));
                continue;
            }
            if (classTypes.Length != 1)
            {
                Add("COM942", "Error", $"COM CLSID '{classId}' is assigned to {classTypes.Length} type-library entries.", coclass.Name);
                matches.Add(new ComCoclassMatch(coclass.Name, classId, false, Array.Empty<ComCoclassInterfaceMatch>()));
                continue;
            }

            var comClass = classTypes[0];
            if (!IsCoclassKind(comClass.TypeKind))
            {
                Add("COM943", "Error", $"XIDL coclass '{coclass.Name}' maps to COM type '{comClass.Name}' with non-coclass kind '{comClass.TypeKind}'.", coclass.Name);
                matches.Add(new ComCoclassMatch(coclass.Name, classId, false, Array.Empty<ComCoclassInterfaceMatch>()));
                continue;
            }
            if (!comClass.Name.Equals(coclass.Name, StringComparison.OrdinalIgnoreCase))
                Add("COM944", "Warning", $"XIDL coclass '{coclass.Name}' maps by CLSID to COM coclass '{comClass.Name}'. CLSID remains authoritative.", coclass.Name);

            var hasInterfaceBindings = coclass.Interfaces.Count > 0;
            var hasSingleDefault = coclass.Interfaces.Count(item => item.IsDefault) == 1;
            if (!hasInterfaceBindings)
                Add("COM945", "Error", $"XIDL coclass '{coclass.Name}' declares no interface bindings.", coclass.Name);
            if (!hasSingleDefault)
                Add("COM946", "Error", $"XIDL coclass '{coclass.Name}' must declare exactly one default interface binding.", coclass.Name);

            var actualBindings = comClass.ImplementedInterfaces ?? Array.Empty<ComImplementedInterfaceEvidence>();
            var expectedInterfaceIds = new HashSet<Guid>();
            var interfaceMatches = new List<ComCoclassInterfaceMatch>();
            var coclassMatched = hasInterfaceBindings && hasSingleDefault;

            foreach (var binding in coclass.Interfaces)
            {
                if (!interfacesByName.TryGetValue(binding.Name, out var xidlInterface))
                {
                    coclassMatched = false;
                    Add("COM947", "Error", $"XIDL coclass '{coclass.Name}' references undeclared interface '{binding.Name}'.", coclass.Name);
                    interfaceMatches.Add(new ComCoclassInterfaceMatch(binding.Name, null, binding.IsDefault, null, false));
                    continue;
                }
                if (!Guid.TryParse(xidlInterface.Uuid, out var interfaceId) || interfaceId == Guid.Empty)
                {
                    coclassMatched = false;
                    Add("COM948", "Error", $"XIDL interface '{binding.Name}' has no valid IID for coclass '{coclass.Name}'.", coclass.Name);
                    interfaceMatches.Add(new ComCoclassInterfaceMatch(binding.Name, null, binding.IsDefault, null, false));
                    continue;
                }

                expectedInterfaceIds.Add(interfaceId);
                var actual = actualBindings.Where(item => item.Guid == interfaceId).ToArray();
                if (actual.Length == 0)
                {
                    coclassMatched = false;
                    Add("COM949", "Error", $"COM coclass '{comClass.Name}' does not implement XIDL interface '{binding.Name}' ({interfaceId}).", coclass.Name);
                    interfaceMatches.Add(new ComCoclassInterfaceMatch(binding.Name, interfaceId, binding.IsDefault, null, false));
                    continue;
                }
                if (actual.Length != 1)
                {
                    coclassMatched = false;
                    Add("COM950", "Error", $"COM coclass '{comClass.Name}' exposes IID '{interfaceId}' {actual.Length} times.", coclass.Name);
                    interfaceMatches.Add(new ComCoclassInterfaceMatch(binding.Name, interfaceId, binding.IsDefault, null, false));
                    continue;
                }

                var actualDefault = HasDefaultFlag(actual[0].Flags);
                var isMatched = actualDefault == binding.IsDefault;
                if (!isMatched)
                {
                    coclassMatched = false;
                    Add("COM951", "Error", $"Default-interface flag mismatch for '{binding.Name}' on coclass '{coclass.Name}': XIDL={binding.IsDefault}, COM={actualDefault}.", coclass.Name);
                }
                interfaceMatches.Add(new ComCoclassInterfaceMatch(binding.Name, interfaceId, binding.IsDefault, actualDefault, isMatched));
            }

            foreach (var extra in actualBindings.Where(item => !expectedInterfaceIds.Contains(item.Guid)))
                Add("COM952", "Warning", $"COM coclass '{comClass.Name}' also implements interface '{extra.Name}' ({extra.Guid}) not declared in the XIDL coclass binding list.", coclass.Name);

            matches.Add(new ComCoclassMatch(coclass.Name, classId, coclassMatched, interfaceMatches));
            if (coclassMatched) matchedCoclasses++;
        }

        if (applicableCoclasses.Count == 0)
            Add("COM953", "Error", "XIDL manifest contains no COM/MIDL coclass activation declarations.", null);

        var orderedDiagnostics = diagnostics.OrderBy(item => item.Code, StringComparer.Ordinal)
            .ThenBy(item => item.Location, StringComparer.Ordinal).ToArray();
        return new ComCoclassReconciliation(
            !DiscoveryDiagnosticPolicy.HasBlocking(orderedDiagnostics),
            libraryCompatible,
            matchedCoclasses,
            matches,
            orderedDiagnostics);

        void Add(string code, string severity, string message, string? location) =>
            diagnostics.Add(new DiscoveryDiagnostic(code, severity, message, location));
    }

    private static bool IsCoclassKind(string kind) =>
        kind.Equals("TKIND_COCLASS", StringComparison.OrdinalIgnoreCase) ||
        kind.Equals("COCLASS", StringComparison.OrdinalIgnoreCase);

    private static bool HasDefaultFlag(string flags) =>
        flags.Split(new[] { ',', ' ', '|'}, StringSplitOptions.RemoveEmptyEntries)
            .Any(flag => flag.Equals("IMPLTYPEFLAG_FDEFAULT", StringComparison.OrdinalIgnoreCase));
}
