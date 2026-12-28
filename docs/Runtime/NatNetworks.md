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


## NAT port forwarding

`AddNatPortForwardRule` and `RemoveNatPortForwardRule` manage IPv4 and IPv6 rules.
`VirtualBoxNatProtocol` maps the official VirtualBox enum values (`Udp = 0`,
`Tcp = 1`). PowerShell exposes `Add-VBoxNATPortForwardRule` and
`Remove-VBoxNATPortForwardRule`, both with `-WhatIf` and `-Confirm`.

```powershell
Add-VBoxNATPortForwardRule -NetworkName 'NatNetwork' -RuleName 'web' -Protocol TCP -HostPort 8080 -GuestIP '10.0.2.15' -GuestPort 80 -WhatIf
Remove-VBoxNATPortForwardRule -NetworkName 'NatNetwork' -RuleName 'web' -WhatIf
```

The generated `INATNetwork.AddPortForwardRule` and `RemovePortForwardRule`
signatures and `NATProtocol` enum values are consistent across all four supported
release contracts. Empty host/guest IP strings are preserved to allow VirtualBox
default binding behavior; rule names and network names are required.


## Port-forward rule inventory

`GetNatPortForwardRules(networkName)` reads both `INATNetwork.PortForwardRules4` and `PortForwardRules6` and returns immutable `VirtualBoxNatPortForwardRule` snapshots. `Get-VBoxNATPortForwardRule -NetworkName` exposes the structured rule name, protocol, address family, host/guest addresses and ports; use `-IPv6` to restrict the output to IPv6 rules. The parser respects bracketed IPv6 literals and retains the original VirtualBox rule string in `RawRule`.

The two properties are documented `SAFEARRAY(wstring)` values with records formatted as `name:protocol:[host IP]:host port:[guest IP]:guest port`. The generated COM getters are present in VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24. Returned SAFEARRAYs and COM interfaces are released after the snapshot is created.

```powershell
Get-VBoxNATPortForwardRule -NetworkName 'NatNetwork'
Get-VBoxNATPortForwardRule -NetworkName 'NatNetwork' -IPv6
```
