using System.Text.Json;

namespace VirtualBox.Generator.Discovery;

/// <summary>Reads the versioned JSON inventory emitted by VirtualBox.ComInspector.</summary>
public static class ComTypeLibraryEvidenceReader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static ComTypeLibraryEvidence Read(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("COM type-library inventory was not found.", fullPath);

        var json = File.ReadAllText(fullPath);
        var evidence = JsonSerializer.Deserialize<ComTypeLibraryEvidence>(json, Options)
            ?? throw new InvalidDataException("COM type-library inventory contains no JSON object.");

        if (!string.Equals(evidence.SchemaVersion, "1.4", StringComparison.Ordinal))
            throw new NotSupportedException($"COM inventory schema '{evidence.SchemaVersion}' is not supported; expected schema '1.4'.");
        if (evidence.Library is null || evidence.Library.Guid == Guid.Empty)
            throw new InvalidDataException("COM inventory is missing a valid type-library identity.");
        if (evidence.Types is null)
            throw new InvalidDataException("COM inventory is missing its types collection.");
        if (evidence.Types.Any(IsInvalidType))
            throw new InvalidDataException("COM inventory contains incomplete structured type or function ABI evidence, or missing interface/function collections.");

        return evidence;
    }
    private static bool IsInvalidType(ComTypeEvidence type) => type is null ||
        type.ImplementedInterfaces is null || type.Functions is null || type.Variables is null ||
        type.InstanceSizeBytes is null || type.AlignmentBytes is null ||
        type.Functions.Any(IsInvalidFunction) || type.Variables.Any(variable => variable is null ||
            string.IsNullOrWhiteSpace(variable.Name) || string.IsNullOrWhiteSpace(variable.VariableKind) ||
            string.IsNullOrWhiteSpace(variable.Type) || variable.Flags is null || variable.TypeDescriptor is null) ||
        (type.IsDualInterface && (type.VtableInterface is null || type.VtableInterface.ImplementedInterfaces is null ||
            type.VtableInterface.Functions is null || type.VtableInterface.Functions.Any(IsInvalidFunction)));

    private static bool IsInvalidFunction(ComFunctionEvidence function) => function is null ||
        string.IsNullOrWhiteSpace(function.Name) || string.IsNullOrWhiteSpace(function.FunctionKind) ||
        string.IsNullOrWhiteSpace(function.InvocationKind) || string.IsNullOrWhiteSpace(function.ReturnType) ||
        function.TypeDescriptor is null || function.Parameters is null || function.Parameters.Any(parameter =>
            parameter is null || parameter.Name is null || parameter.Type is null || parameter.Flags is null || parameter.TypeDescriptor is null);
}
