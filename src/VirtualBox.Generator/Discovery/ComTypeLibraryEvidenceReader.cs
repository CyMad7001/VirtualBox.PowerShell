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

        if (!string.Equals(evidence.SchemaVersion, "1.3", StringComparison.Ordinal))
            throw new NotSupportedException($"COM inventory schema '{evidence.SchemaVersion}' is not supported; expected schema '1.3'.");
        if (evidence.Library is null || evidence.Library.Guid == Guid.Empty)
            throw new InvalidDataException("COM inventory is missing a valid type-library identity.");
        if (evidence.Types is null)
            throw new InvalidDataException("COM inventory is missing its types collection.");
        if (evidence.Types.Any(type => type is null || type.ImplementedInterfaces is null || type.Functions is null ||
            (type.IsDualInterface && (type.VtableInterface is null || type.VtableInterface.ImplementedInterfaces is null || type.VtableInterface.Functions is null))))
            throw new InvalidDataException("COM inventory contains a type without implemented-interface or function collections.");

        return evidence;
    }
}
