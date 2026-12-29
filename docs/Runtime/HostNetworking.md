# Host network interfaces

`VirtualBoxConnection.GetHostNetworkInterfaces()` returns an immutable, release-neutral inventory of host network interfaces reported by VirtualBox. Each entry includes name/short name, stable VirtualBox interface ID, interface type (bridged, host-only or invalid/unknown), network name, DHCP state, IPv4 and IPv6 addressing, network mask/prefix length, hardware address, medium type, interface status and wireless state.

The PowerShell module exposes the inventory through `Get-VBoxHostNetworkInterface`. The command is read-only: it does not create, enable, disable or reconfigure host adapters.

The implementation uses the generated `IHost.NetworkInterfaces` SAFEARRAY and `IHostNetworkInterface` getters for VirtualBox 6.1, 7.0, 7.1 and 7.2. The SAFEARRAY and each returned COM interface are released after the values are copied; no raw COM interface escapes the runtime adapter. Enum numeric values are stable across the four validated release families, and unknown future values are preserved in the release-neutral enum representation.

## Host-only interface lifecycle

`VirtualBoxConnection.CreateHostOnlyNetworkInterface()` starts host-only adapter creation and returns a `VirtualBoxHostOnlyNetworkInterfaceCreation`. The result exposes the stable `InterfaceId` and an owned `VirtualBoxProgress`. Dispose the result (or its `Progress`) to wait for completion and release the progress COM object and the returned interface reference.

`VirtualBoxConnection.RemoveHostOnlyNetworkInterface(interfaceId)` starts removal and returns an owned `VirtualBoxProgress`; dispose it to wait for completion and release the COM object. The interface identifier must be a non-empty stable VirtualBox ID, not the display name.

`VirtualBoxConnection.SetHostOnlyNetworkInterfaceIPv4(interfaceId, ipAddress, networkMask)` assigns a static IPv4 address and mask to an existing host-only adapter. It resolves the adapter by its stable VirtualBox ID, verifies that the target is a host-only interface, and then calls the release-specific `IHostNetworkInterface.EnableStaticIPConfig` method. The operation is synchronous and may require elevated operating-system permissions. It does not implicitly alter DHCP server configuration.

The generated COM contracts for `IHost.CreateHostOnlyNetworkInterface`, `IHost.RemoveHostOnlyNetworkInterface`, and `IHostNetworkInterface.EnableStaticIPConfig` have identical signatures in VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24. The runtime uses the matching release interface for each call. These operations alter host networking and are deliberately explicit APIs; they are not performed by the read-only inventory command.

`SetHostOnlyNetworkInterfaceIPv6(interfaceId, ipAddress, networkPrefixLength)` assigns a static IPv6 address and prefix length. Prefix lengths outside 0–128 are rejected. `EnableHostOnlyNetworkInterfaceDHCP(interfaceId)` enables dynamic IPv4 configuration, and `RediscoverHostOnlyNetworkInterfaceDHCP(interfaceId)` requests DHCP rediscovery. Each method resolves the adapter by stable ID and rejects a target that is not a host-only interface. These are synchronous host configuration calls and may require elevated permissions.

The PowerShell module exposes lifecycle operations as `New-VBoxHostOnlyNetworkInterface` and `Remove-VBoxHostOnlyNetworkInterface`. Both support `-WhatIf` and `-Confirm` with high confirmation impact. The creation command returns the `VirtualBoxHostOnlyNetworkInterfaceCreation` operation object; its `InterfaceId` identifies the new adapter and its owned `Progress` can be waited on. Dispose the creation object when finished. The removal command returns an owned `VirtualBoxProgress`; wait for completion and dispose it. Both commands require the stable interface ID where applicable and may require elevated host permissions.
