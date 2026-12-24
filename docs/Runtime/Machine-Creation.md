# Machine creation and registration

The managed runtime exposes machine definition creation separately from registration:

```csharp
using var connection = VirtualBoxConnection.Connect();
var options = new VirtualBoxMachineCreateOptions("Build VM", "Ubuntu_64", groups: new[] { "/Development" });
using var machine = connection.CreateMachine(options);
connection.RegisterMachine(machine);
```

`CreateMachine` returns a machine definition that is not yet registered with the VirtualBox manager. Call `RegisterMachine` explicitly when the definition is ready. Registration accepts a machine created or opened through a compatible release-family adapter; passing a machine from another release family is rejected.

The implementation uses generated release-specific `IVirtualBox` declarations. VirtualBox 6.1 has the legacy signature; 7.0 adds encryption arguments; 7.1 and 7.2 additionally add `PlatformArchitecture`. Empty encryption fields are passed for unencrypted creation. Encrypted machine creation is not exposed yet. `PlatformArchitecture.None` is the default; selecting a platform on 6.1 or 7.0 is rejected because those interfaces do not expose that parameter.

The settings-file path may be omitted to let VirtualBox choose its default location. Group paths and create flags are passed through unchanged. Groups are marshalled as an owned one-dimensional `SAFEARRAY(BSTR)`; strings use scoped BSTR handles; returned machine pointers are converted through the COM object marshaller; registration acquires and releases a temporary typed interface pointer around the call.

PowerShell provides `New-VBoxMachine` and `Register-VBoxMachine`. Both support `-WhatIf`/`-Confirm`; creation returns the unregistered machine object, and registration returns the same object after success.
