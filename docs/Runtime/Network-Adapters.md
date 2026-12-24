# Network-adapter configuration

VirtualBoxMachine.GetNetworkAdapter(slot) returns an immutable snapshot for a network-adapter slot. VirtualBoxMachine.SetNetworkAdapterConfiguration(slot, configuration) applies selected updates without replacing unspecified values.

The managed configuration supports AdapterType, Enabled, MACAddress, AttachmentType, BridgedInterface, HostOnlyInterface, InternalNetwork, NATNetwork, GenericDriver, CableConnected, PromiscuousModePolicy, TraceEnabled, TraceFile, BootPriority and BandwidthGroup. String interface properties accept an empty string to clear their value. Null values leave existing settings unchanged.

Enum values are accepted by name and parsed against the active release's generated COM enum. This is important because adapter and attachment enum members are not identical across VirtualBox 6.1 and 7.x. Unsupported enum names fail before a COM call rather than being cast to a potentially incorrect numeric value.

For registered machines, the SDK opens one exclusive LockType.Write session for the whole configuration update, obtains the INetworkAdapter interface from the mutable session machine, applies the supplied properties, saves settings, and unlocks/releases the COM objects. For unregistered machines, it updates the creation object directly; call SaveSettings before registration. Registered changes are persisted automatically.

The network adapter COM interface pointer is wrapped through ComObjectMarshaller.FromIUnknown, which consumes the returned interface pointer. The RCW is released after the property updates. BSTR arguments are allocated and disposed with BStrHandle.

PowerShell:

    $machine | Set-VBoxMachineNetworkAdapter -Slot 0 -AttachmentType Internal -InternalNetwork SDKInternal -AdapterType Am79C973
    $machine | Set-VBoxMachineNetworkAdapter -Slot 0 -Enabled $true -CableConnected $true -PromiscuousModePolicy Deny -BootPriority 1

Set-VBoxMachineNetworkAdapter supports -WhatIf and -Confirm. Unspecified settings are left unchanged.
