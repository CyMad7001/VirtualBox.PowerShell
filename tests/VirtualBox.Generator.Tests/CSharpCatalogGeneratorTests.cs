using System;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;
using VirtualBox.Generator.Discovery;
using VirtualBox.Generator.Generation;

namespace VirtualBox.Generator.Tests;

public sealed class CSharpCatalogGeneratorTests
{
    [Fact]
    public void EmitsStableTypedInventoryForEveryXidlDeclarationKindAndMetadata()
    {
        var manifest = new ApiManifest("1.1", "VirtualBox.xidl", new string('a', 64), "7.2.0", DateTimeOffset.UnixEpoch,
            new ApiNode("idl", new Dictionary<string, string>(), null, new[]
            {
                new ApiNode("library", new Dictionary<string, string>(), null, new[]
                {
                    new ApiNode("typedef", new Dictionary<string, string>
                    {
                        ["name"] = "MachineId", ["type"] = "wstring", ["wsmap"] = "managed"
                    }, null, Array.Empty<ApiNode>())
                })
            }),
            new[]
            {
                new ApiInterface("IVirtualBox", "11111111-1111-1111-1111-111111111111", "IUnknown", "API \"root\"",
                    new[] { new ApiAttribute("Version", "wstring", "get_Version", null, "API version", new Dictionary<string, string> { ["wsmap"] = "managed" }) },
                    new[] { new ApiMethod("FindMachine", "IMachine", "Find a machine",
                        new[] { new ApiParameter("name", "wstring", "in", "notnull", new Dictionary<string, string> { ["safearray"] = "no" }) },
                        new Dictionary<string, string> { ["supportsErrorInfo"] = "yes" }) },
                    new Dictionary<string, string> { ["uuid"] = "11111111-1111-1111-1111-111111111111" })
            },
            new[]
            {
                new ApiEnum("MachineState", new[] { new ApiEnumValue("Running", "5", "Machine is running", new Dictionary<string, string> { ["value"] = "5" }) },
                    new Dictionary<string, string> { ["uuid"] = "22222222-2222-2222-2222-222222222222" })
            },
            new[]
            {
                new ApiStruct("NameValue", new[] { new ApiField("name", "wstring", new Dictionary<string, string> { ["dir"] = "in" }) },
                    new Dictionary<string, string> { ["wsmap"] = "struct" })
            },
            new[] { new ApiConstant("GlobalFlag", "unsigned long", "42", new Dictionary<string, string> { ["scope"] = "global" }) },
            Array.Empty<DiscoveryDiagnostic>())
        {
            Typedefs = new[] { new ApiTypedef("MachineId", "wstring", new Dictionary<string, string> { ["wsmap"] = "managed" }) },
            Library = new ApiLibrary("VirtualBox", "d7569351-1750-46f0-936e-bd127d5bc264", "1.3"),
            Coclasses = new[]
            {
                new ApiCoclass("VirtualBox", "B1A7A4F2-47B9-4A1E-82B2-07CCD5323C3F", "virtualbox.org",
                    "VirtualBox", "819B4D85-9CEE-493C-B6FC-64FFE759B3C9", "VBoxSVC", "LocalServer",
                    new[] { new ApiCoclassInterface("IVirtualBox", true, new Dictionary<string, string> { ["default"] = "yes" }) })
            }
        };

        var first = CSharpCatalogGenerator.Generate(manifest);
        var second = CSharpCatalogGenerator.Generate(manifest);

        Assert.Equal(first, second);
        Assert.Contains("using System;", first);
        Assert.Contains("using System.Collections.Generic;", first);
        Assert.Contains("public static ApiLibrary? Library", first);
        Assert.Contains("new(\"VirtualBox\", \"d7569351-1750-46f0-936e-bd127d5bc264\", \"1.3\"", first);
        Assert.Contains("public static IReadOnlyList<ApiCoclass> Coclasses", first);
        Assert.Contains("new(\"VirtualBox\", \"B1A7A4F2-47B9-4A1E-82B2-07CCD5323C3F\"", first);
        Assert.Contains("new(\"IVirtualBox\", true", first);
        Assert.Contains("public static IReadOnlyList<ApiEnum> Enums", first);
        Assert.Contains("new(\"MachineState\"", first);
        Assert.Contains("new(\"Running\", \"5\", \"Machine is running\"", first);
        Assert.Contains("public static IReadOnlyList<ApiStruct> Structs", first);
        Assert.Contains("new(\"NameValue\"", first);
        Assert.Contains("new(\"name\", \"wstring\"", first);
        Assert.Contains("public static IReadOnlyList<ApiTypedef> Typedefs", first);
        Assert.Contains("new(\"MachineId\", \"wstring\", new ApiMetadataEntry[] { new ApiMetadataEntry(\"wsmap\", \"managed\") }, null)", first);
        Assert.Contains("public static IReadOnlyList<ApiConstant> Constants", first);
        Assert.Contains("new(\"GlobalFlag\", \"unsigned long\", \"42\"", first);
        Assert.Contains("new ApiMetadataEntry(\"wsmap\", \"managed\")", first);
        Assert.Contains("new ApiMetadataEntry(\"supportsErrorInfo\", \"yes\")", first);
        Assert.Contains("new ApiMetadataEntry(\"safearray\", \"no\")", first);
        Assert.Contains("Inventory only", first);
        Assert.Contains("API", first);
        Assert.Contains("root", first);
    }


    [Fact]
    public void PreservesSourceOrderForVtableMethodsEnumValuesAndStructFields()
    {
        var manifest = new ApiManifest("1.1", "x", new string('a', 64), "7.2", DateTimeOffset.UnixEpoch,
            new ApiNode("idl", new Dictionary<string, string>(), null, Array.Empty<ApiNode>()),
            new[]
            {
                new ApiInterface("IZ", "11111111-1111-1111-1111-111111111111", null, null,
                    Array.Empty<ApiAttribute>(),
                    new[]
                    {
                        new ApiMethod("ZFirst", "void", null, Array.Empty<ApiParameter>()),
                        new ApiMethod("ASecond", "void", null, Array.Empty<ApiParameter>())
                    })
            },
            new[]
            {
                new ApiEnum("E", new[]
                {
                    new ApiEnumValue("ZFirst", "0", null),
                    new ApiEnumValue("ASecond", "1", null)
                })
            },
            new[]
            {
                new ApiStruct("S", new[]
                {
                    new ApiField("ZFirst", "long"),
                    new ApiField("ASecond", "long")
                })
            },
            Array.Empty<ApiConstant>(), Array.Empty<DiscoveryDiagnostic>());

        var generated = CSharpCatalogGenerator.Generate(manifest);

        Assert.True(generated.IndexOf("new(\"ZFirst\", \"0\"", StringComparison.Ordinal) <
                    generated.IndexOf("new(\"ASecond\", \"1\"", StringComparison.Ordinal));
        Assert.True(generated.IndexOf("new(\"ZFirst\", \"long\"", StringComparison.Ordinal) <
                    generated.IndexOf("new(\"ASecond\", \"long\"", StringComparison.Ordinal));
        Assert.True(generated.IndexOf("new(\"ZFirst\", \"Method\", \"void\"", StringComparison.Ordinal) <
                    generated.IndexOf("new(\"ASecond\", \"Method\", \"void\"", StringComparison.Ordinal));
    }

    [Fact]
    public void GeneratedCatalogCompilesWithoutImplicitUsings()
    {
        var manifest = new ApiManifest("1.4", "VirtualBox.xidl", new string('a', 64), "7.2.24", DateTimeOffset.UnixEpoch,
            new ApiNode("idl", new Dictionary<string, string>(), null, Array.Empty<ApiNode>()),
            new[]
            {
                new ApiInterface("IVirtualBox", "11111111-1111-1111-1111-111111111111", "$unknown", "Root API",
                    new[] { new ApiAttribute("Version", "wstring", "get_Version", null, "API version", new Dictionary<string, string>()) },
                    new[]
                    {
                        new ApiMethod("FindMachine", "IMachine", "Finds a machine",
                            new[] { new ApiParameter("name", "wstring", "in", "notnull", new Dictionary<string, string>(), "Machine name") })
                    },
                    new Dictionary<string, string> { ["wsmap"] = "managed" })
            },
            new[] { new ApiEnum("MachineState", new[] { new ApiEnumValue("Running", "5", "Running", new Dictionary<string, string>()) }, Description: "Machine states") },
            new[] { new ApiStruct("NameValue", new[] { new ApiField("name", "wstring", new Dictionary<string, string>(), "Field name") }, Description: "Name/value pair") },
            new[] { new ApiConstant("GlobalFlag", "unsigned long", "42", new Dictionary<string, string>(), "Global flag") },
            Array.Empty<DiscoveryDiagnostic>())
        {
            Typedefs = new[] { new ApiTypedef("MachineId", "wstring", new Dictionary<string, string>(), "Machine identifier") },
            Library = new ApiLibrary("VirtualBox", "d7569351-1750-46f0-936e-bd127d5bc264", "1.3"),
            Coclasses = new[]
            {
                new ApiCoclass("VirtualBox", "B1A7A4F2-47B9-4A1E-82B2-07CCD5323C3F", "virtualbox.org",
                    "VirtualBox", "819B4D85-9CEE-493C-B6FC-64FFE759B3C9", "VBoxSVC", "LocalServer",
                    new[] { new ApiCoclassInterface("IVirtualBox", true, new Dictionary<string, string>()) })
            }
        };

        var source = CSharpCatalogGenerator.Generate(manifest, "Generated.Api");
        var syntaxTree = CSharpSyntaxTree.ParseText(source, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest));
        var trustedAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        var references = trustedAssemblies.Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            "GeneratedCatalogCompilation",
            new[] { syntaxTree },
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        using var output = new MemoryStream();

        var result = compilation.Emit(output);
        var errors = result.Diagnostics
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => diagnostic.ToString())
            .ToArray();

        Assert.True(result.Success, string.Join(Environment.NewLine, errors));
        Assert.True(output.Length > 0);
    }

    [Fact]
    public void EscapesControlCharactersAndUnicodeLineSeparatorsInStringLiterals()
    {
        var manifest = new ApiManifest("1.1", "x", new string('a', 64), "7.2", DateTimeOffset.UnixEpoch,
            new ApiNode("idl", new Dictionary<string, string>(), null, Array.Empty<ApiNode>()),
            Array.Empty<ApiInterface>(), Array.Empty<ApiEnum>(), Array.Empty<ApiStruct>(),
            new[] { new ApiConstant("Control", "wstring", "before\b\f\v\u0001\u2028\u2029after", new Dictionary<string, string>()) },
            Array.Empty<DiscoveryDiagnostic>());

        var generated = CSharpCatalogGenerator.Generate(manifest);

        Assert.Contains("before\\b\\f\\v\\u0001\\u2028\\u2029after", generated);
    }

    [Fact]
    public void EscapesReservedKeywordsInNamespaceSegments()
    {
        var manifest = new ApiManifest("1.1", "x", new string('a', 64), "7.2", DateTimeOffset.UnixEpoch,
            new ApiNode("idl", new Dictionary<string, string>(), null, Array.Empty<ApiNode>()),
            Array.Empty<ApiInterface>(), Array.Empty<ApiEnum>(), Array.Empty<ApiStruct>(),
            Array.Empty<ApiConstant>(), Array.Empty<DiscoveryDiagnostic>());

        var generated = CSharpCatalogGenerator.Generate(manifest, "class.namespace");

        Assert.Contains("namespace @class.@namespace;", generated);
    }

    [Fact]
    public void RejectsInvalidNamespace()
    {
        var manifest = new ApiManifest("1.1", "x", new string('a', 64), "7.2", DateTimeOffset.UnixEpoch,
            new ApiNode("idl", new Dictionary<string, string>(), null, Array.Empty<ApiNode>()),
            Array.Empty<ApiInterface>(), Array.Empty<ApiEnum>(), Array.Empty<ApiStruct>(),
            Array.Empty<ApiConstant>(), Array.Empty<DiscoveryDiagnostic>());

        Assert.Throws<ArgumentException>(() => CSharpCatalogGenerator.Generate(manifest, "Bad Namespace"));
    }
}
