using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComTypeValidationGateTests
{
    [Fact]
    public void ComDiscoveryReport_ExposesTheExplicitTypeValidationResult()
    {
        Assert.Equal(typeof(ComTypeValidationResult),
            typeof(ComDiscoveryReport).GetProperty(nameof(ComDiscoveryReport.TypeValidation))?.PropertyType);
    }

    [Fact]
    public void Evaluate_AllowsIndexWithOnlyWarnings()
    {
        var index = new ApiTypeIndex("1.0", "7.2",
            new Dictionary<string, ApiTypeSymbol>(), new Dictionary<string, ApiTypeSymbol>(),
            Array.Empty<ApiTypeReference>(),
            new[] { new DiscoveryDiagnostic("XIDL104", "Warning", "Unknown external type.") });

        var result = ComTypeValidationGate.Evaluate(index);

        Assert.True(result.IsEligible);
        Assert.Empty(result.BlockingDiagnostics);
    }

    [Fact]
    public void Evaluate_BlocksMalformedDeclarationsAndTypedefCycles()
    {
        var index = new ApiTypeIndex("1.0", "7.2",
            new Dictionary<string, ApiTypeSymbol>(), new Dictionary<string, ApiTypeSymbol>(),
            Array.Empty<ApiTypeReference>(),
            new[]
            {
                new DiscoveryDiagnostic("XIDL101", "Error", "Duplicate declaration."),
                new DiscoveryDiagnostic("XIDL102", "Error", "Malformed UUID."),
                new DiscoveryDiagnostic("XIDL106", "Error", "Malformed typedef."),
                new DiscoveryDiagnostic("XIDL107", "Error", "Typedef cycle.")
            });

        var result = ComTypeValidationGate.Evaluate(index);

        Assert.False(result.IsEligible);
        Assert.Equal(new[] { "XIDL101", "XIDL102", "XIDL106", "XIDL107" },
            result.BlockingDiagnostics.Select(x => x.Code));
    }
}
