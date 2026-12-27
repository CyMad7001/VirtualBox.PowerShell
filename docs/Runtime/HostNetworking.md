# Host network interfaces

`VirtualBoxConnection.GetHostNetworkInterfaces()` returns an immutable, release-neutral inventory of host network interfaces reported by VirtualBox. Each entry includes name/short name, stable VirtualBox interface ID, interface type (bridged, host-only or invalid/unknown), network name, DHCP state, IPv4 and IPv6 addressing, network mask/prefix length, hardware address, medium type, interface status and wireless state.

The PowerShell module exposes the inventory through `Get-VBoxHostNetworkInterface`. The command is read-only: it does not create, enable, disable or reconfigure host adapters.

The implementation uses the generated `IHost.NetworkInterfaces` SAFEARRAY and `IHostNetworkInterface` getters for VirtualBox 6.1, 7.0, 7.1 and 7.2. The SAFEARRAY and each returned COM interface are released after the values are copied; no raw COM interface escapes the runtime adapter. Enum numeric values are stable across the four validated release families, and unknown future values are preserved in the release-neutral enum representation.
