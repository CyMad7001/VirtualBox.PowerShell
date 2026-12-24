using System;
using Xunit;

namespace VirtualBox.Generator.Tests;

/// <summary>Runs encrypted VM integration only when the real-runtime harness detects an extension pack.</summary>
public sealed class RealVirtualBoxEncryptionIntegrationFactAttribute : FactAttribute
{
    public RealVirtualBoxEncryptionIntegrationFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("VBOX_RUN_REAL_COM_INTEGRATION") != "1")
        {
            Skip = "Runs only in the opt-in Windows workflow with VirtualBox installed.";
            return;
        }

        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        if (!string.IsNullOrWhiteSpace(apiVersion) &&
            apiVersion.StartsWith("6.1", StringComparison.OrdinalIgnoreCase))
        {
            Skip = "VirtualBox 6.1 does not expose encrypted CreateMachine; a separate integration test verifies the explicit rejection.";
            return;
        }

        if (Environment.GetEnvironmentVariable("VBOX_RUN_ENCRYPTION_INTEGRATION") != "1")
            Skip = "The real-runtime harness found no installed VirtualBox extension pack; encrypted VM creation is skipped as an unavailable prerequisite.";
    }
}
