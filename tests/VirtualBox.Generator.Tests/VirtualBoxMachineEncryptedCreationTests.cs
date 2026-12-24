using System;
using System.IO;
using System.Security;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineEncryptedCreationTests
{
    [RealVirtualBoxIntegrationFact]
    public void RejectsEncryptedMachineCreationOnVirtualBox61()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));
        if (!apiVersion!.StartsWith("6.1", StringComparison.OrdinalIgnoreCase))
            return;

        using var connection = VirtualBoxConnection.Connect(apiVersion);
        using var password = new SecureString();
        password.AppendChar('x');
        var options = new VirtualBoxMachineCreateOptions(
            "UnsupportedEncryptedVm", "Other_64",
            encryptionCipher: "AES-256",
            encryptionPasswordId: "VirtualBox.PowerShell.Integration",
            encryptionPassword: password);
        Assert.Throws<NotSupportedException>(() => connection.CreateMachine(options));
    }

    [RealVirtualBoxEncryptionIntegrationFact]
    public void CreatesEncryptedMachineWithSecurePasswordOnVirtualBox70AndLater()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        using var password = new SecureString();
        const string passwordText = "VirtualBox.PowerShell.Integration.Secret";
        foreach (var character in passwordText)
            password.AppendChar(character);
        password.MakeReadOnly();

        var machineName = "VirtualBox.PowerShell.EncryptedCreate." + Guid.NewGuid().ToString("N");
        var settingsFile = Path.Combine(Path.GetTempPath(), machineName + ".vbox");
        var options = new VirtualBoxMachineCreateOptions(
            machineName,
            "Other_64",
            settingsFile,
            encryptionCipher: "AES-256",
            encryptionPasswordId: "VirtualBox.PowerShell.Integration",
            encryptionPassword: password);

        if (apiVersion!.StartsWith("6.1", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Throws<NotSupportedException>(() => connection.CreateMachine(options));
            return;
        }

        using var machine = connection.CreateMachine(options);
        Assert.Equal(machineName, machine.Name);
        Assert.False(string.IsNullOrWhiteSpace(machine.Id));
        Assert.Equal(settingsFile, machine.SettingsFilePath);
    }
}
