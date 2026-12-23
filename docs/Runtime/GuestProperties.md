# Machine guest properties

`VirtualBoxMachine.GetGuestProperty(name)` reads a guest property and returns an immutable `VirtualBoxGuestProperty` containing its name, value, timestamp and flags. A property that has not been set is returned with an empty value and flags; callers should not interpret an empty value as an error. The timestamp is preserved exactly as returned by the VirtualBox API.

The PowerShell module exposes this as `Get-VBoxMachineGuestProperty -Machine $machine -Name '/VirtualBox/GuestAdd/Version'`. This is a read-only operation; it does not set or delete guest properties and does not require a running guest to read the machine's stored property data.

The runtime allocates the input name as a BSTR and wraps both output BSTRs before checking the HRESULT, ensuring owned strings are freed even when the COM call fails.
