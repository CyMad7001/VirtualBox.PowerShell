# IMedium medium-variant SAFEARRAY contract

`IMedium.CreateBaseStorage` and `IMedium.CreateDiffStorage` take `SAFEARRAY(MediumVariant)` in every supported release family. `MediumVariant` is a 32-bit COM enum, so the Automation SAFEARRAY element type is `VT_I4`. It is not `VT_BSTR`.

The release-specific generated COM declarations intentionally represent the SAFEARRAY argument as `IntPtr`; the runtime must therefore create an owned `SAFEARRAY(VT_I4)` and release it after the synchronous COM call returns. `ComSafeArrayMarshaller.CreateInt32Array` owns this conversion. The public string-array overloads accept enum names for PowerShell compatibility and validate them before making a COM call; .NET callers can use the strongly typed `VirtualBoxMediumVariant[]` methods.

The contract is documented by Oracle's SDK references:

- [VirtualBox 6.1.50 SDK Reference, IMedium.createBaseStorage/createDiffStorage](https://download.virtualbox.org/virtualbox/6.1.50/SDKRef.pdf#page=268)
- [VirtualBox 7.0.0 SDK Reference, IMedium.createBaseStorage/createDiffStorage](https://download.virtualbox.org/virtualbox/7.0.0/SDKRef.pdf#page=293)
- [VirtualBox 7.1.0 SDK Reference, IMedium.createBaseStorage/createDiffStorage](https://download.virtualbox.org/virtualbox/7.1.0/SDKRef.pdf#page=277)
- [VirtualBox 7.2.2 SDK Reference, IMedium.createBaseStorage/createDiffStorage](https://download.virtualbox.org/virtualbox/7.2.2/SDKRef.pdf#page=304)

The real-runtime integration fixture creates a temporary VDI base medium, creates a differencing medium, verifies both states, and deletes child storage before parent storage. The fixture is opt-in and is intended to run against each installed 6.1, 7.0, 7.1 and 7.2 release family.
