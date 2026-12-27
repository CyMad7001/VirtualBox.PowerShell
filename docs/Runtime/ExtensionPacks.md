# Extension packs

The runtime exposes an immutable inventory of installed VirtualBox extension packs.

`VirtualBoxConnection.GetExtensionPacks()` and PowerShell `Get-VBoxExtensionPack` return the name, description, version, revision, edition, usability state, and reason when a pack is unusable.

```powershell
Get-VBoxExtensionPack | Format-Table Name, Version, Revision, Usable, WhyUnusable
```

The implementation reads `IVirtualBox.ExtensionPackManager`,
`IExtPackManager.InstalledExtPacks`, and `IExtPackBase` metadata getters. All
signatures are verified against the generated 6.1.4, 7.0.6, 7.1.8, and 7.2.24
COM contracts. SAFEARRAYs, COM interfaces, and BSTR values are released after
copying the data into managed immutable objects.


## Installation and removal

`InstallExtensionPack(path, replace, displayInfo)` and
`UninstallExtensionPack(name, forcedRemoval, displayInfo)` return a
`VirtualBoxProgress` operation. The wrapper keeps the extension-pack manager
(and, for installation, the opened package object) alive until completion. Call
`WaitForCompletion()` and then `Dispose()`; disposing an unfinished extension-pack
operation waits for completion to avoid releasing COM dependencies prematurely.

PowerShell `Install-VBoxExtensionPack` and `Uninstall-VBoxExtensionPack` perform
that wait/disposal sequence and refresh the installed-pack inventory. Both support
`-WhatIf` and `-Confirm`. Installation requires a local archive path; `-Replace`
requests replacement of an installed version. `-DisplayInfo` is passed through to
VirtualBox for its installation/removal display context. Uninstallation's
`-Force` maps to VirtualBox's forced-removal flag.

```powershell
Install-VBoxExtensionPack -Path 'C:\Downloads\Oracle_VirtualBox_Extension_Pack.vbox-extpack' -WhatIf
Uninstall-VBoxExtensionPack -Name 'Oracle VM VirtualBox Extension Pack' -WhatIf
```

The `OpenExtPackFile`, `IExtPackFile.Install`, `IExtPackManager.Uninstall`, and
`IProgress` method signatures (including the IProgress IID) were verified across
all four generated releases.
