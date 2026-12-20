namespace VirtualBox.Generator.Discovery;

/// <summary>Validated enum and record layout evidence from TYPEATTR and VARDESC.</summary>
public static class ComUserDefinedTypeLayoutResolver
{
    public static ComTypeLayoutResolution Resolve(ComTypeLibraryEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(evidence.Library);
        ArgumentNullException.ThrowIfNull(evidence.Types);
        var pointerSize = evidence.Library.SystemKind switch { "SYS_WIN16" => 2, "SYS_WIN32" => 4, "SYS_WIN64" => 8, _ => (int?)null };
        var byId = evidence.Types.Where(type => type.Guid != Guid.Empty).GroupBy(type => type.Guid).ToDictionary(group => group.Key, group => group.First());
        var allDiagnostics = new List<DiscoveryDiagnostic>();
        var layouts = new List<ComResolvedTypeLayout>();

        foreach (var type in evidence.Types.Where(type => IsKind(type, "TKIND_RECORD") || IsKind(type, "TKIND_UNION") || IsKind(type, "TKIND_ENUM")))
        {
            var diagnostics = new List<DiscoveryDiagnostic>();
            var fields = new List<ComResolvedFieldLayout>();
            var constants = new List<ComEnumConstant>();
            var size = type.InstanceSizeBytes;
            var alignment = type.AlignmentBytes;
            if (size is null || size <= 0 || alignment is null || alignment <= 0)
                Add("COM701", $"Type '{type.Name}' has no valid typelib-declared size/alignment.");

            if (IsKind(type, "TKIND_ENUM"))
            {
                foreach (var item in type.Variables ?? Array.Empty<ComVariableEvidence>())
                {
                    if (!string.Equals(item.VariableKind, "VAR_CONST", StringComparison.OrdinalIgnoreCase) || item.ConstantValue is null)
                    {
                        Add("COM706", $"Enum member '{type.Name}.{item.Name}' has no captured VAR_CONST value.", item.Name);
                        continue;
                    }
                    constants.Add(new(item.Name, item.ConstantValue));
                }
            }
            else
            {
                foreach (var field in type.Variables ?? Array.Empty<ComVariableEvidence>())
                {
                    if (!string.Equals(field.VariableKind, "VAR_PERINSTANCE", StringComparison.OrdinalIgnoreCase)) continue;
                    if (field.FieldOffsetBytes is not int offset || offset < 0)
                    {
                        Add("COM702", $"Record field '{type.Name}.{field.Name}' has no valid VARDESC instance offset.", field.Name);
                        continue;
                    }
                    if (field.TypeDescriptor is null)
                    {
                        Add("COM705", $"Record field '{type.Name}.{field.Name}' has no structured TYPEDESC.", field.Name);
                        continue;
                    }
                    var fieldSize = SizeOf(field.TypeDescriptor, type.Name + "." + field.Name, new HashSet<Guid>());
                    if (fieldSize is null || fieldSize <= 0)
                    {
                        Add("COM705", $"Record field '{type.Name}.{field.Name}' has an unsupported or unresolved storage type.", field.Name);
                        continue;
                    }
                    if (size is int total && (long)offset + fieldSize.Value > total)
                        Add("COM703", $"Record field '{type.Name}.{field.Name}' extends beyond the declared instance size ({total} bytes).", field.Name);
                    fields.Add(new(field.Name, offset, fieldSize.Value));
                }

                if (!IsKind(type, "TKIND_UNION"))
                {
                    var ordered = fields.OrderBy(field => field.OffsetBytes).ThenBy(field => field.Name, StringComparer.Ordinal).ToArray();
                    for (var i = 1; i < ordered.Length; i++)
                        if ((long)ordered[i - 1].OffsetBytes + ordered[i - 1].SizeBytes > ordered[i].OffsetBytes)
                            Add("COM704", $"Record fields '{ordered[i - 1].Name}' and '{ordered[i].Name}' overlap.", ordered[i].Name);
                }
            }

            var result = new ComResolvedTypeLayout(type.Name, type.Guid, type.TypeKind, size, alignment, fields, constants,
                diagnostics.All(item => item.Severity != "Error"), diagnostics.ToArray());
            layouts.Add(result);
            allDiagnostics.AddRange(diagnostics);

            void Add(string code, string message, string? location = null)
            {
                var diagnostic = new DiscoveryDiagnostic(code, "Error", message, location ?? type.Name);
                diagnostics.Add(diagnostic);
            }

            int? SizeOf(ComTypeDescriptorEvidence descriptor, string location, HashSet<Guid> visiting)
            {
                if (descriptor.AliasTarget is not null) return SizeOf(descriptor.AliasTarget, location, visiting);
                if (descriptor.Kind.Equals("Pointer", StringComparison.OrdinalIgnoreCase) ||
                    descriptor.Kind.Equals("SafeArray", StringComparison.OrdinalIgnoreCase)) return pointerSize;
                if (descriptor.Kind.Equals("CArray", StringComparison.OrdinalIgnoreCase))
                {
                    var elementSize = descriptor.ElementType is null ? null : SizeOf(descriptor.ElementType, location, visiting);
                    if (elementSize is null || descriptor.Dimensions is null || descriptor.Dimensions.Count == 0) return null;
                    long count = 1;
                    foreach (var dimension in descriptor.Dimensions)
                    {
                        count *= dimension.ElementCount;
                        if (count > int.MaxValue) return null;
                    }
                    var total = count * elementSize.Value;
                    return total <= int.MaxValue ? (int)total : null;
                }
                if (descriptor.Kind.Equals("UserDefined", StringComparison.OrdinalIgnoreCase))
                {
                    if (descriptor.ReferencedTypeGuid is not Guid id || !byId.TryGetValue(id, out var referenced)) return null;
                    if (IsKind(referenced, "TKIND_INTERFACE") || IsKind(referenced, "TKIND_DISPATCH") || IsKind(referenced, "TKIND_COCLASS")) return pointerSize;
                    if (IsKind(referenced, "TKIND_ALIAS")) return descriptor.AliasTarget is null ? null : SizeOf(descriptor.AliasTarget, location, visiting);
                    if (IsKind(referenced, "TKIND_ENUM") || IsKind(referenced, "TKIND_RECORD") || IsKind(referenced, "TKIND_UNION"))
                        return referenced.InstanceSizeBytes is > 0 ? referenced.InstanceSizeBytes : null;
                    return null;
                }
                if (!descriptor.Kind.Equals("Scalar", StringComparison.OrdinalIgnoreCase)) return null;
                return descriptor.VarType switch
                {
                    "VT_I1" or "VT_UI1" => 1,
                    "VT_I2" or "VT_UI2" or "VT_BOOL" => 2,
                    "VT_I4" or "VT_UI4" or "VT_INT" or "VT_UINT" or "VT_R4" or "VT_ERROR" or "VT_HRESULT" => 4,
                    "VT_I8" or "VT_UI8" or "VT_R8" or "VT_CY" or "VT_DATE" => 8,
                    "VT_DECIMAL" or "VT_VARIANT" => 16,
                    "VT_BSTR" or "VT_LPSTR" or "VT_LPWSTR" or "VT_UNKNOWN" or "VT_DISPATCH" => pointerSize,
                    _ => null
                };
            }
        }
        return new(evidence.SchemaVersion, layouts, allDiagnostics);
    }

    private static bool IsKind(ComTypeEvidence type, string kind) => type.TypeKind.Equals(kind, StringComparison.OrdinalIgnoreCase);
}

public sealed record ComResolvedTypeLayout(string Name, Guid TypeId, string TypeKind, int? SizeBytes, int? AlignmentBytes,
    IReadOnlyList<ComResolvedFieldLayout> Fields, IReadOnlyList<ComEnumConstant> EnumConstants, bool IsComplete,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics);
public sealed record ComResolvedFieldLayout(string Name, int OffsetBytes, int SizeBytes);
public sealed record ComEnumConstant(string Name, string Value);
public sealed record ComTypeLayoutResolution(string SchemaVersion, IReadOnlyList<ComResolvedTypeLayout> Types,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics);
