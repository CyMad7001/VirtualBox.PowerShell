using System.Text.Json;
using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComTypeLibraryEvidenceReaderTests
{
    [Fact]
    public void Read_DeserializesVariableKindAndTypeFields()
    {
        var path = WriteInventory("VAR_CONST", "VT_INT");
        try
        {
            var evidence = ComTypeLibraryEvidenceReader.Read(path);
            var variable = Assert.Single(Assert.Single(evidence.Types).Variables!);

            Assert.Equal("VAR_CONST", variable.VariableKind);
            Assert.Equal("VT_INT", variable.Type);
            Assert.Equal("VT_INT", variable.TypeDescriptor!.VarType);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Read_RejectsVariableRecordsMissingAbiFields()
    {
        var path = WriteInventory(null, null);
        try
        {
            var error = Assert.Throws<InvalidDataException>(() => ComTypeLibraryEvidenceReader.Read(path));
            Assert.Contains("incomplete structured type or function ABI evidence", error.Message);
        }
        finally { File.Delete(path); }
    }

    private static string WriteInventory(string? variableKind, string? type)
    {
        var inventory = new
        {
            schemaVersion = "1.4",
            library = new { guid = Guid.NewGuid(), majorVersion = 1, minorVersion = 3, lcid = 0, systemKind = "SYS_WIN64" },
            types = new[]
            {
                new
                {
                    name = "TState", guid = Guid.NewGuid(), typeKind = "TKIND_ENUM", typeFlags = "0",
                    implementedInterfaces = Array.Empty<object>(), functions = Array.Empty<object>(),
                    variables = new[]
                    {
                        new
                        {
                            name = "Ready", memberId = 0, variableKind, type, flags = "0",
                            typeDescriptor = new { kind = "Scalar", varType = "VT_INT" }, constantValue = "1"
                        }
                    },
                    isDualInterface = false, instanceSizeBytes = 4, alignmentBytes = 4
                }
            }
        };
        var path = Path.GetTempFileName();
        File.WriteAllText(path, JsonSerializer.Serialize(inventory));
        return path;
    }
}
