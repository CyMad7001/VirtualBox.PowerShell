using System.Text.Json;
using VirtualBox.Generator.Discovery;

if (args.Length == 0 || args[0] is "--help" or "-h")
{
    Console.WriteLine("VirtualBox.Generator discover --input <VirtualBox.xidl> --output <manifest.json> [--version <version>]");
    return 0;
}

if (!string.Equals(args[0], "discover", StringComparison.OrdinalIgnoreCase))
    return Fail($"Unknown command '{args[0]}'. Expected 'discover'.");

var options = ParseOptions(args.Skip(1).ToArray());
if (!options.TryGetValue("input", out var input) || !File.Exists(input))
    return Fail("A valid --input path is required.");
if (!options.TryGetValue("output", out var output) || string.IsNullOrWhiteSpace(output))
    return Fail("A --output path is required.");

try
{
    var manifest = XidlDiscovery.Discover(input, options.GetValueOrDefault("version", "unknown"));
    var fullOutput = Path.GetFullPath(output);
    Directory.CreateDirectory(Path.GetDirectoryName(fullOutput)!);
    var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(fullOutput, json + Environment.NewLine);
    Console.WriteLine($"Wrote {fullOutput}");
    Console.WriteLine($"Interfaces: {manifest.Interfaces.Count}; enums: {manifest.Enums.Count}; structs: {manifest.Structs.Count}; constants: {manifest.Constants.Count}");
    return 0;
}
catch (Exception ex)
{
    return Fail(ex.Message);
}

static int Fail(string message)
{
    Console.Error.WriteLine($"error: {message}");
    return 1;
}

static Dictionary<string, string> ParseOptions(string[] values)
{
    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i < values.Length; i++)
    {
        if (!values[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= values.Length)
            throw new ArgumentException($"Invalid option near '{values[i]}'.");
        result[values[i][2..]] = values[++i];
    }
    return result;
}
