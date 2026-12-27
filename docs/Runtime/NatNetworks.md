# NAT networks

The runtime exposes a read-only, release-neutral snapshot of configured VirtualBox NAT networks.

## Inventory

`VirtualBoxConnection.GetNatNetworks()` returns immutable `VirtualBoxNatNetwork` values containing:

- Network name and enabled state
- IPv4 network and gateway
- IPv6 enabled state and prefix
- Default IPv6 route advertisement setting

PowerShell users can enumerate these values with `Get-VBoxNATNetwork`:

```powershell
Get-VBoxNATNetwork | Format-Table NetworkName, Enabled, Network, Gateway, IPv6Enabled
```

The implementation reads the `IVirtualBox.NATNetworks` SAFEARRAY and the listed `INATNetwork` getters. Their generated COM signatures are verified for VirtualBox 6.1.4, 7.0.6, 7.1.8, and 7.2.24. SAFEARRAYs, interface references, and owned BSTR values are released after copying data into managed immutable objects.
