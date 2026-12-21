using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using VirtualBox.Generator.Discovery;
using VirtualBox.Generator.Generation;

if (args.Length == 0 || args[0] is "--help" or "-h")
{
    Console.WriteLine("Commands:");
    Console.WriteLine("  discover --input <VirtualBox.xidl> --output <manifest.json> [--version <version>]");
    Console.WriteLine("  validate --xidl <manifest.json> --output <type-index.json>");
    Console.WriteLine("  coverage --xidl <manifest.json> --com <com-typelib.json> --output <coverage.json>");
    Console.WriteLine("  reconcile --xidl <manifest.json> --com <com-typelib.json> --output <reconciliation.json>");
    Console.WriteLine("  catalog --xidl <manifest.json> --output <ApiCatalog.g.cs> [--namespace <namespace>]");
    Console.WriteLine("  interop --xidl <manifest.json> --com <com-typelib.json> --reconciliation <report.json> --output <ComInterop.g.cs> [--namespace <namespace>]");
    return 0;
}

try
{
    var command = args[0].ToLowerInvariant();
    var options = ParseOptions(args.Skip(1).ToArray());
    switch (command)
    {
        case "discover":
        {
            if (!options.TryGetValue("input", out var input) || !File.Exists(input)) return Fail("A valid --input path is required.");
            if (!options.TryGetValue("output", out var output)) return Fail("A --output path is required.");
            var manifest = XidlDiscovery.Discover(input, options.GetValueOrDefault("version", "unknown"));
            WriteJson(output, manifest);
            Console.WriteLine($"Interfaces: {manifest.Interfaces.Count}; enums: {manifest.Enums.Count}; structs: {manifest.Structs.Count}; typedefs: {manifest.Typedefs.Count}; constants: {manifest.Constants.Count}; diagnostics: {manifest.Diagnostics.Count}");
            return manifest.Diagnostics.Any(DiscoveryDiagnosticPolicy.IsBlocking) ? 2 : 0;
        }
        case "validate":
        {
            if (!options.TryGetValue("xidl", out var xidl) || !File.Exists(xidl)) return Fail("A valid --xidl manifest path is required.");
            if (!options.TryGetValue("output", out var output)) return Fail("A --output path is required.");
            var manifest = JsonSerializer.Deserialize<ApiManifest>(File.ReadAllText(xidl), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidDataException("XIDL manifest is empty or invalid.");
            var index = ApiTypeIndex.Build(manifest);
            WriteJson(output, index);
            foreach (var diagnostic in index.Diagnostics.OrderBy(x => x.Code, StringComparer.Ordinal).ThenBy(x => x.Message, StringComparer.Ordinal))
                Console.WriteLine($"{diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}");
            var typeValidation = ComTypeValidationGate.Evaluate(index);
            Console.WriteLine($"Indexed types: {index.ByName.Count}; UUIDs: {index.ByUuid.Count}; references: {index.References.Count}; diagnostics: {index.Diagnostics.Count}; COM eligible: {typeValidation.IsEligible}");
            if (!typeValidation.IsEligible)
                Console.WriteLine($"COM type validation blocked by {typeValidation.BlockingDiagnostics.Count} diagnostic(s).");
            return typeValidation.IsEligible ? 0 : 2;
        }
        case "coverage":
        {
            if (!options.TryGetValue("xidl", out var xidl) || !File.Exists(xidl)) return Fail("A valid --xidl manifest path is required.");
            if (!options.TryGetValue("com", out var com) || !File.Exists(com)) return Fail("A valid --com manifest path is required.");
            if (!options.TryGetValue("output", out var output)) return Fail("A --output path is required.");
            var report = CoverageReportGenerator.Generate(xidl, com);
            WriteJson(output, report);
            Console.WriteLine($"Matched interfaces: {report.MatchedInterfaces}/{report.DeclaredInterfaces}; COM-only types: {report.ComOnlyTypes.Count}; XIDL-only interfaces: {report.XidlOnlyInterfaces.Count}");
            return 0;
        }
        case "reconcile":
        {
            if (!options.TryGetValue("xidl", out var xidl) || !File.Exists(xidl)) return Fail("A valid --xidl manifest path is required.");
            if (!options.TryGetValue("com", out var com) || !File.Exists(com)) return Fail("A valid --com inventory path is required.");
            if (!options.TryGetValue("output", out var output)) return Fail("A --output path is required.");
            var xidlManifest = JsonSerializer.Deserialize<ApiManifest>(File.ReadAllText(xidl), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidDataException("XIDL manifest is empty or invalid.");
            var comEvidence = ComTypeLibraryEvidenceReader.Read(com);
            var typeIndex = ApiTypeIndex.Build(xidlManifest);
            var typeValidation = ComTypeValidationGate.Evaluate(typeIndex);
            var interfaceResult = ComInterfaceReconciler.Reconcile(xidlManifest, comEvidence);
            var coclassResult = ComCoclassReconciler.Reconcile(xidlManifest, comEvidence);
            var layoutResult = ComVtableLayoutResolver.Resolve(comEvidence);
            var userDefinedTypeLayouts = ComUserDefinedTypeLayoutResolver.Resolve(comEvidence);
            var typeReferences = ComUserDefinedTypeReferenceResolver.Resolve(comEvidence);
            var arrayShapes = ComArrayShapeResolver.Resolve(comEvidence);
            var safeArrayMarshaling = ComSafeArrayMarshalingResolver.Resolve(EnumerateTypeDescriptors(comEvidence), typeReferences);
            var methodResult = ComMethodReconciler.Reconcile(xidlManifest, comEvidence);
            var diagnostics = typeIndex.Diagnostics.Concat(interfaceResult.Diagnostics).Concat(coclassResult.Diagnostics).Concat(layoutResult.Diagnostics).Concat(userDefinedTypeLayouts.Diagnostics).Concat(typeReferences.Diagnostics).Concat(arrayShapes.Diagnostics).Concat(safeArrayMarshaling.Diagnostics).Concat(methodResult.Diagnostics).ToArray();
            var isCompatible = ComReconciliationEligibility.Evaluate(
                typeValidation.IsEligible,
                interfaceResult.IsCompatible,
                coclassResult.IsCompatible,
                methodResult.IsCompatible,
                new[]
                {
                    layoutResult.Interfaces.All(item => item.IsComplete || item.IsDispatchOnly),
                    userDefinedTypeLayouts.Types.All(item => item.IsComplete)
                },
                diagnostics);
            var report = new ComDiscoveryReport("1.5", xidlManifest.VirtualBoxVersion, comEvidence.SchemaVersion,
                typeIndex, typeValidation, interfaceResult, coclassResult, layoutResult, methodResult, userDefinedTypeLayouts, typeReferences, arrayShapes, safeArrayMarshaling, diagnostics, isCompatible);
            WriteJson(output, report);
            Console.WriteLine($"XIDL types: {typeIndex.ByName.Count}; blocking XIDL diagnostics: {typeValidation.BlockingDiagnostics.Count}; interfaces: {xidlManifest.Interfaces.Count}; matched coclasses: {coclassResult.MatchedCoclasses}/{xidlManifest.Coclasses.Count}; resolved COM layouts: {layoutResult.Interfaces.Count}; method/accessor matches: {methodResult.Matches.Count}; user-defined layouts: {userDefinedTypeLayouts.Types.Count}; type references: {typeReferences.References.Count}; arrays: {arrayShapes.Arrays.Count}; SAFEARRAY marshaling plans: {safeArrayMarshaling.Plans.Count}; diagnostics: {diagnostics.Length}; compatible: {isCompatible}");
            return isCompatible ? 0 : 2;
        }
        case "interop":
        {
            if (!options.TryGetValue("xidl", out var xidl) || !File.Exists(xidl)) return Fail("A valid --xidl manifest path is required.");
            if (!options.TryGetValue("com", out var com) || !File.Exists(com)) return Fail("A valid --com inventory path is required.");
            if (!options.TryGetValue("reconciliation", out var reconciliation) || !File.Exists(reconciliation)) return Fail("A valid --reconciliation report path is required.");
            if (!options.TryGetValue("output", out var output)) return Fail("A --output path is required.");
            var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var manifest = JsonSerializer.Deserialize<ApiManifest>(File.ReadAllText(xidl), jsonOptions)
                ?? throw new InvalidDataException("XIDL manifest is empty or invalid.");
            var evidence = ComTypeLibraryEvidenceReader.Read(com);
            var report = JsonSerializer.Deserialize<ComDiscoveryReport>(File.ReadAllText(reconciliation), jsonOptions)
                ?? throw new InvalidDataException("COM reconciliation report is empty or invalid.");
            if (!string.Equals(report.XidlVersion, manifest.VirtualBoxVersion, StringComparison.Ordinal))
                return Fail($"Reconciliation XIDL version '{report.XidlVersion}' does not match manifest version '{manifest.VirtualBoxVersion}'.");
            if (!string.Equals(report.ComInventorySchemaVersion, evidence.SchemaVersion, StringComparison.Ordinal))
                return Fail($"Reconciliation COM inventory schema '{report.ComInventorySchemaVersion}' does not match inventory schema '{evidence.SchemaVersion}'.");
            var ns = options.GetValueOrDefault("namespace", "VirtualBox.Interop.V" + manifest.VirtualBoxVersion.Replace('.', '_'));
            var source = ComInteropGenerator.Generate(manifest, evidence, report.VtableLayouts,
                report.MethodReconciliation, report.IsCompatible, ns);
            var fullPath = Path.GetFullPath(output);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllText(fullPath, source, new UTF8Encoding(false));
            Console.WriteLine($"Generated {manifest.Interfaces.Count} XIDL interfaces into {fullPath} for VirtualBox {manifest.VirtualBoxVersion}.");
            return 0;
        }
        case "catalog":
        {
            if (!options.TryGetValue("xidl", out var xidl) || !File.Exists(xidl)) return Fail("A valid --xidl manifest path is required.");
            if (!options.TryGetValue("output", out var output)) return Fail("A --output path is required.");
            var manifest = JsonSerializer.Deserialize<ApiManifest>(File.ReadAllText(xidl), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidDataException("XIDL manifest is empty or invalid.");
            var ns = options.GetValueOrDefault("namespace", "VirtualBox.Generated.ApiCatalog");
            CSharpCatalogGenerator.Write(manifest, output, ns);
            Console.WriteLine($"Generated catalog for {manifest.Interfaces.Count} interfaces and {manifest.Typedefs.Count} typedefs at {Path.GetFullPath(output)}");
            return 0;
        }
        default: return Fail($"Unknown command '{command}'. Expected 'discover', 'validate', 'coverage', 'reconcile', 'catalog' or 'interop'.");
    }
}
catch (Exception ex)
{
    var message = Environment.GetEnvironmentVariable("VBOX_GENERATOR_TRACE") == "1" ? ex.ToString() : ex.Message;
    return Fail(message);
}

static int Fail(string message) { Console.Error.WriteLine($"error: {message}"); return 1; }
static void WriteJson<T>(string path, T value)
{
    var fullPath = Path.GetFullPath(path);
    Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
    var json = JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });
    File.WriteAllText(fullPath, json + Environment.NewLine);
    Console.WriteLine($"Wrote {fullPath}");
}
static IEnumerable<ComTypeDescriptorEvidence> EnumerateTypeDescriptors(ComTypeLibraryEvidence evidence)
{
    foreach (var type in evidence.Types)
    {
        foreach (var variable in type.Variables ?? [])
            if (variable.TypeDescriptor is not null) yield return variable.TypeDescriptor;
        foreach (var function in type.Functions ?? [])
        {
            if (function.TypeDescriptor is not null) yield return function.TypeDescriptor;
            foreach (var parameter in function.Parameters ?? [])
                if (parameter.TypeDescriptor is not null) yield return parameter.TypeDescriptor;
        }
        foreach (var function in type.VtableInterface?.Functions ?? [])
        {
            if (function.TypeDescriptor is not null) yield return function.TypeDescriptor;
            foreach (var parameter in function.Parameters ?? [])
                if (parameter.TypeDescriptor is not null) yield return parameter.TypeDescriptor;
        }
    }
}

static Dictionary<string, string> ParseOptions(string[] values)
{
    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i < values.Length; i++)
    {
        if (!values[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= values.Length || values[i + 1].StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException($"Invalid option near '{values[i]}'.");
        result[values[i][2..]] = values[++i];
    }
    return result;
}
