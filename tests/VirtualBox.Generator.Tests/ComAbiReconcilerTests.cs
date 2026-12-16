using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComAbiReconcilerTests
{
    [Fact]
    public void AcceptsMatchingObservedComSignature()
    {
        var result = ComAbiReconciler.Reconcile(
            Method(ApiParameterDirection.In, ApiParameterDirection.Out),
            new ComMethodEvidence(
                "01234567-89ab-cdef-0123-456789abcdef", "GetValue", 7, true,
                new[]
                {
                    new ComParameterEvidence(ComParameterDirection.In),
                    new ComParameterEvidence(ComParameterDirection.Out)
                }, 1));

        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ReportsInvalidGuidSlotAndHresultProjection()
    {
        var result = ComAbiReconciler.Reconcile(
            Method(),
            new ComMethodEvidence("not-a-guid", "GetValue", 2, false,
                Array.Empty<ComParameterEvidence>()));

        Assert.False(result.IsCompatible);
        Assert.Contains(result.Diagnostics, x => x.Code == "COM301");
        Assert.Contains(result.Diagnostics, x => x.Code == "COM302");
        Assert.Contains(result.Diagnostics, x => x.Code == "COM304");
    }

    [Fact]
    public void ReportsParameterCountAndDirectionMismatches()
    {
        var result = ComAbiReconciler.Reconcile(
            Method(ApiParameterDirection.In, ApiParameterDirection.Out),
            new ComMethodEvidence(
                "01234567-89ab-cdef-0123-456789abcdef", "GetValue", 5, true,
                new[] { new ComParameterEvidence(ComParameterDirection.Out) }));

        Assert.Contains(result.Diagnostics, x => x.Code == "COM305");
        Assert.Contains(result.Diagnostics, x => x.Code == "COM306");
    }

    [Fact]
    public void RejectsInputOnlyRetvalParameter()
    {
        var result = ComAbiReconciler.Reconcile(
            Method(),
            new ComMethodEvidence(
                "01234567-89ab-cdef-0123-456789abcdef", "GetValue", 3, true,
                new[] { new ComParameterEvidence(ComParameterDirection.In) }, 0));

        Assert.Contains(result.Diagnostics, x => x.Code == "COM308");
    }

    private static ApiMethodAbi Method(params ApiParameterDirection[] directions)
    {
        var parameters = directions.Select((direction, index) =>
            new ApiParameterAbi("p" + index,
                new ResolvedApiType("long", ApiTypeKind.Primitive, "int", null, null),
                direction, null, false, 0, null)).ToArray();

        return new ApiMethodAbi("GetValue",
            new ResolvedApiType("void", ApiTypeKind.Primitive, "void", null, null),
            parameters, Array.Empty<DiscoveryDiagnostic>());
    }
}
