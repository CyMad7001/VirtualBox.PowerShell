# DHCP server inventory

`VirtualBoxConnection.GetDhcpServers()` returns immutable, release-neutral snapshots of the DHCP servers registered with the connected VirtualBox service. The PowerShell equivalent is `Get-VBoxDHCPServer`.

Each snapshot exposes `NetworkName`, `Enabled`, `IPAddress`, `NetworkMask`, `LowerIP`, and `UpperIP`. Values are read from the `IVirtualBox.DHCPServers` SAFEARRAY and each `IDHCPServer` interface. The runtime releases the SAFEARRAY and every returned COM interface after copying values into managed objects; callers do not retain COM references.

The inventory surface is verified against the generated COM contracts for VirtualBox 6.1.4, 7.0.6, 7.1.8, and 7.2.24. This initial slice is read-only; configuration and lifecycle operations will be added separately with explicit PowerShell confirmation semantics.
