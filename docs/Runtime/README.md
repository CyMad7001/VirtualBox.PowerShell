# Runtime feature guides

This directory documents the version-neutral managed runtime and its PowerShell projections. The current runtime is a growing subset of the VirtualBox Main API; see [release compatibility](Release-Compatibility.md) for supported interface families and version-specific API availability.

## Networking

- [Host network interfaces](HostNetworking.md)
- [Host-only networks](HostOnlyNetworks.md) (VirtualBox 7.0+)
- [DHCP servers](DhcpServers.md)
- [NAT networks and port forwarding](NatNetworks.md)
- [Cloud networks](CloudNetworks.md)
- [Cloud providers](CloudProviders.md)
- [Cloud profiles](CloudProfiles.md)

## Extension packs

- [Extension pack inventory, installation and removal](ExtensionPacks.md)

## Metadata and settings

- [Global and machine extra data](ExtraData.md)
- [Host system and processor capabilities](Host-SystemProperties.md)
- [Host update-agent events](Host-Update-Agent-Events.md) (VirtualBox 7.0+)

## Other runtime areas

- [COM marshalling and ownership](COM-Marshalling.md)
- [Machine creation](Machine-Creation.md)
- [Machine snapshots](Snapshots.md)
- [Storage controllers](Storage-Controllers.md)
- [Media attachments](Media-Attachments.md)
- [Guest properties](GuestProperties.md)
- [Shared folders](Shared-Folders.md)
- [USB devices and filters](HostUsbDevices.md), [host USB filters](Host-USB-Device-Filters.md), and [machine USB filters](Machine-USB-Device-Filters.md)
- [Network adapters](Network-Adapters.md)

The generated API catalog is broader than the managed wrapper surface. Catalog entries should not be assumed to be callable runtime methods unless a corresponding managed API and tests exist.
