# DHCP server inventory

`VirtualBoxConnection.GetDhcpServers()` returns immutable, release-neutral snapshots of the DHCP servers registered with the connected VirtualBox service. The PowerShell equivalent is `Get-VBoxDHCPServer`.

Each snapshot exposes `NetworkName`, `Enabled`, `IPAddress`, `NetworkMask`, `LowerIP`, and `UpperIP`. Values are read from the `IVirtualBox.DHCPServers` SAFEARRAY and each `IDHCPServer` interface. The runtime releases the SAFEARRAY and every returned COM interface after copying values into managed objects; callers do not retain COM references.

The inventory surface is verified against the generated COM contracts for VirtualBox 6.1.4, 7.0.6, 7.1.8, and 7.2.24. This initial slice is read-only; configuration and lifecycle operations will be added separately with explicit PowerShell confirmation semantics.


## Updating a server

`VirtualBoxConnection.SetDhcpServerEnabled(networkName, enabled)` changes the
server's `Enabled` property. `SetDhcpServerConfiguration(networkName, ipAddress,
networkMask, lowerIP, upperIP)` updates the IPv4 server address, subnet mask and
lease range through `IDHCPServer.SetConfiguration`.

The PowerShell `Set-VBoxDHCPServer` cmdlet supports `-Enabled` independently or
all four address parameters together. Configuration updates are all-or-nothing at
the cmdlet boundary: provide `-IPAddress`, `-NetworkMask`, `-LowerIP`, and
`-UpperIP` together. The cmdlet supports `-WhatIf` and `-Confirm`; use `-WhatIf`
to preview a change.

```powershell
Set-VBoxDHCPServer -NetworkName 'HostInterfaceNetworking-VirtualBox Host-Only Ethernet Adapter' -Enabled $true -WhatIf
Set-VBoxDHCPServer -NetworkName 'HostOnlyNetwork' -IPAddress '192.168.56.1' -NetworkMask '255.255.255.0' -LowerIP '192.168.56.100' -UpperIP '192.168.56.200' -WhatIf
```

The runtime resolves `IDHCPServer` through the active release's `IVirtualBox`
interface. The `FindDHCPServerByNetworkName`, `Enabled`, and `SetConfiguration`
COM signatures were verified against the generated 6.1.4, 7.0.6, 7.1.8, and
7.2.24 release contracts. COM references are released after each operation.


## DHCP server lifecycle

The runtime also supports creating and removing DHCP servers and invoking the
server lifecycle methods. The PowerShell cmdlets are `New-VBoxDHCPServer`,
`Remove-VBoxDHCPServer`, `Start-VBoxDHCPServer`, `Stop-VBoxDHCPServer`, and
`Restart-VBoxDHCPServer`. Each mutating cmdlet supports `-WhatIf` and `-Confirm`.

```powershell
New-VBoxDHCPServer -NetworkName 'HostOnlyNetwork' -WhatIf
Set-VBoxDHCPServer -NetworkName 'HostOnlyNetwork' -Enabled $true -WhatIf
Start-VBoxDHCPServer -NetworkName 'HostOnlyNetwork' -TrunkName 'vboxnet0' -TrunkType 'netflt' -WhatIf
Stop-VBoxDHCPServer -NetworkName 'HostOnlyNetwork' -WhatIf
Restart-VBoxDHCPServer -NetworkName 'HostOnlyNetwork' -WhatIf
Remove-VBoxDHCPServer -NetworkName 'HostOnlyNetwork' -WhatIf
```

`Start-VBoxDHCPServer` requires the VirtualBox trunk name and trunk type; these
are passed to the COM `IDHCPServer.Start` method without guessing defaults.
`CreateDHCPServer`, `FindDHCPServerByNetworkName`, and `RemoveDHCPServer` use the
root `IVirtualBox` interface. Their generated signatures, together with
`IDHCPServer.Start`, `Stop`, and `Restart`, match in the 6.1.4, 7.0.6, 7.1.8,
and 7.2.24 generated COM contracts.


## NAT network inventory

`VirtualBoxConnection.GetNatNetworks()` and `Get-VBoxNATNetwork` expose a
read-only snapshot of each configured NAT network: name, enabled state, IPv4
network and gateway, IPv6 enabled state and prefix, and default IPv6 route
advertisement. The `IVirtualBox.NATNetworks` SAFEARRAY and `INATNetwork` property
signatures were verified in all four generated release contracts (6.1.4, 7.0.6,
7.1.8, and 7.2.24). Returned COM interfaces and BSTR values are released after
copying their values into managed immutable objects.

```powershell
Get-VBoxNATNetwork | Format-Table NetworkName, Enabled, Network, Gateway, IPv6Enabled
```
