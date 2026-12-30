using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxPowerShellExportContractTests
{
    [Fact]
    public void ManifestAndModuleExportListsStayInSync()
    {
        var moduleRoot = FindModuleRoot();
        var manifest = File.ReadAllText(Path.Combine(moduleRoot, "VirtualBox.PowerShell.psd1"));
        var module = File.ReadAllText(Path.Combine(moduleRoot, "VirtualBox.PowerShell.psm1"));

        var manifestBlock = Regex.Match(
            manifest,
            @"FunctionsToExport\s*=\s*@\((?<body>.*?)\)",
            RegexOptions.Singleline | RegexOptions.CultureInvariant);

        Assert.True(manifestBlock.Success, "The module manifest must declare FunctionsToExport.");

        var manifestFunctions = Regex.Matches(
                manifestBlock.Groups["body"].Value,
                @"['""](?<name>[A-Za-z][A-Za-z0-9-]*)['""]",
                RegexOptions.CultureInvariant)
            .Select(match => match.Groups["name"].Value)
            .ToArray();

        var exportStatement = Regex.Match(
            module,
            @"(?m)^\s*Export-ModuleMember\s+-Function\s+(?<body>.+?)\s*$",
            RegexOptions.CultureInvariant);

        Assert.True(exportStatement.Success, "The module must contain an explicit Export-ModuleMember -Function statement.");

        var moduleExports = exportStatement.Groups["body"].Value
            .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(name => name.Trim().Trim('\'', '"'))
            .Where(name => name.Length > 0)
            .ToArray();

        var declaredFunctions = Regex.Matches(
                module,
                @"(?m)^\s*function\s+(?<name>[A-Za-z][A-Za-z0-9-]*)\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
            .Select(match => match.Groups["name"].Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.NotEmpty(manifestFunctions);
        Assert.Equal(manifestFunctions.Length, manifestFunctions.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(moduleExports.Length, moduleExports.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(
            manifestFunctions.OrderBy(name => name, StringComparer.OrdinalIgnoreCase),
            moduleExports.OrderBy(name => name, StringComparer.OrdinalIgnoreCase));

        foreach (var exportedFunction in moduleExports)
        {
            Assert.Contains(exportedFunction, declaredFunctions);
        }
    }

    [Fact]
    public void HostUsbFinderCommandsAreUniqueAndDelegateToRuntime()
    {
        var module = File.ReadAllText(Path.Combine(FindModuleRoot(), "VirtualBox.PowerShell.psm1"));
        var expected = new[]
        {
            (Name: "Find-VBoxHostUsbDeviceById", Method: "FindHostUsbDeviceById", Argument: "$Id"),
            (Name: "Find-VBoxHostUsbDeviceByAddress", Method: "FindHostUsbDeviceByAddress", Argument: "$Address")
        };

        foreach (var command in expected)
        {
            var declarations = Regex.Matches(module,
                @"(?im)^function\s+" + Regex.Escape(command.Name) + @"\s*\{",
                RegexOptions.CultureInvariant);
            Assert.Single(declarations);
            var start = declarations[0].Index;
            var next = Regex.Match(module.Substring(start + 1), @"(?im)^function\s+[A-Za-z][A-Za-z0-9-]*\s*\{",
                RegexOptions.CultureInvariant);
            var end = next.Success ? start + 1 + next.Index : module.IndexOf("Export-ModuleMember", start, StringComparison.OrdinalIgnoreCase);
            Assert.True(end > start);
            var body = module.Substring(start, end - start);
            Assert.Contains("$Connection." + command.Method + "(" + command.Argument + ")", body);
        }
    }

    [Fact]
    public void HostNetworkFinderCommandsAreUniqueAndDelegateToRuntime()
    {
        var module = File.ReadAllText(Path.Combine(FindModuleRoot(), "VirtualBox.PowerShell.psm1"));
        var expected = new[]
        {
            (Name: "Find-VBoxHostNetworkInterfaceByName", Method: "FindHostNetworkInterfaceByName", Argument: "$Name"),
            (Name: "Find-VBoxHostNetworkInterfaceById", Method: "FindHostNetworkInterfaceById", Argument: "$Id"),
            (Name: "Find-VBoxHostNetworkInterfacesOfType", Method: "FindHostNetworkInterfacesOfType", Argument: "$InterfaceType")
        };

        foreach (var command in expected)
        {
            var declarations = Regex.Matches(module,
                @"(?im)^function\s+" + Regex.Escape(command.Name) + @"\s*\{",
                RegexOptions.CultureInvariant);
            Assert.Single(declarations);
            var start = declarations[0].Index;
            var next = Regex.Match(module.Substring(start + 1), @"(?im)^function\s+[A-Za-z][A-Za-z0-9-]*\s*\{",
                RegexOptions.CultureInvariant);
            var end = next.Success ? start + 1 + next.Index : module.IndexOf("Export-ModuleMember", start, StringComparison.OrdinalIgnoreCase);
            Assert.True(end > start);
            var body = module.Substring(start, end - start);
            Assert.Contains("$Connection." + command.Method + "(" + command.Argument + ")", body);
        }
    }

    [Fact]
    public void HostDriveFinderCommandsAreUniqueAndDelegateToRuntime()
    {
        var module = File.ReadAllText(Path.Combine(FindModuleRoot(), "VirtualBox.PowerShell.psm1"));
        var expected = new[]
        {
            (Name: "Find-VBoxHostDVDDrive", Method: "FindHostDVDDrive"),
            (Name: "Find-VBoxHostFloppyDrive", Method: "FindHostFloppyDrive")
        };

        foreach (var command in expected)
        {
            var declarations = Regex.Matches(module,
                @"(?im)^function\s+" + Regex.Escape(command.Name) + @"\s*\{",
                RegexOptions.CultureInvariant);
            Assert.Single(declarations);
            var start = declarations[0].Index;
            var next = Regex.Match(module.Substring(start + 1), @"(?im)^function\s+[A-Za-z][A-Za-z0-9-]*\s*\{",
                RegexOptions.CultureInvariant);
            var end = next.Success ? start + 1 + next.Index : module.IndexOf("Export-ModuleMember", start, StringComparison.OrdinalIgnoreCase);
            Assert.True(end > start);
            var body = module.Substring(start, end - start);
            Assert.Contains("$Connection." + command.Method + "($Name)", body);
            Assert.Contains("[Parameter(Mandatory=$true)]", body);
        }
    }

    [Fact]
    public void HostAudioDevicePropertyCommandIsUniqueAndDelegatesToRuntime()
    {
        var module = File.ReadAllText(Path.Combine(FindModuleRoot(), "VirtualBox.PowerShell.psm1"));
        const string commandName = "Get-VBoxHostAudioDeviceProperty";
        var declarations = Regex.Matches(module,
            @"(?im)^function\s+" + Regex.Escape(commandName) + @"\s*\{",
            RegexOptions.CultureInvariant);
        Assert.Single(declarations);
        var start = declarations[0].Index;
        var next = Regex.Match(module.Substring(start + 1), @"(?im)^function\s+[A-Za-z][A-Za-z0-9-]*\s*\{",
            RegexOptions.CultureInvariant);
        var end = next.Success ? start + 1 + next.Index : module.IndexOf("Export-ModuleMember", start, StringComparison.OrdinalIgnoreCase);
        Assert.True(end > start);
        var body = module.Substring(start, end - start);
        Assert.Contains("$Connection.GetHostAudioDeviceProperty($DeviceId, $Key)", body);
        Assert.Contains("[Parameter(Mandatory=$true)]", body);
    }

    [Fact]
    public void HostMutationCommandsAreUniqueAndRequireShouldProcess()
    {
        var module = File.ReadAllText(Path.Combine(FindModuleRoot(), "VirtualBox.PowerShell.psm1"));
        var commands = new[]
        {
            "Set-VBoxHostOnlyNetworkInterfaceIPv4",
            "Set-VBoxHostOnlyNetworkInterfaceIPv6",
            "Enable-VBoxHostOnlyNetworkInterfaceDHCP",
            "Invoke-VBoxHostOnlyNetworkInterfaceDHCPRediscovery",
            "New-VBoxHostOnlyNetworkInterface",
            "Remove-VBoxHostOnlyNetworkInterface",
            "Add-VBoxHostUsbDeviceSource",
            "Remove-VBoxHostUsbDeviceSource"
        };

        foreach (var command in commands)
        {
            var declarations = Regex.Matches(
                module,
                @"(?im)^function\s+" + Regex.Escape(command) + @"\s*\{",
                RegexOptions.CultureInvariant);
            Assert.Single(declarations);
            var start = declarations[0].Index;
            var next = Regex.Match(module.Substring(start), @"(?im)^function\s+[A-Za-z][A-Za-z0-9-]*\s*\{", RegexOptions.CultureInvariant);
            var end = next.Success && next.Index > 0 ? start + next.Index : module.IndexOf("Export-ModuleMember", start, StringComparison.OrdinalIgnoreCase);
            Assert.True(end > start);
            var body = module.Substring(start, end - start);
            Assert.Contains("SupportsShouldProcess=$true", body, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("$PSCmdlet.ShouldProcess", body, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void HostUsbDeviceSourceCommandsCallTheMatchingConnectionMethods()
    {
        var module = File.ReadAllText(Path.Combine(FindModuleRoot(), "VirtualBox.PowerShell.psm1"));
        var expected = new[]
        {
            (Name: "Add-VBoxHostUsbDeviceSource", Method: "AddHostUSBDeviceSource"),
            (Name: "Remove-VBoxHostUsbDeviceSource", Method: "RemoveHostUSBDeviceSource")
        };

        foreach (var command in expected)
        {
            var declarations = Regex.Matches(module,
                @"(?im)^function\s+" + Regex.Escape(command.Name) + @"\s*\{",
                RegexOptions.CultureInvariant);
            Assert.Single(declarations);
            var start = declarations[0].Index;
            var next = Regex.Match(module.Substring(start + 1), @"(?im)^function\s+[A-Za-z][A-Za-z0-9-]*\s*\{",
                RegexOptions.CultureInvariant);
            var end = next.Success ? start + 1 + next.Index : module.IndexOf("Export-ModuleMember", start, StringComparison.OrdinalIgnoreCase);
            Assert.True(end > start);
            var body = module.Substring(start, end - start);
            Assert.Contains("$Connection." + command.Method, body);
            Assert.Contains("$PSCmdlet.ShouldProcess", body);
        }
    }

    [Fact]
    public void GuestProcessEnumerationCommandIsUniqueAndUsesRuntimeSnapshot()
    {
        var module = File.ReadAllText(Path.Combine(FindModuleRoot(), "VirtualBox.PowerShell.psm1"));
        const string command = "Get-VBoxGuestProcessId";
        var declarations = Regex.Matches(
            module,
            @"(?im)^function\s+" + Regex.Escape(command) + @"\s*\{",
            RegexOptions.CultureInvariant);
        Assert.Single(declarations);
        var start = declarations[0].Index;
        var next = Regex.Match(module.Substring(start + 1), @"(?im)^function\s+[A-Za-z][A-Za-z0-9-]*\s*\{", RegexOptions.CultureInvariant);
        var end = next.Success ? start + 1 + next.Index : module.IndexOf("Export-ModuleMember", start, StringComparison.OrdinalIgnoreCase);
        Assert.True(end > start);
        var body = module.Substring(start, end - start);
        Assert.Contains("$Session.GetProcessIds()", body, StringComparison.Ordinal);
    }

    [Fact]
    public void RemoteGuestSessionCollectionCommandsAreUniqueAndDelegateToRuntimeSnapshots()
    {
        var module = File.ReadAllText(Path.Combine(FindModuleRoot(), "VirtualBox.PowerShell.psm1"));
        var commands = new[]
        {
            (Name: "Get-VBoxGuestSessionFileHandle", Call: "$Session.GetFileHandles()"),
            (Name: "Get-VBoxGuestSessionDirectoryName", Call: "$Session.GetDirectoryNames()")
        };

        foreach (var command in commands)
        {
            var declarations = Regex.Matches(
                module,
                @"(?im)^function\s+" + Regex.Escape(command.Name) + @"\s*\{",
                RegexOptions.CultureInvariant);
            Assert.Single(declarations);
            var start = declarations[0].Index;
            var next = Regex.Match(module.Substring(start + 1), @"(?im)^function\s+[A-Za-z][A-Za-z0-9-]*\s*\{", RegexOptions.CultureInvariant);
            var end = next.Success ? start + 1 + next.Index : module.IndexOf("Export-ModuleMember", start, StringComparison.OrdinalIgnoreCase);
            Assert.True(end > start);
            Assert.Contains(command.Call, module.Substring(start, end - start), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void GuestDirectoryEventCommandsAreUniqueAndDelegateToRuntimeSubscription()
    {
        var module = File.ReadAllText(Path.Combine(FindModuleRoot(), "VirtualBox.PowerShell.psm1"));
        var commands = new[]
        {
            (Name: "Register-VBoxGuestDirectoryEvent", Call: "$Directory.SubscribeEvents"),
            (Name: "Wait-VBoxGuestDirectoryEvent", Call: "$Subscription.WaitForEvent"),
            (Name: "Unregister-VBoxGuestDirectoryEvent", Call: "$Subscription.Dispose()")
        };

        foreach (var command in commands)
        {
            var declarations = Regex.Matches(module, @"(?im)^function\s+" + Regex.Escape(command.Name) + @"\s*\{", RegexOptions.CultureInvariant);
            Assert.Single(declarations);
            var start = declarations[0].Index;
            var next = Regex.Match(module.Substring(start + 1), @"(?im)^function\s+[A-Za-z][A-Za-z0-9-]*\s*\{", RegexOptions.CultureInvariant);
            var end = next.Success ? start + 1 + next.Index : module.IndexOf("Export-ModuleMember", start, StringComparison.OrdinalIgnoreCase);
            Assert.True(end > start);
            Assert.Contains(command.Call, module.Substring(start, end - start), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void GuestProcessEventCommandsAreUniqueAndDelegateToRuntimeSubscription()
    {
        var module = File.ReadAllText(Path.Combine(FindModuleRoot(), "VirtualBox.PowerShell.psm1"));
        var commands = new[]
        {
            (Name: "Register-VBoxGuestProcessEvent", Call: "$Process.SubscribeEvents"),
            (Name: "Wait-VBoxGuestProcessEvent", Call: "$Subscription.WaitForEvent"),
            (Name: "Unregister-VBoxGuestProcessEvent", Call: "$Subscription.Dispose()")
        };

        foreach (var command in commands)
        {
            var declarations = Regex.Matches(module, @"(?im)^function\s+" + Regex.Escape(command.Name) + @"\s*\{", RegexOptions.CultureInvariant);
            Assert.Single(declarations);
            var start = declarations[0].Index;
            var next = Regex.Match(module.Substring(start + 1), @"(?im)^function\s+[A-Za-z][A-Za-z0-9-]*\s*\{", RegexOptions.CultureInvariant);
            var end = next.Success ? start + 1 + next.Index : module.IndexOf("Export-ModuleMember", start, StringComparison.OrdinalIgnoreCase);
            Assert.True(end > start);
            Assert.Contains(command.Call, module.Substring(start, end - start), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void HostUpdateAgentMetadataCommandIsUniqueAndDelegatesToRuntimeSnapshot()
    {
        var module = File.ReadAllText(Path.Combine(FindModuleRoot(), "VirtualBox.PowerShell.psm1"));
        const string commandName = "Get-VBoxHostUpdateAgentInfo";
        var declarations = Regex.Matches(module, "(?im)^function\\s+" + Regex.Escape(commandName) + "\\s*\\{");
        Assert.Single(declarations);
        var start = declarations[0].Index;
        var next = Regex.Match(module.Substring(start + 1), "(?im)^function\\s+[A-Za-z][A-Za-z0-9-]*\\s*\\{");
        var end = next.Success ? start + 1 + next.Index : module.IndexOf("Export-ModuleMember", start, StringComparison.OrdinalIgnoreCase);
        Assert.True(end > start);
        var body = module.Substring(start, end - start);
        Assert.Contains("[VirtualBox.Runtime.VirtualBoxHostUpdateAgentKind]$Kind", body);
        Assert.Contains("[VirtualBox.Runtime.VirtualBoxHostUpdateAgentExtensions]::GetHostUpdateAgentInfo($Connection, $Kind)", body);
    }

    [Fact]
    public void HostUpdateAgentOperationCommandIsUniqueAndUsesShouldProcess()
    {
        var module = File.ReadAllText(Path.Combine(FindModuleRoot(), "VirtualBox.PowerShell.psm1"));
        const string commandName = "Invoke-VBoxHostUpdateAgentOperation";
        var declarations = Regex.Matches(module, "(?im)^function\\s+" + Regex.Escape(commandName) + "\\s*\\{");
        Assert.Single(declarations);
        var start = declarations[0].Index;
        var next = Regex.Match(module.Substring(start + 1), "(?im)^function\\s+[A-Za-z][A-Za-z0-9-]*\\s*\\{");
        var end = next.Success ? start + 1 + next.Index : module.IndexOf("Export-ModuleMember", start, StringComparison.OrdinalIgnoreCase);
        var body = module.Substring(start, end - start);
        Assert.Contains("SupportsShouldProcess=$true", body);
        Assert.Contains("ValidateSet('CheckFor','Download','Install','Rollback')", body);
        Assert.Contains("[VirtualBox.Runtime.VirtualBoxHostUpdateAgentExtensions]::InstallHostUpdates($Connection, $Kind)", body);
    }

    [Fact]
    public void HostUpdateAgentSettingCommandIsUniqueAndUsesShouldProcessParameterSets()
    {
        var module = File.ReadAllText(Path.Combine(FindModuleRoot(), "VirtualBox.PowerShell.psm1"));
        const string commandName = "Set-VBoxHostUpdateAgent";
        var declarations = Regex.Matches(module, "(?im)^function\\s+" + Regex.Escape(commandName) + "\\s*\\{");
        Assert.Single(declarations);
        var start = declarations[0].Index;
        var next = Regex.Match(module.Substring(start + 1), "(?im)^function\\s+[A-Za-z][A-Za-z0-9-]*\\s*\\{");
        var end = next.Success ? start + 1 + next.Index : module.IndexOf("Export-ModuleMember", start, StringComparison.OrdinalIgnoreCase);
        var body = module.Substring(start, end - start);
        Assert.Contains("SupportsShouldProcess=$true", body);
        Assert.Contains("ParameterSetName='Enabled'", body);
        Assert.Contains("ParameterSetName='CheckFrequency'", body);
        Assert.Contains("ParameterSetName='Channel'", body);
        Assert.Contains("ParameterSetName='RepositoryUrl'", body);
        Assert.Contains("::SetHostUpdateAgentRepositoryUrl($Connection, $Kind, $RepositoryUrl)", body);
    }

    private static string FindModuleRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "module", "VirtualBox.PowerShell");
            if (File.Exists(Path.Combine(candidate, "VirtualBox.PowerShell.psd1")) &&
                File.Exists(Path.Combine(candidate, "VirtualBox.PowerShell.psm1")))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException(
            "Could not locate module/VirtualBox.PowerShell from the test output directory.");
    }
}
