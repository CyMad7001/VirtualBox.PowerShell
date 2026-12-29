# Host network interfaces

`VirtualBoxConnection.GetHostNetworkInterfaces()` returns an immutable, release-neutral inventory of host network interfaces reported by VirtualBox. Each entry includes name/short name, stable VirtualBox interface ID, interface type (bridged, host-only or invalid/unknown), network name, DHCP state, IPv4 and IPv6 addressing, network mask/prefix length, hardware address, medium type, interface status and wireless state.

The PowerShell module exposes the inventory through `Get-VBoxHostNetworkInterface`. The command is read-only: it does not create, enable, disable or reconfigure host adapters.

The implementation uses the generated `IHost.NetworkInterfaces` SAFEARRAY and `IHostNetworkInterface` getters for VirtualBox 6.1, 7.0, 7.1 and 7.2. The SAFEARRAY and each returned COM interface are released after the values are copied; no raw COM interface escapes the runtime adapter. Enum numeric values are stable across the four validated release families, and unknown future values are preserved in the release-neutral enum representation.
## Host-only interface lifecycle

VirtualBoxConnection.CreateHostOnlyNetworkInterface() starts host-only adapter creation and returns a VirtualBoxHostOnlyNetworkInterfaceCreation. The result exposes the stable InterfaceId and an owned VirtualBoxProgress. Dispose the result (or its Progress) to wait for completion and release the progress COM object and the returned interface reference.

VirtualBoxConnection.RemoveHostOnlyNetworkInterface(interfaceId) starts removal and returns an owned VirtualBoxProgress; dispose it to wait for completion and release the COM object. The interface identifier must be a non-empty stable VirtualBox ID, not the display name.

The generated COM contracts for IHost.CreateHostOnlyNetworkInterface and IHost.RemoveHostOnlyNetworkInterface have identical signatures in VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24. The runtime uses the matching release interface for the call and a release-neutral progress wrapper for completion. These operations alter host networking and may require elevated operating-system permissions; they are deliberately explicit APIs and are not performed by the read-only inventory command.
