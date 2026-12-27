@{
    RootModule = 'VirtualBox.PowerShell.psm1'
    ModuleVersion = '0.1.0'
    GUID = 'e59eacb8-8b5a-4c32-a8a7-bf4dbb02d8f1'
    Author = 'VirtualBox.PowerShell contributors'
    CompanyName = 'Community'
    Copyright = '(c) VirtualBox.PowerShell contributors'
    Description = 'PowerShell management module for Oracle VirtualBox on Windows, backed by versioned COM interop.'
    PowerShellVersion = '5.1'
    CompatiblePSEditions = @('Desktop', 'Core')
    FunctionsToExport = @(
        'Connect-VirtualBox',
        'Disconnect-VirtualBox',
        'Get-VBoxVersion',
        'Get-VBoxComInterface',
        'Get-VBoxNetworkAdapter',
        'Get-VBoxNetworkAdapterInterface',
        'Get-VBoxMachine',
        'Get-VBoxStorageController',
        'Get-VBoxStorageControllerInterface',
        'Add-VBoxStorageController',
        'Remove-VBoxStorageController',
        'Set-VBoxStorageControllerPortCount',
        'Set-VBoxStorageControllerType',
        'Set-VBoxStorageControllerUseHostIOCache',
        'Set-VBoxStorageControllerBootable',
        'Get-VBoxMediumAttachment',
        'Open-VBoxMedium',
        'New-VBoxMedium',
        'Get-VBoxMedium',
        'Get-VBoxRegisteredMedium',
        'ConvertTo-VBoxComInterface',
        'Close-VBoxMedium',
        'Add-VBoxMediumAttachment',
        'Remove-VBoxMediumAttachment',
        'Get-VBoxMachineSummary',
        'Get-VBoxMachineAcpiStatus',
        'Get-VBoxMachineConfiguration',
        'New-VBoxMachine',
        'Open-VBoxMachine',
        'Register-VBoxMachine',
        'Set-VBoxMachine',
        'Remove-VBoxMachine',
        'Get-VBoxMachineExtraData',
        'Set-VBoxMachineExtraData',
        'Get-VBoxMachineGroups',
        'Get-VBoxCurrentSnapshot',
        'Get-VBoxDHCPServer',
        'Set-VBoxDHCPServer',
        'New-VBoxDHCPServer',
        'Remove-VBoxDHCPServer',
        'Start-VBoxDHCPServer',
        'Stop-VBoxDHCPServer',
        'Restart-VBoxDHCPServer',
        'Get-VBoxNATNetwork',
        'Get-VBoxSnapshot',
        'Restore-VBoxSnapshot',
        'Get-VBoxHostUsbDevice',
        'Get-VBoxHostNetworkInterface',
        'Get-VBoxMachineGuestProperty',
        'Get-VBoxMachineSharedFolder',
        'Add-VBoxMachineSharedFolder',
        'Remove-VBoxMachineSharedFolder',
        'Get-VBoxMachineUsbController',
        'Add-VBoxMachineUsbController',
        'Get-VBoxMachineUsbControllerInterface',
        'Get-VBoxMachineUsbControllerCount',
        'Remove-VBoxMachineUsbController',
        'Get-VBoxMachineUsbDeviceFilter',
        'Add-VBoxMachineUsbDeviceFilter',
        'Set-VBoxMachineUsbDeviceFilter',
        'Remove-VBoxMachineUsbDeviceFilter',
        'Get-VBoxHostUsbDeviceFilter',
        'Add-VBoxHostUsbDeviceFilter',
        'Set-VBoxHostUsbDeviceFilter',
        'Remove-VBoxHostUsbDeviceFilter',
        'Get-VBoxMachineNetworkAdapter',
        'Set-VBoxMachineNetworkAdapter',
        'Get-VBoxMachineNetworkAdapterProperty',
        'Set-VBoxMachineNetworkAdapterProperty',
        'Get-VBoxMachineNetworkAdapterNatEngine',
        'Set-VBoxMachineNetworkAdapterNatEngine',
        'Add-VBoxMachineNetworkAdapterNatRedirect',
        'Remove-VBoxMachineNetworkAdapterNatRedirect',
        'Get-VBoxMachineGuestProperties',
        'Set-VBoxMachineGuestProperty',
        'Remove-VBoxMachineGuestProperty',
        'Get-VBoxHost',
        'Get-VBoxSystemProperties',
        'Get-VBoxHostInfo',
        'Get-VBoxSystemPropertiesInfo',
        'Start-VBoxMachine',
        'Stop-VBoxMachine',
        'Suspend-VBoxMachine',
        'Resume-VBoxMachine',
        'Reset-VBoxMachine',
        'Send-VBoxPowerButton',
        'Send-VBoxSleepButton',
        'Save-VBoxMachineState',
        'New-VBoxSnapshot',
        'Remove-VBoxSnapshot',
        'Wait-VBoxOperation',
        'Move-VBoxMedium',
        'Compact-VBoxMedium',
        'Resize-VBoxMedium',
        'Remove-VBoxMediumStorage',
        'New-VBoxMediumStorage',
        'New-VBoxDifferencingMediumStorage',
        'Merge-VBoxMedium',
        'Copy-VBoxMedium',
        'Copy-VBoxMediumBase',
        'Resize-VBoxMediumClone',
        'Lock-VBoxMediumRead',
        'Lock-VBoxMediumWrite',
        'Unlock-VBoxMedium'
    )
    CmdletsToExport = @()
    VariablesToExport = @()
    AliasesToExport = @()
    PrivateData = @{
        PSData = @{
            Tags = @('VirtualBox', 'Hypervisor', 'VM', 'COM', 'Automation')
            LicenseUri = 'https://github.com/CyMad7001/VirtualBox.PowerShell/blob/feature/v0.1/LICENSE'
            ProjectUri = 'https://github.com/CyMad7001/VirtualBox.PowerShell'
            ReleaseNotes = 'Adds version-neutral machine creation, password-aware machine opening, registration, configuration updates and removal with explicit media-cleanup policies, alongside machine configuration, extra-data, group and snapshot metadata, host/system-property access, storage metadata, summaries and VM execution controls.'
        }
    }
}
