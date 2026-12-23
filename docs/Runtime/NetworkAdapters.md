# Machine network adapters

`VirtualBoxMachine.GetNetworkAdapter(slot)` returns an immutable snapshot for one adapter slot. The snapshot includes adapter type, enabled state, MAC address, attachment mode and its relevant network name/interface, cable state, promiscuous-mode policy, packet tracing settings, boot priority and bandwidth group.

The API intentionally queries one slot rather than guessing the chipset-dependent maximum adapter count. The valid slot range depends on the machine's chipset and the VirtualBox release; an invalid slot is reported as the original VirtualBox COM error.

PowerShell exposes this as `Get-VBoxMachineNetworkAdapter -Machine $machine -Slot 0`. This is a read-only query and does not change adapter configuration. Fields such as `MACAddress`, interface names and bandwidth-group names may be empty when the corresponding setting has not been configured.
