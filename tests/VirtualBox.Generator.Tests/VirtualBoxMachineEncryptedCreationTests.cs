using System;
using System.IO;
using System.Security;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineEncryptedCreationTests
{
    [RealVirtualBoxIntegrationFact]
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

        try
        {
            using var machine = connection.CreateMachine(options);
            Assert.Equal(machineName, machine.Name);
            Assert.False(string.IsNullOrWhiteSpace(machine.Id));
            Assert.Equal(settingsFile, machine.SettingsFilePath);
        }
        catch (VirtualBoxComException exception) when (
            exception.HResult == unchecked((int)0x80BB0001) &&
            exception.Message.Contains("cryptographic support module", StringComparison.OrdinalIgnoreCase))
        {
            throw Xunit.Sdk.SkipException.ForSkip("The installed VirtualBox release has no extension pack providing a cryptographic support module; encrypted VM creation cannot be exercised on this runner.");
        }
    }
}
