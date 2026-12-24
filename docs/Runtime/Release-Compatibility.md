# Runtime release compatibility

The runtime selects a release-specific COM contract through
`VirtualBoxReleaseProfile` and `VirtualBoxComActivation`. It does not cast
an object created for one VirtualBox release family to an interface generated
for another family.

## Supported release families

The checked-in runtime adapter factory currently registers these API families:

| VirtualBox family | Pinned generated contract |
| --- | --- |
| 6.1.x | `VirtualBox.Interop.V6_1_4` |
| 7.0.x | `VirtualBox.Interop.V7_0_6` |
| 7.1.x | `VirtualBox.Interop.V7_1_8` |
| 7.2.x | `VirtualBox.Interop.V7_2_24` |

The 7.2.4 and 7.2.24 SDK contracts are both represented in the generated
interop corpus; the runtime adapter uses the 7.2.24 contract for the 7.2
family. The selected profile is retained by the COM session and checked
against the adapter requested by the connection factory.

These are release-family compatibility targets, not a claim that every
historical patch release has been independently exercised. The exact
installed VirtualBox version is exposed by `VirtualBoxConnection.Version`.

## Connection

`VirtualBoxConnection.Connect()` defaults to API profile `7.2.24`.
`VirtualBoxConnection.Connect(string interopVersion)` allows a caller to
select a supported release family explicitly, for example:

```csharp
using var connection = VirtualBoxConnection.Connect("7.0.6");
Console.WriteLine(connection.Version);

foreach (var machine in connection.GetMachines())
{
    Console.WriteLine($"{machine.Name} ({machine.State})");
    machine.Dispose();
}
```

COM activation and Automation marshalling require Windows. The runtime
assembly can target `netstandard2.0` and `net8.0`, but that does not make
the VirtualBox COM server available on non-Windows platforms.

## Runtime surface versus Main API coverage

The four release adapters provide release-neutral access to the operations
implemented by the managed facade. The current facade includes connection and
machine inventory, machine configuration and extra data, host and system
information, host networking and USB inventory/filters, machine networking
and USB controllers/filters, storage-controller and medium-attachment
inventory, shared folders, guest properties, sessions, progress, power
operations and snapshot operations.

The generated COM contracts cover a much broader low-level ABI surface.
They are not equivalent to a complete, safely marshalled, release-neutral
managed projection of every VirtualBox Main API interface and member. API
coverage must be measured from the official XIDL and reconciled COM metadata;
do not infer completeness from the number of generated interfaces or from
successful release-family integration tests.

## Validation

The repository CI workflow supports explicit runtime validation for 6.1,
7.0, 7.1 and 7.2. The Windows job runs the selected release-family runtime
integration script against the installed VirtualBox server and also validates
the official SDK COM interop corpus. The 7.2 path additionally validates the
real VirtualBox COM type library inventory.

A successful validation establishes compatibility for the operations and
environment exercised by that workflow. It does not establish complete Main
API coverage or guarantee that every operation is available on every host.

## Adding or changing a release family

Before registering a new release family:

1. Discover its official XIDL and SDK type-library metadata.
2. Reconcile interface identities, member signatures, vtable layout and
   Automation ABI details against the generated contract.
3. Add a pinned release profile and generated interop namespace.
4. Implement and test the release-specific adapter bindings.
5. Run the full build/test workflow and the real-server integration workflow
   for that release family.
6. Update this document and the measured coverage evidence.

Never assume that matching interface or member names imply ABI compatibility.
