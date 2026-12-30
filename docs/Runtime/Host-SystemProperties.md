# Host system and processor capabilities

VirtualBoxConnection exposes release-neutral queries for host processor and platform information. These operations call the matching IHost COM interface and preserve VirtualBox HRESULT failures.

## Managed API and availability

| Managed method | Availability | Result |
|---|---|---|
| GetHostProcessorSpeed(cpuId) | 6.1.4, 7.0.6, 7.1.8, 7.2.24 | Processor speed in MHz |
| GetHostProcessorDescription(cpuId) | All supported releases | Host CPU description |
| IsHostProcessorFeatureSupported(feature) | All supported releases | Boolean capability result |
| GenerateHostMacAddress() | All supported releases | New VirtualBox-formatted MAC address string; does not change host configuration |
| GetHostUtcTime() | All supported releases | DateTimeOffset converted from VirtualBox UTC milliseconds |
| GetHostArchitecture() | 7.1.8+ | VirtualBoxHostPlatformArchitecture |
| GetHostProcessorCpuidLeaf(cpuId, leaf, subLeaf) | 7.1.8+ on X86 platform hosts | VirtualBoxHostCpuIdLeaf containing EAX, EBX, ECX and EDX |
| IsHostExecutionEngineSupported(architecture, engine) | 7.1.8+ | Boolean support result |

Processor IDs are passed through to VirtualBox; the server validates that the requested CPU is available. Processor speeds are reported in MHz. GetHostUtcTime converts the IHost.UTCTime millisecond value to DateTimeOffset.

## Version-aware enums

- VirtualBoxProcessorFeature mirrors the IHost ProcessorFeature values. VirtVmsaveVmload is only present from 7.0.6; requesting it on 6.1.4 throws NotSupportedException.
- VirtualBoxHostPlatformArchitecture mirrors IHost.Architecture from 7.1.8+: None, X86 and ARM.
- The existing VirtualBoxPlatformArchitecture type remains the VM-creation option (Host, X86 and ARM); it is intentionally distinct from both host-query enums above.
- VirtualBoxCpuArchitecture is a separate 7.1.8+ enum used by IHost.IsExecutionEngineSupported: Any, X86, AMD64, ARMv8_32 and ARMv8_64.
- VirtualBoxVmExecutionEngine mirrors the 7.1.8+ contract: NotSet, Default, HwVirt, NativeApi, Interpreter and Recompiler.
- GetHostProcessorCpuidLeaf uses IHost.X86 and IHostX86.GetProcessorCPUIDLeaf. It is exposed only for the release families that publish IHost.X86 and is intended for hosts whose PlatformArchitecture is X86.

## PowerShell

The following cmdlets accept an optional VirtualBoxConnection parameter and otherwise use the default connection:

- Get-VBoxHostProcessorSpeed -CpuId 0
- Get-VBoxHostProcessorDescription -CpuId 0
- Test-VBoxHostProcessorFeature -Feature HWVirtEx
- New-VBoxHostMacAddress
- Get-VBoxHostUtcTime
- Get-VBoxHostArchitecture
- Get-VBoxHostProcessorCpuidLeaf -CpuId 0 -Leaf 0 -SubLeaf 0
- Test-VBoxHostExecutionEngineSupport -Architecture AMD64 -Engine Default

Methods unavailable in the connected release throw NotSupportedException rather than silently substituting another API.

## Host DNS and search configuration (VirtualBox 7.2.4+)

The release-neutral `VirtualBoxHost` snapshot exposes `NameServers`, `DomainName` and `SearchStrings` when the connected VirtualBox API is 7.2.4 or later. `NameServers` and `SearchStrings` are copied from the native `SAFEARRAY(BSTR)` values into immutable `IReadOnlyList<string>` snapshots; `DomainName` is copied from its BSTR value. No COM array or host-interface pointer is retained.

These members are absent from the 6.1.4, 7.0.6 and 7.1.8 `IHost` contracts. Consequently, the corresponding managed properties are `null` on those releases. On 7.2.4+, an empty list means the API supports the property but VirtualBox reports no entries; `null` means the connected release does not expose that API member. The 7.2.4 compatibility XIDL and 7.2.24 XIDL have the same `IHost` IID and ordered member list, so the 7.2.24 interop adapter is ABI-compatible with the 7.2.4 baseline.
