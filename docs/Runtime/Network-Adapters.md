# Network-adapter configuration

VirtualBoxMachine.GetNetworkAdapter(slot) returns an immutable snapshot for a network-adapter slot. VirtualBoxMachine.SetNetworkAdapterConfiguration(slot, configuration) applies selected updates without replacing unspecified values.

The managed configuration supports AdapterType, Enabled, MACAddress, AttachmentType, BridgedInterface, HostOnlyInterface, InternalNetwork, NATNetwork, GenericDriver, CableConnected, PromiscuousModePolicy, TraceEnabled, TraceFile, BootPriority, BandwidthGroup, CloudNetwork, LineSpeed and driver-specific Properties. HostOnlyNetwork is exposed by the VirtualBox 7.0+ API surface. Its implementation is server-dependent: some VirtualBox COM servers return E_NOTIMPL (0x80004001). In that case the adapter snapshot reports null and an explicit configuration attempt throws NotSupportedException. VirtualBox 6.1 does not expose the property and rejects attempts to set it explicitly. String interface properties accept an empty string to clear their value. Null values leave existing settings unchanged.

Enum values are accepted by name and parsed against the active release's generated COM enum. This is important because adapter and attachment enum members are not identical across VirtualBox 6.1 and 7.x. Unsupported enum names fail before a COM call rather than being cast to a potentially incorrect numeric value.

For registered machines, the SDK opens one exclusive LockType.Write session for the whole configuration update, obtains the INetworkAdapter interface from the mutable session machine, applies the supplied properties, saves settings, and unlocks/releases the COM objects. For unregistered machines, it updates the creation object directly; call SaveSettings before registration. Registered changes are persisted automatically.

The network adapter COM interface pointer is wrapped through ComObjectMarshaller.FromIUnknown, which consumes the returned interface pointer. The RCW is released after the property updates. BSTR arguments are allocated and disposed with BStrHandle. The snapshot also exposes CloudNetwork, HostOnlyNetwork (7.0+, nullable when the COM server does not implement it) and LineSpeed. GetNetworkAdapterProperty and SetNetworkAdapterProperty provide access to driver-specific properties; setting a property uses the same write-lock/save path as the configuration object.

PowerShell:

    $machine | Set-VBoxMachineNetworkAdapter -Slot 0 -AttachmentType Internal -InternalNetwork SDKInternal -AdapterType Am79C973
    $machine | Set-VBoxMachineNetworkAdapter -Slot 0 -Enabled $true -CableConnected $true -PromiscuousModePolicy Deny -BootPriority 1

Set-VBoxMachineNetworkAdapter supports -WhatIf and -Confirm. Unspecified settings are left unchanged.


PowerShell driver-specific properties:

    Get-VBoxMachineNetworkAdapterProperty -Machine $machine -Slot 0 -Name 'TFTP'
    Set-VBoxMachineNetworkAdapterProperty -Machine $machine -Slot 0 -Name 'TFTP' -Value '192.0.2.10'

Set-VBoxMachineNetworkAdapter also accepts a -Properties hashtable for batching multiple driver-specific values in the same write-locked update.


## NAT engine configuration and port forwarding

The NAT engine is exposed per network-adapter slot:

- GetNetworkAdapterNatEngine(slot) returns the current NAT engine snapshot, including its network, host binding, TFTP settings, DNS behavior, alias flags, network-buffer settings and raw redirect entries.
- SetNetworkAdapterNatEngineConfiguration(slot, configuration) applies a partial update. Null configuration members are left unchanged.
- AddNetworkAdapterNatRedirect(slot, redirect) and RemoveNetworkAdapterNatRedirect(slot, name) manage named TCP/UDP forwarding rules.

The redirect array is the raw string representation supplied by XIDL (name, protocol id, host IP, host port, guest IP, guest port). Prefer the structured redirect methods when changing rules. An empty redirect name asks VirtualBox to generate one; use a non-empty name when you intend to remove the rule later.

NAT engine members are release-aware. LocalhostReachable is present from 7.0, ForwardBroadcast from 7.1, and EnableTFTP, NatMRU, IPv6Enabled and IPv6Prefix from 7.2. The snapshot uses nullable values for members absent from the active release or reported as E_NOTIMPL by the COM server. Explicit writes to an unimplemented member throw NotSupportedException; unrelated HRESULT failures are preserved.

For registered machines, NAT changes use the machine's exclusive write-lock path. Call SaveSettings after updates to persist them. Port forwarding is configured while the VM is powered off; the guest IP and ports must be appropriate for the VM's NAT network.

PowerShell:

    $machine | Get-VBoxMachineNetworkAdapterNatEngine -Slot 0
    $machine | Set-VBoxMachineNetworkAdapterNatEngine -Slot 0 -Configuration @{
        DNSProxy = $true
        NetworkSettings = @{ Mtu = 1500; SocketSend = 65536; SocketReceive = 65536; TcpWindowSend = 65536; TcpWindowReceive = 65536 }
    }
    $machine | Add-VBoxMachineNetworkAdapterNatRedirect -Slot 0 -Name ssh -Protocol TCP -HostIP 127.0.0.1 -HostPort 2222 -GuestIP 10.0.2.15 -GuestPort 22
    $machine | Remove-VBoxMachineNetworkAdapterNatRedirect -Slot 0 -Name ssh

The mutating PowerShell commands support -WhatIf and -Confirm.
