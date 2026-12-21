namespace VirtualBox.Generator.Discovery;

/// <summary>Validates the GUID-based reference graph captured from the COM type library.</summary>
public static class ComUserDefinedTypeReferenceResolver
{
    public static ComTypeReferenceResolution Resolve(ComTypeLibraryEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(evidence.Types);
        var diagnostics = new List<DiscoveryDiagnostic>();
        var references = new List<ComResolvedTypeReference>();
        var groups = evidence.Types.Where(type => type.Guid != Guid.Empty)
            .GroupBy(type => type.Guid).ToDictionary(group => group.Key, group => group.ToArray());
        foreach (var duplicate in groups.Where(pair => pair.Value.Length > 1))
            diagnostics.Add(Error("COM801", $"Type-library GUID '{duplicate.Key}' is assigned to {duplicate.Value.Length} top-level types: {string.Join(", ", duplicate.Value.Select(type => type.Name).OrderBy(name => name, StringComparer.Ordinal))}.", duplicate.Key.ToString()));

        var known = groups.Where(pair => pair.Value.Length == 1).ToDictionary(pair => pair.Key, pair => pair.Value[0]);
        foreach (var type in evidence.Types)
        {
            foreach (var implemented in type.ImplementedInterfaces ?? Array.Empty<ComImplementedInterfaceEvidence>())
                AddReference(type.Name, implemented.Name, implemented.Guid, implemented.TypeKind, "ImplementedInterface");
            if (type.VtableInterface is not null)
                foreach (var implemented in type.VtableInterface.ImplementedInterfaces ?? Array.Empty<ComImplementedInterfaceEvidence>())
                    AddReference(type.Name + ".VTable", implemented.Name, implemented.Guid, implemented.TypeKind, "ImplementedInterface");
            foreach (var variable in type.Variables ?? Array.Empty<ComVariableEvidence>())
                if (variable.TypeDescriptor is not null) Visit(type.Name + "." + variable.Name, variable.TypeDescriptor, "Variable");
            foreach (var function in type.Functions ?? Array.Empty<ComFunctionEvidence>())
            {
                if (function.TypeDescriptor is not null) Visit(type.Name + "." + function.Name + ".return", function.TypeDescriptor, "Return");
                foreach (var parameter in function.Parameters ?? Array.Empty<ComFunctionParameterEvidence>())
                    if (parameter.TypeDescriptor is not null) Visit(type.Name + "." + function.Name + "." + parameter.Name, parameter.TypeDescriptor, "Parameter");
            }
            if (type.VtableInterface is not null)
                foreach (var function in type.VtableInterface.Functions ?? Array.Empty<ComFunctionEvidence>())
                {
                    if (function.TypeDescriptor is not null) Visit(type.Name + ".VTable." + function.Name + ".return", function.TypeDescriptor, "Return");
                    foreach (var parameter in function.Parameters ?? Array.Empty<ComFunctionParameterEvidence>())
                        if (parameter.TypeDescriptor is not null) Visit(type.Name + ".VTable." + function.Name + "." + parameter.Name, parameter.TypeDescriptor, "Parameter");
                }
        }
        return new(evidence.SchemaVersion, references, diagnostics.OrderBy(item => item.Code, StringComparer.Ordinal).ThenBy(item => item.Location, StringComparer.Ordinal).ToArray());

        void Visit(string owner, ComTypeDescriptorEvidence descriptor, string role, int depth = 0)
        {
            if (depth > 32) { diagnostics.Add(Error("COM804", "Type descriptor nesting exceeds the supported validation depth.", owner)); return; }
            if (descriptor.Kind.Equals("UserDefined", StringComparison.OrdinalIgnoreCase))
                AddReference(owner, descriptor.ReferencedTypeName ?? "<unnamed>", descriptor.ReferencedTypeGuid, descriptor.ReferencedTypeKind, role);
            if (descriptor.ElementType is not null) Visit(owner + "[]", descriptor.ElementType, role + ".Element", depth + 1);
            if (descriptor.AliasTarget is not null) Visit(owner + ".alias", descriptor.AliasTarget, role + ".Alias", depth + 1);
        }

        void AddReference(string owner, string name, Guid? id, string? declaredKind, string role)
        {
            if (id is null || id == Guid.Empty)
            {
                // These records are defined by the Windows SDK/OLE Automation headers and
                // are referenced by the VirtualBox typelib without being declared in it.
                if (IsPlatformAutomationRecord(name, declaredKind))
                {
                    references.Add(new(owner, name, null, declaredKind, role, true));
                    return;
                }
                var namedCandidates = evidence.Types.Where(type =>
                    type.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && KindMatches(declaredKind, type)).ToArray();
                if (namedCandidates.Length == 1)
                {
                    var namedTarget = namedCandidates[0];
                    references.Add(new(owner, name, namedTarget.Guid == Guid.Empty ? null : namedTarget.Guid,
                        declaredKind ?? namedTarget.TypeKind, role, true));
                    return;
                }
                var ambiguous = namedCandidates.Length > 1;
                diagnostics.Add(Error(ambiguous ? "COM803" : "COM802", ambiguous
                    ? $"{role} reference '{name}' without a GUID is ambiguous across {namedCandidates.Length} same-name/same-TYPEKIND entries."
                    : $"{role} reference '{name}' has no GUID and no unique same-name/same-TYPEKIND target.", owner));
                references.Add(new(owner, name, null, declaredKind, role, false));
                return;
            }
            if (id == ComVtableLayoutResolver.IUnknownId || id == ComVtableLayoutResolver.IDispatchId || id == ComVtableLayoutResolver.IErrorInfoId)
            {
                references.Add(new(owner, name, id, declaredKind, role, true));
                return;
            }
            if (!known.TryGetValue(id.Value, out var target))
            {
                var duplicate = groups.ContainsKey(id.Value);
                diagnostics.Add(Error(duplicate ? "COM803" : "COM802", duplicate
                    ? $"{role} reference '{name}' targets GUID '{id}' which is ambiguous because it is duplicated."
                    : $"{role} reference '{name}' targets missing type-library GUID '{id}'.", owner));
                references.Add(new(owner, name, id, declaredKind, role, false));
                return;
            }
            if (!string.IsNullOrWhiteSpace(declaredKind) && !KindMatches(declaredKind, target))
                diagnostics.Add(Error("COM805", $"{role} reference '{name}' declares kind '{declaredKind}', but GUID '{id}' resolves to '{target.Name}' of kind '{target.TypeKind}'.", owner));
            references.Add(new(owner, name, id, declaredKind, role, true));
        }
        static bool IsPlatformAutomationRecord(string name, string? declaredKind) =>
            string.Equals(declaredKind, "TKIND_RECORD", StringComparison.OrdinalIgnoreCase) &&
            (name.Equals("GUID", StringComparison.OrdinalIgnoreCase) ||
             name.Equals("DISPPARAMS", StringComparison.OrdinalIgnoreCase) ||
             name.Equals("EXCEPINFO", StringComparison.OrdinalIgnoreCase));

        static bool KindMatches(string? declaredKind, ComTypeEvidence target)
        {
            if (string.IsNullOrWhiteSpace(declaredKind)) return false;
            if (declaredKind.Equals(target.TypeKind, StringComparison.OrdinalIgnoreCase)) return true;
            return declaredKind.Equals("TKIND_INTERFACE", StringComparison.OrdinalIgnoreCase) &&
                target.TypeKind.Equals("TKIND_DISPATCH", StringComparison.OrdinalIgnoreCase) && target.IsDualInterface;
        }

        static DiscoveryDiagnostic Error(string code, string message, string location) => new(code, "Error", message, location);
    }
}

public sealed record ComResolvedTypeReference(string Owner, string Name, Guid? TypeId, string? DeclaredTypeKind, string Role, bool IsResolved);
public sealed record ComTypeReferenceResolution(string SchemaVersion, IReadOnlyList<ComResolvedTypeReference> References, IReadOnlyList<DiscoveryDiagnostic> Diagnostics);
