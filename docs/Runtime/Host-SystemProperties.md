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

## Host DNS and search configuration

The release-neutral `VirtualBoxHost` snapshot exposes `NameServers`, `DomainName` and `SearchStrings` in all four supported release profiles (6.1.4, 7.0.6, 7.1.8 and 7.2.24). `NameServers` and `SearchStrings` are copied from the native `SAFEARRAY(BSTR)` values into immutable, non-null `IReadOnlyList<string>` snapshots; `DomainName` is copied from its BSTR value. No COM array or host-interface pointer is retained. An empty list means VirtualBox reports no entries; an empty domain string means no domain name was reported.

Each release uses its own generated `IHost` interface because the interface IIDs differ between release families. The official XIDL contracts confirm the same three attributes are read-only in all four supported releases. The 7.2.4 compatibility XIDL and 7.2.24 XIDL also have the same `IHost` IID and ordered member list.

## Host DVD and floppy drive inventories

`VirtualBoxHost.DVDDrives` and `VirtualBoxHost.FloppyDrives` expose immutable `IReadOnlyList<VirtualBoxHostDrive>` snapshots from the matching release-specific `IHost` SAFEARRAY(IMedium) properties. Each `VirtualBoxHostDrive` copies the medium ID, location, name, format, device type, medium type/state, size, logical size and read-only flag. The snapshot retains no COM pointers and does not expose a disposable medium handle.

The adapter reads each interface-array element as an independently owned COM reference, wraps it in a borrowed `VirtualBoxMedium` (`closeOnDispose: false`), copies the metadata, then releases the reference. It deliberately does not call `IMedium.Close`; enumerating host devices must never close a host DVD or floppy drive. Empty collections are valid and mean that VirtualBox reported no devices.

## Host video-input device inventory

`VirtualBoxHost.VideoInputDevices` exposes an immutable `IReadOnlyList<VirtualBoxHostVideoInputDevice>` snapshot in all four supported release profiles. Each entry copies the read-only `Name`, `Path` and `Alias` BSTR attributes from `IHostVideoInputDevice` (IID `e8c25d4d-ac97-4c16-b3e2-81bd8a57cc27`). The adapter reads the SAFEARRAY interface elements using the matching release-specific interface, copies the three strings, and releases each COM reference. The snapshot retains no COM pointers and is not disposable. An empty list is valid when the host reports no video-input devices.

## Host audio device inventory

`VirtualBoxHost.AudioDevices` exposes immutable `IReadOnlyList<VirtualBoxHostAudioDevice>` snapshots on VirtualBox 7.0.6, 7.1.8 and 7.2.24. Each snapshot copies the device UUID, friendly name, device type, usage direction, default-input/default-output flags, hot-plug flag and current state. The adapter reads each SAFEARRAY interface element through the matching generated release interface, copies all BSTR, enum and BOOL values, and releases each COM reference; no COM pointer is retained.

VirtualBox 6.1.4 does not define `IHost.AudioDevices` or `IHostAudioDevice`. `AudioDevices` is `null` when the member is absent or the server returns `E_NOTIMPL` (observed on VirtualBox 7.2.24), distinguishing an unavailable/unimplemented API member from a supported release that reports an empty device list. Other COM failures are not suppressed. The upstream enum values are preserved, including the XIDL spelling `BuiltLin` for the built-in device type. The per-device `getProperty` method is not represented in this immutable inventory snapshot; it requires a separate live COM-backed query surface.

## Physical host drive and partition inventory

`VirtualBoxHost.HostDrives` exposes immutable snapshots of physical host drives and their partitions when the connected VirtualBox server implements `IHost.HostDrives`. The member is absent in 6.1.4 and is present in the 7.x type libraries. A server-side `E_NOTIMPL` is also represented as `null`; other COM failures still propagate. An empty non-null list means the server supports the member but reports no drives.

Each `VirtualBoxHostPhysicalDrive` snapshot copies `DrivePath`, `PartitioningType` (MBR/GPT), `Uuid`, `SectorSize`, `Size`, `Model` and a read-only partition list. Each `VirtualBoxHostDrivePartition` copies all fifteen fields from `IHostDrivePartition`, including offsets/sizes, active flag, raw MBR type, CHS coordinates, type UUID, UUID and name. The 152 `PartitionType` constants are generated from the pinned upstream XIDL and their names/numeric values are identical in 7.0.6, 7.1.8 and 7.2.24. Both outer drive and nested partition SAFEARRAY RCWs are released deterministically; snapshots retain no COM references.

## Host audio device backend properties

On VirtualBox 7.0 and later, `VirtualBoxConnection.GetHostAudioDeviceProperty(deviceId, key)` calls `IHost.AudioDevices` and then `IHostAudioDevice.GetProperty` for the matching device UUID. The key is backend-specific: this API deliberately does not invent or normalize property names. The returned value is copied from its owned BSTR, and all device interface references and temporary BSTR/SAFEARRAY resources are released before returning. A missing device raises `KeyNotFoundException`; invalid IDs and keys are rejected before COM access. VirtualBox 6.1 does not expose `IHost.AudioDevices` or `IHostAudioDevice`, so the method throws `NotSupportedException` on that release.

PowerShell exposes the query as a read-only command:

```powershell
Get-VBoxHostAudioDeviceProperty -DeviceId $device.Id -Key 'backend-specific-key'
```

The property key must be supported by the active host audio backend. The SDK passes it through unchanged and preserves the COM HRESULT if the backend rejects it.

## Host DVD and floppy drive lookup

`VirtualBoxConnection.FindHostDVDDrive(name)` and `FindHostFloppyDrive(name)` map directly to `IHost.FindHostDVDDrive` and `IHost.FindHostFloppyDrive` in VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24. The input is the VirtualBox-reported host drive name (available from `GetHostInfo().DVDDrives` or `.FloppyDrives`). A successful COM interface is wrapped in a release-matched `VirtualBoxMedium` with host-owned lifetime semantics: disposing the wrapper releases the interface reference but deliberately does not call `IMedium.Close()` on the host device. COM HRESULTs are preserved, and blank names are rejected before COM access.

PowerShell exposes the same lookup as read-only commands:

```powershell
$hostInfo = Get-VBoxHostInfo
if ($hostInfo.DVDDrives.Count -gt 0) {
    $dvd = Find-VBoxHostDVDDrive -Name $hostInfo.DVDDrives[0].Name
    try { $dvd.Id; $dvd.Location } finally { $dvd.Dispose() }
}
if ($hostInfo.FloppyDrives.Count -gt 0) {
    $floppy = Find-VBoxHostFloppyDrive -Name $hostInfo.FloppyDrives[0].Name
    try { $floppy.Id; $floppy.Location } finally { $floppy.Dispose() }
}
```

A host may report no DVD or floppy drives. Check the corresponding snapshot collection before attempting a lookup.

## Host network interface lookup

`VirtualBoxConnection.FindHostNetworkInterfaceByName(name)`, `FindHostNetworkInterfaceById(id)` and `FindHostNetworkInterfacesOfType(type)` call the corresponding `IHost` finder methods in all four supported releases. The single-item methods read the returned interface ID and map it to the existing immutable host network-interface snapshot. The type finder reads IDs from its returned SAFEARRAY and maps them to the same snapshot collection. All temporary COM interface references, SAFEARRAYs and input/output BSTRs are released deterministically; no live COM interface is retained by the returned model.

The single-item methods return `null` if the interface is removed between the COM lookup and snapshot read. COM failures are otherwise propagated. The type finder returns an immutable empty list when there are no matching interfaces. `VirtualBoxHostNetworkInterfaceType` accepts only `Bridged` and `HostOnly`, the values common to all supported releases; the managed `Invalid` sentinel and unknown values are rejected before COM access.

```powershell
Find-VBoxHostNetworkInterfaceByName -Name 'vboxnet0'
Find-VBoxHostNetworkInterfaceById -Id $interfaceId
Find-VBoxHostNetworkInterfacesOfType -InterfaceType HostOnly
```

## Host USB device lookup

`VirtualBoxConnection.FindHostUsbDeviceById(id)` and `FindHostUsbDeviceByAddress(address)` call `IHost.FindUSBDeviceById` and `FindUSBDeviceByAddress` in all four supported releases. Each returned `IUSBDevice` interface is used only to read its stable ID or current address, then released. The matching `VirtualBoxHostUsbDevice` is returned from the existing immutable host USB inventory snapshot; no live COM interface is retained. Input and output BSTRs are disposed, and COM HRESULTs are preserved. A device removed between the finder call and snapshot read yields `null`.

```powershell
Find-VBoxHostUsbDeviceById -Id $deviceId
Find-VBoxHostUsbDeviceByAddress -Address $deviceAddress
```


## Additional defaults and proxy settings

The system-properties snapshot also exposes `DefaultAudioDriver` and `ProxyMode` for all supported release families. These enum values are represented by their release-specific raw enum names rather than being coerced into one cross-version numeric enum: VirtualBox 6.1 and 7.x use different `AudioDriverType` numeric assignments. `DefaultCryptoExtPack` and `LanguageId` are available from VirtualBox 7.0 onward and are `null` on 6.1.4, where the corresponding COM attributes do not exist.


## Supported clipboard and drag-and-drop modes

`SupportedClipboardModes` and `SupportedDnDModes` expose the modes supported by the running installation. The COM properties are `SAFEARRAY(VT_I4)` enum arrays; the runtime reads them through the owned SAFEARRAY marshaller and returns read-only string lists using the release-specific enum names. The four standard values (`Disabled`, `HostToGuest`, `GuestToHost`, `Bidirectional`) are ABI-verified across VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24. Unknown future numeric enum values are preserved as numeric strings rather than discarded.

## Supported platform architectures

`VirtualBoxSystemProperties.SupportedPlatformArchitectures` exposes the immutable supported-platform list from `ISystemProperties.SupportedPlatformArchitectures` on VirtualBox 7.1.8 and 7.2.24. Each SAFEARRAY element is converted using that release's generated `PlatformArchitecture` enum, preserving unknown future numeric values as strings. The supported values in the pinned XIDL contracts are `None` (0), `x86` (1) and `ARM` (2). The SAFEARRAY is treated as owned and released deterministically; no COM pointer is retained.

VirtualBox 6.1.4 and 7.0.6 do not define this member, so the snapshot property is `null` on those releases. An empty non-null list means the API is present and the server reports no supported platform architectures.

## Supported pointing and keyboard HID types

`VirtualBoxSystemProperties.SupportedPointingHIDTypes` and `SupportedKeyboardHIDTypes` expose immutable snapshots of the supported pointing-device and keyboard HID enum arrays in all four release profiles (6.1.4, 7.0.6, 7.1.8 and 7.2.24). The adapters use each release's generated enum type and copy the owned SAFEARRAY values into read-only string lists. Unknown future numeric values remain visible as numeric strings rather than being discarded.

The pinned contracts share the core pointing values (`None`, `PS2Mouse`, `USBMouse`, `USBTablet`, `ComboMouse` and `USBMultiTouch`) and keyboard values (`None`, `PS2Keyboard`, `USBKeyboard` and `ComboKeyboard`). `USBMultiTouchScreenPlusPad` (7) is present from 7.0.6 and absent in 6.1.4. Both lists are non-null; an empty list means the API is present and the server reports no supported types.

## Supported virtual filesystem types

`VirtualBoxSystemProperties.SupportedVFSTypes` exposes the installation's supported virtual filesystem enum values as an immutable read-only string list across VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24. The matching release-specific `ISystemProperties.SupportedVFSTypes` getter returns an owned SAFEARRAY; the adapter copies its integer values using the release's generated `VFSType` enum and deterministically releases the array. Unknown future numeric values remain visible as numeric strings.

The pinned XIDL contracts agree on `File=1`, `Cloud=2`, `S3=3` and `WebDav=4`. The property is non-null for every supported release; an empty list means the API is present and the server reports no supported filesystem types.

## Supported import and export options

`VirtualBoxSystemProperties.SupportedImportOptions` and `SupportedExportOptions` expose the installation's supported import/export option enum arrays as immutable read-only string lists across all four release profiles. The release adapters call the matching generated `ISystemProperties` SAFEARRAY getters, use the exact release enum types, and deterministically release each owned SAFEARRAY. Unknown future numeric values remain visible as numeric strings.

The pinned contracts share the import values `KeepAllMACs=1`, `KeepNATMACs=2` and `ImportToVDI=3`; VirtualBox 7.2.24 adds `KeepExtraData=4`. Export values are stable: `CreateManifest=1`, `ExportDVDImages=2`, `StripAllMACs=3` and `StripAllNonNATMACs=4`. Both properties are non-null on all supported releases; an empty list means the server reports no supported options.

## Supported recording codecs

`VirtualBoxSystemProperties.SupportedRecordingAudioCodecs` and `SupportedRecordingVideoCodecs` expose immutable snapshots of the supported recording codec enum arrays in all four release profiles. The 6.1.4 codec contracts differ materially from 7.x: 6.1.4 audio exposes `None`, `WavPCM`, `Opus`, while 7.x adds `MP3`, `OggVorbis` and `Other`; 6.1.4 video exposes `None`, `VP8`, `VP9`, `AV1`, while 7.x exposes `MJPEG`, `H262`, `H264`, `H265`, `H266`, `VP8`, `VP9`, `AV1` and `Other`. The adapters use the exact release-generated enum types and never assume numeric parity across release families.

Both properties are non-null read-only string lists. Owned SAFEARRAYs are copied and released deterministically; unknown future numeric values remain visible as numeric strings.

## Supported recording and graphics features

`VirtualBoxSystemProperties.SupportedRecordingFeatures` is available from VirtualBox 7.0.6; it is `null` on 6.1.4. Its supported values are `None=0`, `Video=1` and `Audio=2`. `SupportedGraphicsFeatures` is available from 7.1.8; it is `null` on 6.1.4 and 7.0.6. VirtualBox 7.1.8 reports `None=0`, `Acceleration2DVideo=1` and `Acceleration3D=2`; 7.2.24 removes `Acceleration2DVideo`, retaining `None=0` and `Acceleration3D=2`.

Both properties are nullable immutable read-only string lists. A null value means the release does not expose the API; an empty list means the API is present but the server reports no supported features. Release-specific generated enum types and owned SAFEARRAY handling preserve unknown future numeric values.

## Supported paravirtualization and network types

`VirtualBoxSystemProperties.SupportedNetworkAttachmentTypes` exposes the supported network attachment enum array as a non-null immutable read-only string list across all four release profiles. The common values are `Null=0`, `NAT=1`, `Bridged=2`, `Internal=3`, `HostOnly=4`, `Generic=5`, `NATNetwork=6` and `Cloud=7`; `HostOnlyNetwork=8` is available from 7.0.6. The adapter copies and releases the owned SAFEARRAY using the matching release enum type.

`SupportedParavirtProviders` and `SupportedNetworkAdapterTypes` are properties of `ISystemProperties` only in 6.1.4 and 7.0.6. In 7.1.8 and 7.2.24, VirtualBox moved those members to `IPlatformProperties`; consequently the corresponding properties on `VirtualBoxSystemProperties` are `null` for those releases rather than calling methods that do not exist on `ISystemProperties`. The separate `IPlatformProperties` snapshot remains a follow-up coverage item.

On the legacy `ISystemProperties` contracts, paravirtualization provider values are stable (`None=0`, `Default=1`, `Legacy=2`, `Minimal=3`, `HyperV=4`, `KVM=5`). Network adapter enums differ: 6.1.4 includes `Virtio_1_0=8`; 7.0.6 exposes NE/WD/ELNK adapter types at 8–13. Unknown future numeric values are preserved as strings.

## Platform properties (VirtualBox 7.1+)

`VirtualBoxSystemProperties.Platform` exposes an immutable `VirtualBoxPlatformProperties` snapshot when the release implements `ISystemProperties.Platform` (7.1.8 and 7.2.24); it is `null` on 6.1.4 and 7.0.6. The adapter consumes the owned `IPlatformProperties` interface reference exactly once and releases the managed COM object deterministically after copying values.

The snapshot currently covers the platform scalars `RawModeSupported`, `ExclusiveHwVirt`, `SerialPortCount`, `ParallelPortCount` and `MaxBootPosition`, plus enum lists for paravirtualization providers, firmware, graphics controllers, network promiscuous-mode policies, network adapters, UART, USB controllers, audio controllers, boot devices, storage buses, storage controllers, chipsets, IOMMUs and TPMs. Each list uses the generated 7.1/7.2 enum type and preserves unknown future numeric values as strings.

`SupportedGuestOSTypes` is also included as an immutable list of `VirtualBoxGuestOSType` snapshots. Each guest profile captures all 40 7.1 properties; `Recommended2DVideoAcceleration` is nullable and is `null` on 7.2.24 because that member was removed from the 7.2 interface. The reader converts the owned SAFEARRAY of interface pointers, copies every guest profile and releases each RCW deterministically. The legacy `VirtualBoxSystemProperties.SupportedParavirtProviders` and `SupportedNetworkAdapterTypes` values remain available on 6.1.4/7.0.6; on 7.1.8/7.2.24 those members are read from `Platform` because VirtualBox moved them to `IPlatformProperties`.

## Legacy system-level platform capabilities

For VirtualBox 6.1.4 and 7.0.6, `VirtualBoxSystemProperties` also exposes the legacy `ISystemProperties` scalar fields `RawModeSupported`, `ExclusiveHwVirt`, `SerialPortCount`, `ParallelPortCount` and `MaxBootPosition`, plus supported firmware, UART, USB-controller, audio-controller, storage-bus, storage-controller and chipset enum lists. These fields are nullable in the managed snapshot because VirtualBox moved them to `IPlatformProperties` in 7.1.8/7.2.24; use `VirtualBoxSystemProperties.Platform` on those releases instead.

`SupportedIommuTypes` and `SupportedTpmTypes` were added to the legacy system interface in 7.0.6 (not 6.1.4) and are also exposed through the 7.1+ platform snapshot. The model preserves this release distinction: null means the member is not present on that interface, not that the platform reports an empty supported set.

## Additional supported enum lists

The system snapshot also exposes screenshot formats, recording video-scaling modes, recording video rate-control modes, recording audio rate-control modes, clone options, autostop types, VM process priorities, port modes and audio-driver types as immutable enum-name lists. `SupportedRecordingVideoScalingModes` normalizes the 6.1 `SupportedRecordingVSMethods` and the 7.x `SupportedRecordingVSModes` members; `SupportedRecordingVideoRateControlModes` normalizes the `SupportedRecordingVRCModes` enum whose values changed from `CBR/VBR` in 6.1 to `ABR/CBR/VBR` in 7.x. Audio rate-control modes are available from 7.0 through `SupportedRecordingARCModes`.

`SupportedGraphicsControllerTypes` is exposed on `VirtualBoxSystemProperties` for 6.1.4/7.0.6. VirtualBox moved this list to `IPlatformProperties.SupportedGfxControllerTypes` in 7.1.8/7.2.24, so the legacy top-level property is null on those releases and the nested `Platform` list is authoritative. Audio-driver enum names and numeric values are also release-specific; raw release names are preserved.

## Medium formats

`VirtualBoxSystemProperties.MediumFormats` exposes the disk image formats returned by `ISystemProperties.MediumFormats` on all four supported release families. Each `VirtualBoxMediumFormat` is an immutable snapshot containing the format `Id`, display `Name` and `Capabilities` as raw release enum names. The capability list is copied into a read-only collection; no COM interface or SAFEARRAY ownership escapes the runtime adapter.

## Network and USB capability queries

`VirtualBoxConnection` exposes `GetMaxNetworkAdapters`, `GetMaxNetworkAdaptersOfType` and `GetMaxInstancesOfUsbControllerType` using release-neutral managed enums. VirtualBox 6.1 and 7.0 route these calls through `ISystemProperties`; 7.1 and 7.2 route them through the `IPlatformProperties` interface returned by `ISystemProperties.Platform`. The returned COM interface is held by an independent disposable lease and released after each query.

`VirtualBoxChipsetType.ARMv8Virtual` is supported only by 7.1 and later. `VirtualBoxNetworkAttachmentType.HostOnlyNetwork` is supported from 7.0 onward. Requests using values absent from the selected release fail explicitly with `NotSupportedException` rather than passing mismatched enum values to COM.

## Storage bus and controller capability queries

`VirtualBoxConnection` exposes storage-bus limits (`GetMaxDevicesPerPortForStorageBus`, `GetMinPortCountForStorageBus`, `GetMaxPortCountForStorageBus`, `GetMaxInstancesOfStorageBus`), supported device types, default I/O cache behavior and controller hotplug capability. Bus limits, device-type enumeration and hotplug queries use `ISystemProperties` in 6.1/7.0 and `IPlatformProperties` in 7.1/7.2. `GetDefaultIoCacheSettingForStorageController` remains on `ISystemProperties` in all four release families.

The legacy mapping methods `GetStorageBusForStorageControllerType` and `GetStorageControllerTypesForStorageBus` exist in 6.1/7.0 but were removed from the 7.1/7.2 Main API contracts. Calls on later releases throw `NotSupportedException`; the SDK does not infer or fabricate a mapping. Enum-array results are copied into read-only managed snapshots, with the owned SAFEARRAY released by the connection helper.

## CPU profiles and execution engines

`VirtualBoxConnection.GetCpuProfiles` is available from VirtualBox 7.0 and returns immutable `VirtualBoxCpuProfile` snapshots containing the profile name, full name and CPU architecture. The optional name filter uses simple wildcard matching (`*` and `?`) and defaults to `*`. CPU profile queries are absent in 6.1; the 7.0 contract does not define ARM CPU architectures, while 7.1/7.2 do.

`VirtualBoxConnection.GetExecutionEnginesForVmCpuArchitecture` is available from VirtualBox 7.1 and returns the release-neutral `VirtualBoxVmExecutionEngine` values valid for the requested architecture. Both queries remain on `ISystemProperties` in the releases that expose them; they do not use the 7.1/7.2 `IPlatformProperties` relocation. CPU profile interface RCWs and owned SAFEARRAYs are released after immutable snapshots are created.

