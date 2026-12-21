namespace VirtualBox.Generator.Discovery;

public sealed record ComMethodMatch(
    string InterfaceName,
    string XidlMemberName,
    int? ComMemberId,
    int? VtableSlot,
    bool IsPropertyAccessor,
    bool IsCompatible,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics);

public sealed record ComMethodReconciliation(
    bool IsCompatible,
    IReadOnlyList<ComMethodMatch> Matches,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics);

/// <summary>Reconciles an XIDL method ABI with a single observed type-library FUNCDESC.</summary>
public static class ComMethodAbiReconciler
{
    public static ComMethodReconciliation Reconcile(ApiMethodAbi xidl, ComFunctionEvidence com)
    {
        ArgumentNullException.ThrowIfNull(xidl);
        ArgumentNullException.ThrowIfNull(com);
        var diagnostics = new List<DiscoveryDiagnostic>();
        void Add(string code, string severity, string message, string? location = null) =>
            diagnostics.Add(new(code, severity, message, location ?? xidl.Name));

        if (com.FunctionKind is not ("FUNC_VIRTUAL" or "FUNC_PUREVIRTUAL"))
            Add("COM601", "Error", $"COM member '{com.Name}' is not a virtual vtable function ({com.FunctionKind}).");
        if (!string.Equals(com.InvocationKind, "INVOKE_FUNC", StringComparison.OrdinalIgnoreCase))
            Add("COM602", "Error", $"XIDL method '{xidl.Name}' maps to COM invocation kind '{com.InvocationKind}', not INVOKE_FUNC.");
        if (!IsHResult(com.ReturnType))
            Add("COM603", "Error", $"COM method '{com.Name}' does not expose a verified HRESULT return type (observed '{com.ReturnType ?? "<missing>"}').");
        if (!string.Equals(com.CallingConvention, "CC_STDCALL", StringComparison.OrdinalIgnoreCase))
            Add("COM616", "Error", $"COM method '{com.Name}' does not use the expected Windows COM stdcall convention (observed '{com.CallingConvention ?? "<missing>"}').");

        var observed = com.Parameters ?? Array.Empty<ComFunctionParameterEvidence>();
        var retvalIndices = observed.Select((parameter, index) => (parameter, index))
            .Where(item => HasFlag(item.parameter.Flags, "FRETVAL")).Select(item => item.index).ToArray();
        if (retvalIndices.Length > 1)
            Add("COM604", "Error", $"COM method '{com.Name}' declares {retvalIndices.Length} [out, retval] parameters.");

        var expectsReturnValue = !IsVoid(xidl.ReturnType);
        if (expectsReturnValue && retvalIndices.Length != 1)
            Add("COM605", "Error", $"XIDL method '{xidl.Name}' returns '{xidl.ReturnType.OriginalName}' but COM exposes {retvalIndices.Length} retval parameters.");
        if (!expectsReturnValue && retvalIndices.Length != 0)
            Add("COM606", "Error", $"XIDL void method '{xidl.Name}' unexpectedly maps to a COM [out, retval] parameter.");

        var retvalIndex = retvalIndices.Length == 1 ? retvalIndices[0] : -1;
        if (retvalIndex >= 0)
        {
            var retval = observed[retvalIndex];
            var direction = ReadDirection(retval.Flags);
            if (direction != ApiParameterDirection.Out)
                Add("COM607", "Error", $"COM retval parameter '{retval.Name}' must be OUT-only.");
            var expectedRetvalPointerDepth = (xidl.ReturnParameter?.PointerDepth ?? 0) +
                IntrinsicPointerDepth(xidl.ReturnType, xidl.ReturnParameter?.IsSafeArray ?? false, isReturn: true) + 1;
            var actualRetvalPointerDepth = PointerDepth(retval.Type);
            if (actualRetvalPointerDepth != expectedRetvalPointerDepth)
                Add("COM608", "Error", $"COM retval parameter '{retval.Name}' pointer depth is {actualRetvalPointerDepth}; expected {expectedRetvalPointerDepth} from the XIDL return shape ('{retval.Type}').");
            var observedReturnType = RemovePointers(retval.Type, expectedRetvalPointerDepth);
            if (!TypesCompatible(xidl.ReturnType, observedReturnType, xidl.ReturnParameter?.IsSafeArray ?? false))
                Add("COM609", "Error", $"XIDL return type '{xidl.ReturnType.OriginalName}' does not match COM retval type '{retval.Type}'.");
        }

        var explicitParameters = observed.Select((parameter, index) => (parameter, index))
            .Where(item => item.index != retvalIndex).Select(item => item.parameter).ToArray();
        if (xidl.Parameters.Count != explicitParameters.Length)
            Add("COM610", "Error", $"Parameter count differs: XIDL has {xidl.Parameters.Count}, COM has {explicitParameters.Length} non-retval parameters.");

        for (var index = 0; index < Math.Min(xidl.Parameters.Count, explicitParameters.Length); index++)
        {
            var expected = xidl.Parameters[index];
            var actual = explicitParameters[index];
            var direction = ReadDirection(actual.Flags);
            if (expected.Direction != ApiParameterDirection.Unspecified && expected.Direction != direction)
                Add("COM611", "Error", $"Parameter {index} ('{expected.Name}') direction differs: XIDL {expected.Direction}, COM {direction}.", expected.Name);

            if (!TypesCompatible(expected.Type, actual.Type, expected.IsSafeArray))
                Add("COM612", "Error", $"Parameter {index} ('{expected.Name}') type differs: XIDL '{expected.Type.OriginalName}', COM '{actual.Type}'.", expected.Name);

            var expectedPointerDepth = expected.PointerDepth + IntrinsicPointerDepth(expected.Type, expected.IsSafeArray) +
                (expected.Direction is ApiParameterDirection.Out or ApiParameterDirection.InOut ? 1 : 0);
            var actualPointerDepth = PointerDepth(actual.Type);
            var bstrByReference = string.Equals(expected.Type.MarshalAs, "BStr", StringComparison.OrdinalIgnoreCase) &&
                actualPointerDepth == expectedPointerDepth + 1;
            if (expectedPointerDepth != actualPointerDepth && !bstrByReference)
                Add("COM613", "Error", $"Parameter '{expected.Name}' pointer depth differs after direction projection: XIDL expects {expectedPointerDepth}, COM exposes {actualPointerDepth}.", expected.Name);
            else if (bstrByReference)
                Add("COM615", "Info", $"BSTR parameter '{expected.Name}' is passed by reference; preserve the observed pointer depth {actualPointerDepth} in generated interop metadata.", expected.Name);

            var actualOptional = HasFlag(actual.Flags, "FOPT");
            if (expected.IsOptional != actualOptional)
                Add("COM614", "Error", $"Parameter '{expected.Name}' optionality differs: XIDL {expected.IsOptional}, COM {actualOptional}.", expected.Name);
        }

        var flaggedOptional = explicitParameters.Count(parameter => HasFlag(parameter.Flags, "FOPT"));
        if (com.OptionalParameterCount is int optionalCount && optionalCount >= 0 && optionalCount != flaggedOptional)
            Add("COM615", "Error", $"FUNCDESC optional parameter count is {optionalCount}, but {flaggedOptional} parameters carry PARAMFLAG_FOPT.");

        return new(diagnostics.All(item => item.Severity != "Error"), Array.Empty<ComMethodMatch>(), diagnostics);
    }

    internal static ApiParameterDirection ReadDirection(string flags)
    {
        var input = HasFlag(flags, "FIN");
        var output = HasFlag(flags, "FOUT");
        return (input, output) switch
        {
            (true, true) => ApiParameterDirection.InOut,
            (false, true) => ApiParameterDirection.Out,
            _ => ApiParameterDirection.In
        };
    }

    internal static bool HasFlag(string? flags, string flag) =>
        !string.IsNullOrWhiteSpace(flags) && flags.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Any(item => item.Equals("PARAMFLAG_" + flag, StringComparison.OrdinalIgnoreCase) ||
                         item.Equals(flag, StringComparison.OrdinalIgnoreCase));

    private static bool IsHResult(string? type) => type is not null &&
        (type.Equals("VT_HRESULT", StringComparison.OrdinalIgnoreCase) || type.Equals("HRESULT", StringComparison.OrdinalIgnoreCase));
    private static bool IsVoid(ResolvedApiType type) => type.OriginalName.Equals("void", StringComparison.OrdinalIgnoreCase) ||
        type.ClrType.Equals("void", StringComparison.OrdinalIgnoreCase);
    internal static int PointerDepth(string? type) => type?.Reverse().TakeWhile(character => character == '*').Count() ?? 0;
    internal static string RemovePointers(string type, int count)
    {
        var trimmed = type.TrimEnd();
        return count <= 0 || count > trimmed.Length ? trimmed : trimmed[..^count];
    }

    internal static bool TypesCompatible(ResolvedApiType expected, string observed, bool expectedSafeArray)
    {
        var unpointed = observed.TrimEnd().TrimEnd('*').TrimEnd();
        var safeArray = unpointed.StartsWith("SAFEARRAY<", StringComparison.OrdinalIgnoreCase);
        if (safeArray != expectedSafeArray) return false;
        var baseType = safeArray && unpointed.EndsWith('>') ? unpointed[10..^1].Trim().TrimEnd('*').TrimEnd() : unpointed;
        var clr = expected.ClrType.ToLowerInvariant();
        var vartype = baseType.ToUpperInvariant();
        var primitiveMatch = (clr, vartype) switch
        {
            ("void", "VT_VOID") => true,
            ("bool", "VT_I4") => true,
            ("byte", "VT_UI1") => true,
            ("sbyte", "VT_I1") => true,
            ("short", "VT_I2") => true,
            ("ushort", "VT_UI2") => true,
            ("int", "VT_I4" or "VT_INT" or "VT_HRESULT") => true,
            ("uint", "VT_UI4" or "VT_UINT") => true,
            ("long", "VT_I8") => true,
            ("ulong", "VT_UI8") => true,
            ("float", "VT_R4") => true,
            ("double", "VT_R8") => true,
            ("string", "VT_BSTR") => true,
            ("object", "VT_VARIANT") => true,
            _ => false
        };
        if (primitiveMatch) return true;
        if (expected.Kind == ApiTypeKind.Unknown && vartype is "VT_UNKNOWN" or "VT_DISPATCH" or "VT_VARIANT") return true;
        if (baseType.StartsWith("USERDEFINED:", StringComparison.OrdinalIgnoreCase))
        {
            var observedName = baseType[12..].TrimEnd('*').TrimEnd();
            return string.Equals(observedName, expected.TargetName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(observedName, expected.OriginalName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(observedName, expected.ClrType, StringComparison.OrdinalIgnoreCase);
        }
        return false;
    }

    internal static int IntrinsicPointerDepth(ResolvedApiType type, bool isSafeArray, bool isReturn = false)
    {
        // SAFEARRAY is a TYPEDESC constructor, not a textual pointer suffix. Its
        // outer indirection is already represented by the direction/retval layer.
        if (isSafeArray) return 0;
        if (isReturn)
            return type.Kind is ApiTypeKind.Interface or ApiTypeKind.Unknown ? 1 : 0;
        return type.Kind is ApiTypeKind.Interface or ApiTypeKind.Unknown ? 1 : 0;
    }
}

/// <summary>Matches XIDL methods and named attribute accessors to type-library functions.</summary>
public static class ComMethodReconciler
{
    public static ComMethodReconciliation Reconcile(ApiManifest xidl, ComTypeLibraryEvidence com)
    {
        ArgumentNullException.ThrowIfNull(xidl);
        ArgumentNullException.ThrowIfNull(com);
        var matches = new List<ComMethodMatch>();
        var diagnostics = new List<DiscoveryDiagnostic>();
        var types = com.Types.Where(type => type.Guid != Guid.Empty).GroupBy(type => type.Guid)
            .ToDictionary(group => group.Key, group => group.ToArray());

        foreach (var api in xidl.Interfaces)
        {
            var interfaceTarget = ComXidlTargetPolicy.Classify(api.Metadata);
            if (interfaceTarget == ComXidlTargetApplicability.Excluded) continue;
            if (interfaceTarget == ComXidlTargetApplicability.Unknown)
            {
                diagnostics.Add(new DiscoveryDiagnostic("COM954", "Error",
                    $"XIDL interface '{api.Name}' uses an unsupported conditional target and cannot be reconciled to Windows COM.", api.Name));
                continue;
            }
            if (!Guid.TryParse(api.Uuid, out var iid) || !types.TryGetValue(iid, out var candidates) || candidates.Length != 1)
                continue;
            var type = candidates[0];
            var functions = type.IsDualInterface ? type.VtableInterface?.Functions : type.Functions;
            if (functions is null) continue;

            foreach (var method in api.Methods)
            {
                var methodTarget = ComXidlTargetPolicy.Classify(method.Metadata);
                if (methodTarget == ComXidlTargetApplicability.Excluded) continue;
                if (methodTarget == ComXidlTargetApplicability.Unknown)
                {
                    diagnostics.Add(new DiscoveryDiagnostic("COM954", "Error",
                        $"XIDL method '{api.Name}.{method.Name}' uses an unsupported conditional target and cannot be reconciled to Windows COM.", method.Name));
                    continue;
                }
                var candidatesByName = functions.Where(function => string.Equals(function.Name, method.Name, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(function.InvocationKind, "INVOKE_FUNC", StringComparison.OrdinalIgnoreCase)).ToArray();
                if (candidatesByName.Length != 1)
                {
                    var diagnostic = new DiscoveryDiagnostic(candidatesByName.Length == 0 ? "COM620" : "COM621", "Error",
                        candidatesByName.Length == 0
                            ? $"XIDL method '{api.Name}.{method.Name}' has no matching COM INVOKE_FUNC entry."
                            : $"XIDL method '{api.Name}.{method.Name}' matches {candidatesByName.Length} COM functions; overload resolution is ambiguous.", method.Name);
                    diagnostics.Add(diagnostic);
                    matches.Add(new(api.Name, method.Name, null, null, false, false, [diagnostic]));
                    continue;
                }
                var function = candidatesByName[0];
                var abi = ApiMethodAbiResolver.Resolve(xidl, method);
                var result = ComMethodAbiReconciler.Reconcile(abi, function);
                var methodDiagnostics = abi.Diagnostics.Concat(result.Diagnostics).ToArray();
                diagnostics.AddRange(methodDiagnostics);
                matches.Add(new(api.Name, method.Name, function.MemberId, function.VtableSlot, false,
                    result.IsCompatible && abi.Diagnostics.All(item => item.Severity != "Error"), methodDiagnostics));
            }

            foreach (var attribute in api.Attributes)
            {
                var attributeTarget = ComXidlTargetPolicy.Classify(attribute.Metadata);
                if (attributeTarget == ComXidlTargetApplicability.Excluded) continue;
                if (attributeTarget == ComXidlTargetApplicability.Unknown)
                {
                    diagnostics.Add(new DiscoveryDiagnostic("COM954", "Error",
                        $"XIDL attribute '{api.Name}.{attribute.Name}' uses an unsupported conditional target and cannot be reconciled to Windows COM.", attribute.Name));
                    continue;
                }
                ReconcileAccessor(attribute, attribute.Getter, "INVOKE_PROPERTYGET", attribute.Name + ".get");
                ReconcileAccessor(attribute, attribute.Setter, "INVOKE_PROPERTYPUT", attribute.Name + ".set", "INVOKE_PROPERTYPUTREF");
            }

            bool ReadAttributeSafeArray(ApiAttribute item) => item.Metadata is not null &&
                ((item.Metadata.TryGetValue("safearray", out var safeArray) &&
                    (safeArray.Equals("true", StringComparison.OrdinalIgnoreCase) || safeArray.Equals("yes", StringComparison.OrdinalIgnoreCase))) ||
                 (item.Metadata.TryGetValue("array", out var array) &&
                    (array.Equals("true", StringComparison.OrdinalIgnoreCase) || array.Equals("yes", StringComparison.OrdinalIgnoreCase))));

            void ReconcileAccessor(ApiAttribute attribute, string? accessorName, string expectedInvocation, string displayName, string? alternative = null)
            {
                if (string.IsNullOrWhiteSpace(accessorName)) return;
                var accessorCandidates = functions.Where(function => string.Equals(function.Name, accessorName, StringComparison.OrdinalIgnoreCase) &&
                    (string.Equals(function.InvocationKind, expectedInvocation, StringComparison.OrdinalIgnoreCase) ||
                     (alternative is not null && string.Equals(function.InvocationKind, alternative, StringComparison.OrdinalIgnoreCase)))).ToArray();
                if (accessorCandidates.Length != 1)
                {
                    var diagnostic = new DiscoveryDiagnostic(accessorCandidates.Length == 0 ? "COM622" : "COM623", "Error",
                        accessorCandidates.Length == 0
                            ? $"XIDL accessor '{api.Name}.{displayName}' ('{accessorName}') has no matching COM {expectedInvocation} entry."
                            : $"XIDL accessor '{api.Name}.{displayName}' ('{accessorName}') matches multiple COM entries.", displayName);
                    diagnostics.Add(diagnostic);
                    matches.Add(new(api.Name, displayName, null, null, true, false, [diagnostic]));
                    return;
                }
                var function = accessorCandidates[0];
                var local = new List<DiscoveryDiagnostic>();
                if (!function.FunctionKind.Equals("FUNC_VIRTUAL", StringComparison.OrdinalIgnoreCase) &&
                    !function.FunctionKind.Equals("FUNC_PUREVIRTUAL", StringComparison.OrdinalIgnoreCase))
                    local.Add(new("COM624", "Error", $"Property accessor '{api.Name}.{displayName}' is not virtual.", displayName));
                if (!string.Equals(function.ReturnType, "VT_HRESULT", StringComparison.OrdinalIgnoreCase))
                    local.Add(new("COM625", "Error", $"Property accessor '{api.Name}.{displayName}' does not expose HRESULT.", displayName));
                if (!string.Equals(function.CallingConvention, "CC_STDCALL", StringComparison.OrdinalIgnoreCase))
                    local.Add(new("COM630", "Error", $"Property accessor '{api.Name}.{displayName}' does not use stdcall.", displayName));

                var accessorParameters = function.Parameters ?? Array.Empty<ComFunctionParameterEvidence>();
                var retvalParameters = accessorParameters.Where(parameter => ComMethodAbiReconciler.HasFlag(parameter.Flags, "FRETVAL")).ToArray();
                var valueParameters = accessorParameters.Where(parameter => !ComMethodAbiReconciler.HasFlag(parameter.Flags, "FRETVAL")).ToArray();
                if (expectedInvocation.Equals("INVOKE_PROPERTYGET", StringComparison.OrdinalIgnoreCase))
                {
                    if (valueParameters.Length != 0)
                        local.Add(new("COM632", "Error", $"Property getter '{api.Name}.{displayName}' must not expose indexed or explicit value parameters; found {valueParameters.Length}.", displayName));
                    if (retvalParameters.Length != 1)
                        local.Add(new("COM626", "Error", $"Property getter '{api.Name}.{displayName}' must expose exactly one [out, retval] parameter.", displayName));
                    else
                    {
                        var propertyResolution = ApiTypeResolver.Resolve(xidl, attribute.Type);
                        local.AddRange(propertyResolution.Diagnostics);
                        var retval = retvalParameters[0];
                        var safeArray = ReadAttributeSafeArray(attribute);
                        var expectedPointerDepth = 1 + ComMethodAbiReconciler.IntrinsicPointerDepth(propertyResolution.Type, safeArray, isReturn: true);
                        if (ComMethodAbiReconciler.ReadDirection(retval.Flags) != ApiParameterDirection.Out ||
                            ComMethodAbiReconciler.PointerDepth(retval.Type) != expectedPointerDepth ||
                            !ComMethodAbiReconciler.TypesCompatible(propertyResolution.Type,
                                ComMethodAbiReconciler.RemovePointers(retval.Type, expectedPointerDepth), safeArray))
                            local.Add(new("COM627", "Error", $"Property getter '{api.Name}.{displayName}' retval type/direction '{retval.Type}' does not match XIDL attribute type '{attribute.Type}'.", displayName));
                    }
                }
                else
                {
                    if (retvalParameters.Length != 0)
                        local.Add(new("COM633", "Error", $"Property setter '{api.Name}.{displayName}' must not expose [out, retval] parameters; found {retvalParameters.Length}.", displayName));
                    if (valueParameters.Length != 1)
                    {
                        var code = valueParameters.Length == 0 ? "COM628" : "COM631";
                        local.Add(new(code, "Error", $"Property setter '{api.Name}.{displayName}' must expose exactly one value parameter; found {valueParameters.Length}.", displayName));
                    }
                    else
                    {
                        var propertyResolution = ApiTypeResolver.Resolve(xidl, attribute.Type);
                        local.AddRange(propertyResolution.Diagnostics);
                        var valueParameter = valueParameters[0];
                        var safeArray = ReadAttributeSafeArray(attribute);
                        var expectedPointerDepth = ComMethodAbiReconciler.IntrinsicPointerDepth(propertyResolution.Type, safeArray);
                        var actualPointerDepth = ComMethodAbiReconciler.PointerDepth(valueParameter.Type);
                        var bstrByReference = string.Equals(propertyResolution.Type.MarshalAs, "BStr", StringComparison.OrdinalIgnoreCase) &&
                            actualPointerDepth == expectedPointerDepth + 1;
                        if (ComMethodAbiReconciler.ReadDirection(valueParameter.Flags) != ApiParameterDirection.In ||
                            (actualPointerDepth != expectedPointerDepth && !bstrByReference) ||
                            !ComMethodAbiReconciler.TypesCompatible(propertyResolution.Type, valueParameter.Type, safeArray))
                            local.Add(new("COM629", "Error", $"Property setter '{api.Name}.{displayName}' value type/direction '{valueParameter.Type}' does not match XIDL attribute type '{attribute.Type}'.", displayName));
                    }
                }
                diagnostics.AddRange(local);
                matches.Add(new(api.Name, displayName, function.MemberId, function.VtableSlot, true,
                    local.All(item => item.Severity != "Error"), local));
            }
        }

        return new(diagnostics.All(item => item.Severity != "Error"), matches,
            diagnostics.OrderBy(item => item.Code, StringComparer.Ordinal).ThenBy(item => item.Location, StringComparer.Ordinal).ToArray());
    }
}
