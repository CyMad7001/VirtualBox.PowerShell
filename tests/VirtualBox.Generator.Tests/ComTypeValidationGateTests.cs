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
        Assert.Equal(typeof(ComCoclassReconciliation),
            typeof(ComDiscoveryReport).GetProperty(nameof(ComDiscoveryReport.CoclassReconciliation))?.PropertyType);
    }

    [Fact]
    public void Evaluate_AllowsIndexWithOnlyNonTypeWarnings()
    {
        var index = new ApiTypeIndex("1.0", "7.2",
            new Dictionary<string, ApiTypeSymbol>(), new Dictionary<string, ApiTypeSymbol>(),
            Array.Empty<ApiTypeReference>(),
            new[] { new DiscoveryDiagnostic("XIDL110", "warning", "Non-blocking discovery note.") });

        var result = ComTypeValidationGate.Evaluate(index);

        Assert.True(result.IsEligible);
        Assert.Empty(result.BlockingDiagnostics);
    }

    [Fact]
    public void Evaluate_BlocksUnresolvedTypeReferencesEvenWhenReportedAsWarnings()
    {
        var index = new ApiTypeIndex("1.0", "7.2",
            new Dictionary<string, ApiTypeSymbol>(), new Dictionary<string, ApiTypeSymbol>(),
            Array.Empty<ApiTypeReference>(),
            [new DiscoveryDiagnostic("XIDL104", "Warning", "Unknown interface member type.")]);

        var result = ComTypeValidationGate.Evaluate(index);

        Assert.False(result.IsEligible);
        Assert.Contains(result.BlockingDiagnostics, diagnostic => diagnostic.Code == "XIDL104");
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

    [Fact]
    public void Evaluate_FailsClosedForUnrecognisedDiagnosticSeverity()
    {
        var index = new ApiTypeIndex("1.0", "7.2",
            new Dictionary<string, ApiTypeSymbol>(), new Dictionary<string, ApiTypeSymbol>(),
            Array.Empty<ApiTypeReference>(),
            new[] { new DiscoveryDiagnostic("XIDL999", "Fatal", "Unrecognised diagnostic severity.") });

        var result = ComTypeValidationGate.Evaluate(index);

        Assert.False(result.IsEligible);
        Assert.Single(result.BlockingDiagnostics);
        Assert.Equal("XIDL999", result.BlockingDiagnostics[0].Code);
    }
}
