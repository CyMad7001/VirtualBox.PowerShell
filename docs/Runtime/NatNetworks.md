# NAT networks

The runtime provides release-aware NAT network inventory and lifecycle operations.

## Inventory

`VirtualBoxConnection.GetNatNetworks()` returns immutable `VirtualBoxNatNetwork` values with network name, enabled state, IPv4 network and gateway, IPv6 enabled state and prefix, and default IPv6 route advertisement. `Get-VBoxNATNetwork` exposes the same snapshot in PowerShell.

## Lifecycle and configuration

`CreateNatNetwork`, `RemoveNatNetwork`, `StartNatNetwork`, and `StopNatNetwork` manage the network lifecycle. `SetNatNetworkConfiguration` changes only supplied values; null values leave the corresponding setting unchanged. Supported settings are enabled, IPv4 network, IPv6 enabled, IPv6 prefix, default IPv6 route advertisement, and DHCP server requirement.

PowerShell cmdlets `New-VBoxNATNetwork`, `Remove-VBoxNATNetwork`, `Set-VBoxNATNetwork`, `Start-VBoxNATNetwork`, and `Stop-VBoxNATNetwork` support `-WhatIf` and `-Confirm`.

```powershell
Get-VBoxNATNetwork
New-VBoxNATNetwork -NetworkName 'NatNetwork' -WhatIf
Set-VBoxNATNetwork -NetworkName 'NatNetwork' -Enabled $true -Network '10.0.2.0/24' -NeedDhcpServer $true -WhatIf
Start-VBoxNATNetwork -NetworkName 'NatNetwork' -WhatIf
Stop-VBoxNATNetwork -NetworkName 'NatNetwork' -WhatIf
Remove-VBoxNATNetwork -NetworkName 'NatNetwork' -WhatIf
```

The `IVirtualBox.NATNetworks`, `CreateNATNetwork`, `FindNATNetworkByName`, and `RemoveNATNetwork` members and the `INATNetwork` properties/methods used by this implementation have matching signatures in the generated VirtualBox 6.1.4, 7.0.6, 7.1.8, and 7.2.24 contracts. SAFEARRAYs, BSTR values, and COM references are released after use.
