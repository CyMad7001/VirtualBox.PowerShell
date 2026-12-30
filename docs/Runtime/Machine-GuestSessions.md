# Authenticated guest sessions

`VirtualBoxMachineSession.CreateGuestSession(user, password, domain, name)` creates an authenticated `IGuestSession` for the live guest. Credentials are marshalled as temporary BSTR values; the password is not retained in the returned object. `VirtualBoxGuestSession.GetInformation()` exposes the session user, domain, name, timeout and status.

PowerShell uses `PSCredential` so callers do not need to pass a plaintext password literal:

```powershell
$machineSession = Open-VBoxMachineSession -Machine (Get-VBoxMachine -Name 'BuildAgent')
$credential = Get-Credential
$guestSession = New-VBoxGuestSession -MachineSession $machineSession -Credential $credential
try {
    Get-VBoxGuestSessionInformation -Session $guestSession
}
finally {
    Close-VBoxGuestSession -Session $guestSession
    Close-VBoxMachineSession -Session $machineSession
}
```

Guest sessions are registered as children of the machine session. Disposing the machine session closes every child guest session before unlocking the VM, then releases the console and guest COM references. Both child and parent disposal are idempotent. The `IGuest.CreateSession` and `IGuestSession` signatures are verified for VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24.

## Guest filesystem inspection

Authenticated guest sessions expose read-only `FileExists(path)` and `DirectoryExists(path)` checks. Both existence operations follow symbolic links and return a Boolean; `GetFileSize(path)` follows symbolic links and returns the file size in bytes. On VirtualBox 7.0 and later, `GetFreeSpace(path)` returns free bytes on the filesystem containing the path; VirtualBox 6.1 does not expose this method. These methods do not create, modify or remove guest files. The path is interpreted using the guest operating system's path rules.

PowerShell exposes these checks as `Test-VBoxGuestFile` and `Test-VBoxGuestDirectory`:

```powershell
Test-VBoxGuestFile -Session $guestSession -Path '/var/log/syslog'
Test-VBoxGuestDirectory -Session $guestSession -Path '/var/log'
Get-VBoxGuestFileSize -Session $guestSession -Path '/var/log/syslog'
Get-VBoxGuestFreeSpace -Session $guestSession -Path '/var/log'
```

The session must remain open for the duration of the query. Disposing the guest session or its parent machine session prevents further queries. The path is interpreted using the guest operating system's path rules. The `IGuestSession.FileExists`, `DirectoryExists` and `FileQuerySize` ABI signatures are verified for VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24; `FsQueryFreeSpace` is verified for 7.0.6, 7.1.8 and 7.2.24 only.

### Guest filesystem metadata

`VirtualBoxGuestSession.GetFileSystemInformation(path)` returns an immutable snapshot of the guest filesystem containing the path. The snapshot includes free and total size, block and sector sizes, serial number, remote/case-sensitive/read-only/compression capabilities, maximum component length, filesystem type, volume label and mount point. Values are read from the `IGuestFsInfo` interface inherited from `IFsInfo`; the returned COM interface is released deterministically after the snapshot is created.

This operation is available in VirtualBox 7.0.6, 7.1.8 and 7.2.24. VirtualBox 6.1.4 does not declare `IGuestSession.FsQueryInfo`, so the managed API reports `NotSupportedException` on that release rather than attempting an unsupported call.

PowerShell exposes the snapshot as `Get-VBoxGuestFileSystemInformation`:

~~~powershell
Get-VBoxGuestFileSystemInformation -Session $guestSession -Path '/var/log'
~~~

The FsQueryInfo method and inherited IFsInfo property signatures are checked against each supported 7.x generated COM contract.

### Bulk filesystem operations and ACL API parity

The managed API and PowerShell module expose FsObjRemoveArray, FsObjMoveArray, FsObjCopyArray and FsObjSetACL. Source paths are marshalled as SAFEARRAY(BSTR); move/copy flags are marshalled as SAFEARRAY(enum); destinations and ACL text are BSTR values. The move and copy flag values are reconciled against all four supported SDK releases.

Important runtime limitation: the upstream VirtualBox XIDL and GuestSessionImpl.cpp source revision ef93649c6efd5db409bb089931c680ee87aab1ea marks these four methods as not implemented and returns E_NOTIMPL. The SDK deliberately forwards the COM call and propagates the HRESULT rather than pretending success or permanently blocking a future VirtualBox implementation. On builds with that server implementation, callers should expect a COMException with E_NOTIMPL.

PowerShell entry points are Remove-VBoxGuestFileSystemObjects, Move-VBoxGuestFileSystemObjects, Copy-VBoxGuestFileSystemObjects and Set-VBoxGuestFileSystemObjectAcl. They support -WhatIf and -Confirm; a successful ShouldProcess decision does not imply server support.

The same upstream source revision marks the following guest-session members as not implemented: CurrentDirectory get/set, FileCopy, DirectoryCopy, FileCreateTemp, FileOpenEx, FsObjMove, SymlinkCreate, SymlinkExists and SymlinkRead. Their managed wrappers preserve the COM error; the presence of a method in the SDK does not imply that the installed VirtualBox Guest Control service implements it. Verify behavior against the exact installed VirtualBox release and Guest Additions.

The Files, Directories and Processes properties on VirtualBoxGuestSession are snapshots of child handles opened through this managed session instance. They are not direct projections of the raw IGuestSession.Files, IGuestSession.Directories and IGuestSession.Processes SAFEARRAY properties; those COM collection properties remain a separate API-coverage item.

## Guest process execution

`VirtualBoxGuestSession.StartProcess()` launches a guest executable with an argument array (each argument is passed separately, not shell-concatenated) and returns an owned `VirtualBoxGuestProcess` handle. The handle exposes the guest PID, VirtualBox process status, exit code, `WaitForExit(timeoutMilliseconds)`, and `Terminate()`. Keep the guest session open while the process is active, and dispose the process handle when it is no longer needed; disposing the parent guest session also disposes process handles created by that session.

PowerShell exposes process creation as `Start-VBoxGuestProcess`, with `-WhatIf` and `-Confirm` support:

```powershell
$process = Start-VBoxGuestProcess -Session $guestSession -ExecutablePath '/usr/bin/id' -ArgumentList @('-u') -TimeoutMilliseconds 30000
if (Wait-VBoxGuestProcess -Process $process -TimeoutMilliseconds 30000) { $process.ExitCode }
# If required: Stop-VBoxGuestProcess -Process $process -WhatIf
$process.Dispose()
```

VirtualBox 7.1 and later supports `-WorkingDirectory`. VirtualBox 6.1 and 7.0 do not expose the working-directory argument and reject it explicitly. Process creation uses empty environment-change and process-flag arrays by default; stdout/stderr capture and environment overrides are not enabled by this cmdlet yet.

## Guest file transfer

`CopyFileFromGuest(guestPath, hostPath)` copies a guest file to the host. `CopyFileToGuest(hostPath, guestPath)` copies a host file into the guest. Both operations wait for VirtualBox's progress object to complete and surface the operation's HRESULT on failure. They use the guest OS path syntax for guest paths and host OS path syntax for host paths. The default flags do not request overwrite; existing destinations are left to VirtualBox's default conflict handling.

PowerShell commands `Copy-VBoxGuestFileFromGuest` and `Copy-VBoxGuestFileToGuest` support `-WhatIf` and `-Confirm`:

```powershell
Copy-VBoxGuestFileFromGuest -Session $guestSession -GuestPath '/var/log/app.log' -HostPath 'C:\Temp\app.log' -WhatIf
Copy-VBoxGuestFileToGuest -Session $guestSession -HostPath 'C:\Temp\input.txt' -GuestPath '/tmp/input.txt' -WhatIf
```

File transfer is synchronous in this API surface: the command returns after the progress object reports completion or throws on failure. Keep the guest session open until the copy finishes.

## Guest directory and filesystem-object operations

`CreateDirectory(path, mode)` creates a guest directory; the default mode is octal `0777` (read/write/execute for user, group and others on Unix-like guests). `RemoveDirectory(path)` removes an empty directory. `RemoveDirectoryRecursive(path)` removes a directory tree and waits for VirtualBox progress to complete. `RemoveFileSystemObject(path)` removes a guest filesystem object using the Main API's generic `FsObjRemove` operation.

PowerShell exposes `New-VBoxGuestDirectory`, `Remove-VBoxGuestDirectory` (with `-Recurse`), and `Remove-VBoxGuestFileSystemObject`. All support `-WhatIf` and `-Confirm`; removal commands use high confirmation impact.

```powershell
New-VBoxGuestDirectory -Session $guestSession -Path '/tmp/work' -WhatIf
Remove-VBoxGuestDirectory -Session $guestSession -Path '/tmp/old-work' -Recurse -WhatIf
Remove-VBoxGuestFileSystemObject -Session $guestSession -Path '/tmp/work/result.txt' -WhatIf
```

## Guest filesystem metadata

`GetFileInformation(path, followSymlinks)` queries metadata for a guest filesystem object using `FsObjQueryInfo`. The immutable `VirtualBoxGuestFileInformation` snapshot includes object type, name, file attributes, logical and allocated sizes, raw VirtualBox access/birth/change/modification time values, user/group IDs and names, node/device identifiers, hard-link count, generation ID and user flags. Timestamp values are preserved as the raw `long` values returned by the VirtualBox API; the SDK does not reinterpret their epoch or units.

PowerShell exposes `Get-VBoxGuestFileInformation`; use `-NoFollowSymlinks` to query the link itself rather than its target.

```powershell
Get-VBoxGuestFileInformation -Session $guestSession -Path '/var/log/app.log'
Get-VBoxGuestFileInformation -Session $guestSession -Path '/var/log/current' -NoFollowSymlinks
```


## Guest directory enumeration

`VirtualBoxGuestSession.GetDirectoryContents(path, filter)` opens a guest directory, reads its entries, and closes the directory handle before returning. The filter uses DOS/NT wildcard syntax (`*` and `?`) and defaults to `*`. Each immutable `VirtualBoxGuestDirectoryEntry` contains the entry name and `VirtualBoxGuestFileSystemObjectType`, plus an optional `Information` snapshot (`VirtualBoxGuestFileInformation`) with attributes, logical/allocated sizes, raw timestamps, ownership, filesystem identifiers, hard-link count, generation ID and user flags. Entries returned by the supported COM adapters populate this metadata; the original two-argument managed constructor remains available for callers creating lightweight entries. The implementation uses the `IDirectory.Read` contract shared by VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24; `VBOX_E_OBJECT_NOT_FOUND` is treated as the normal end-of-directory result.

PowerShell exposes this as `Get-VBoxGuestDirectoryEntry`:

```powershell
Get-VBoxGuestDirectoryEntry -Session $guestSession -Path '/var/log' -Filter '*.log'
```

The guest session must remain open for the duration of the operation. Returned entries are detached immutable snapshots; the underlying directory COM object is closed and released before the cmdlet returns.


## Guest symbolic links and filesystem-object rename

`CreateSymbolicLink(path, target, type)` creates a guest link; the target may be relative to the link's location. `VirtualBoxGuestSymbolicLinkType` distinguishes unknown, directory and file targets (important mainly for Windows guests). `SymbolicLinkExists(path)` checks whether a path identifies a link, and `ReadSymbolicLink(path)` returns its stored target. These operations depend on Guest Additions support; VirtualBox documents `E_NOTIMPL` for implementations that do not provide them.

`RenameFileSystemObject(oldPath, newPath, replace)` renames a file, directory or link within the guest. Replacement is opt-in and follows VirtualBox's `FsObjRenameFlag.Replace` behavior; directories are not replaced. PowerShell exposes these operations through `New-VBoxGuestSymbolicLink`, `Test-VBoxGuestSymbolicLink`, `Get-VBoxGuestSymbolicLinkTarget` and `Rename-VBoxGuestFileSystemObject`. Mutating cmdlets support `-WhatIf` and `-Confirm`.

```powershell
New-VBoxGuestSymbolicLink -Session $guestSession -Path '/tmp/current' -Target '../releases/current' -Type Directory -WhatIf
Test-VBoxGuestSymbolicLink -Session $guestSession -Path '/tmp/current'
Get-VBoxGuestSymbolicLinkTarget -Session $guestSession -Path '/tmp/current'
Rename-VBoxGuestFileSystemObject -Session $guestSession -Path '/tmp/current' -NewPath '/tmp/previous' -WhatIf
```


## Guest file byte transfers

`VirtualBoxGuestSession.ReadFile(path, bufferSize, timeoutMilliseconds)` opens an existing guest file for read access, obtains its reported size, and reads it in bounded chunks. It returns a managed `byte[]` and rejects files larger than the maximum managed array size. `WriteFile(path, contents, creationMode, bufferSize, timeoutMilliseconds)` creates or replaces the destination and writes the supplied bytes in bounded chunks, handling partial writes and returning the number of bytes written. A zero timeout follows the VirtualBox API's infinite-wait convention; the defaults are a 64 KiB buffer and 30 seconds.

The implementation uses `IGuestSession.FileOpen` and the inherited `IFile` read/write/query-size/close methods. Byte data is marshalled as `SAFEARRAY(VT_UI1)` and both the file COM object and every SAFEARRAY are released deterministically. `creationMode` is the guest OS's UNIX-style creation mask (ignored or interpreted on a best-effort basis by some guest OSes).

PowerShell exposes path-based byte operations through `Read-VBoxGuestFile` and `Write-VBoxGuestFile`:

```powershell
[byte[]]$bytes = Read-VBoxGuestFileHandle -Session $guestSession -Path '/tmp/source.bin'
Write-VBoxGuestFileHandle -Session $guestSession -Path '/tmp/copy.bin' -Contents $bytes -WhatIf
```


### Resizing an existing guest file

`SetFileSize(path, size)` opens an existing guest file for write access and applies `IFile.SetSize`. A smaller size truncates the file; a larger size extends it according to the guest filesystem's semantics. The size is a non-negative 64-bit byte count. The operation does not create a missing file. PowerShell exposes it as `Set-VBoxGuestFileSize`, with `-WhatIf` and `-Confirm` support.

```powershell
Set-VBoxGuestFileSize -Session $guestSession -Path '/tmp/archive.bin' -Size 1048576 -WhatIf
```

The file handle is closed and its COM reference released deterministically, including when the resize operation fails. All four supported release contracts inherit the same `IFile.SetSize(Int64)` ABI.


## Generic guest filesystem-object existence

`FileSystemObjectExists(path, followSymlinks)` checks for any filesystem object at a guest path, rather than limiting the query to regular files or directories. `followSymlinks` controls whether the final symbolic link is followed. PowerShell exposes this through `Test-VBoxGuestFileSystemObject` with an optional `-FollowSymlinks` switch.


## Temporary guest directories

`CreateTemporaryDirectory(templateName, path, mode, secure)` asks Guest Additions to create a unique temporary directory and returns its full guest path. The template must contain at least one `X`; the first consecutive run is replaced with random alphanumeric characters. The default mode is decimal 448 (octal `0700`), the recommended private-directory mode. `path` may be empty to use the guest's default temporary directory. With `secure: true`, creation fails if the requested secure ownership/path guarantees cannot be met; the mode is then ignored.

PowerShell exposes this through `New-VBoxGuestTemporaryDirectory`, which supports `-WhatIf` and `-Confirm`.


### Creating parent directories

`CreateDirectory(path, mode, createParents)` can request VirtualBox's `DirectoryCreateFlag.Parents` behavior. When enabled, existing directories are accepted and missing parent directories are created as needed. PowerShell exposes this through `New-VBoxGuestDirectory -CreateParents`.

Guest-session enum flag arrays are marshalled as `SAFEARRAY(VT_I4)` (directory creation, recursive removal, file-copy and process-creation flags); BSTR arrays are reserved for actual string arguments and environment entries.


## Guest-session environment variables

`ScheduleEnvironmentVariable(name, value)` and `UnscheduleEnvironmentVariable(name)` manage environment overrides for processes subsequently started in the guest session; they do not mutate the guest's global environment. `GetBaseEnvironmentVariable(name)` and `BaseEnvironmentVariableExists(name)` query the guest's base environment, before scheduled overrides.

PowerShell exposes these operations as `Set-VBoxGuestEnvironmentVariable`, `Remove-VBoxGuestEnvironmentVariable`, `Get-VBoxGuestBaseEnvironmentVariable` and `Test-VBoxGuestBaseEnvironmentVariable`. Mutating cmdlets support `-WhatIf` and `-Confirm`.

## Explicit-offset guest file I/O

`VirtualBoxGuestSession.ReadFileAt(path, offset, count, timeoutMilliseconds)` reads up to the requested number of bytes from a 64-bit byte offset. `WriteFileAt(path, offset, contents, timeoutMilliseconds)` writes the complete byte array beginning at that offset and reports the number of bytes written. These operations use the inherited `IFile.ReadAt` and `IFile.WriteAt` methods, so they do not depend on or mutate the file handle's current seek position. The file must already exist; reads open it read-only and writes open it write-only with `OpenExisting`. Writes are sent in bounded 64 KiB chunks and retry partial progress. The PowerShell equivalents are `Read-VBoxGuestFileAt` and `Write-VBoxGuestFileAt`; the write cmdlet supports `-WhatIf` and `-Confirm`.



## Managed session child collections

`VirtualBoxGuestSession.Files`, `.Directories`, and `.Processes` return read-only snapshots of the file, directory, and process handles currently owned by that managed session. Disposing a child handle removes it from subsequent snapshots; previously returned snapshots remain unchanged. These are managed-handle collections, not a live enumeration of objects opened by unrelated raw COM clients.

## Enumerating guest processes

`VirtualBoxGuestSession.GetProcessIds()` returns a point-in-time snapshot of process identifiers exposed by the VirtualBox `IGuestSession.Processes` SAFEARRAY property. It is distinct from the managed `Processes` property, which contains only process handles opened and owned by this `VirtualBoxGuestSession` instance. Use `GetProcess(processId)` to acquire an owned handle for a process returned by the snapshot. Processes may exit between enumeration and handle acquisition, so callers must handle the normal process-not-found race. The COM interface SAFEARRAY and each returned `IProcess` reference are released deterministically after PID extraction. The `Processes` property ABI is verified for VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24.

## Guest temporary files

`VirtualBoxGuestSession.CreateTemporaryFile(templateName, path, mode, secure)` creates a uniquely named file in an absolute guest directory. The template must contain at least one `X`; the first consecutive group is replaced with random alphanumeric characters. The default mode is decimal `384` (`0600`), and secure creation defaults to `true`. In secure mode the guest API ignores the mode and may reject guest OSes that cannot guarantee the requested security. The SDK reads the created file's guest filename and closes the creation handle before returning the path; call `OpenFile` or `OpenFileEx` if a live handle is needed. `New-VBoxGuestTemporaryFile` exposes the operation with `-WhatIf` and `-Confirm`.

## Persistent guest-file handles

`VirtualBoxGuestSession.OpenFileEx(path, accessMode, openAction, sharingMode, creationMode)` uses the extended Guest Control open operation and exposes the VirtualBox `FileSharingMode` values (`Read`, `Write`, `ReadWrite`, `Delete`, `ReadDelete`, `WriteDelete`, and `All`). Upstream XIDL currently documents this parameter as ignored by all guest OS implementations and recommends `All`; that is the default. The existing `OpenFile` method continues to use the original `FileOpen` COM operation. `Open-VBoxGuestFileEx` exposes the extended operation in PowerShell. The `FileOpenExFlag` array currently contains the SDK-defined `None` value for every supported release.

`VirtualBoxGuestSession.OpenFile(path, accessMode, openAction, creationMode)` returns an owned `VirtualBoxGuestFile`. The handle supports sequential `Read`, bounded/partial-write-safe `Write`, `Seek` relative to the beginning/current position/end, `GetSize`, and `SetSize`. Dispose the handle (or call `Close`) when finished. The parent guest session also tracks open handles and closes them before closing the guest session, so a handle cannot outlive its owning session. The PowerShell surface is `Open-VBoxGuestFile` and `Open-VBoxGuestFileEx`, `Get-VBoxGuestFileHandleInformation`, `Read-VBoxGuestFileHandle`, `Read-VBoxGuestFileHandleAt`, `Write-VBoxGuestFileHandle`, `Write-VBoxGuestFileHandleAt`, `Seek-VBoxGuestFileHandle`, `Get-VBoxGuestFileHandleLength`, `Set-VBoxGuestFileHandleLength`, and `Close-VBoxGuestFileHandle`.


`VirtualBoxGuestFile.ReadAt(offset, count, timeoutMilliseconds)` and `WriteAt(offset, contents, timeoutMilliseconds, bufferSize)` perform explicit-offset I/O against the already-open handle. They call inherited `IFile.ReadAt` and `IFile.WriteAt` directly and do not change the handle's current sequential offset. Reads return up to the requested count; writes retry partial progress in bounded chunks and return the total number of bytes written. The PowerShell equivalents are `Read-VBoxGuestFileHandleAt` and `Write-VBoxGuestFileHandleAt`; the write cmdlet supports `-WhatIf` and `-Confirm`.


`VirtualBoxGuestFile.GetInformation()` returns an immutable snapshot containing the COM handle ID, initial size, current byte offset, lifecycle status, guest filename, creation mode, open action and access mode. `Get-VBoxGuestFileHandleInformation` exposes the same snapshot in PowerShell.


`VirtualBoxGuestFile.QueryInfo()` calls `IFile.QueryInfo` and returns the existing immutable `VirtualBoxGuestFileInformation` filesystem-object snapshot (type, attributes, size/allocation, timestamps, ownership and filesystem identifiers). `Get-VBoxGuestFileHandleObjectInformation` exposes this through PowerShell.


`VirtualBoxGuestFile.SetAcl(acl, mode)` forwards the ACL string and numeric mode unchanged to `IFile.SetACL`; it does not reinterpret guest-OS ACL syntax. The PowerShell `Set-VBoxGuestFileAcl` cmdlet exposes the same operation and supports `-WhatIf`/`-Confirm`. Supply ACL syntax and mode values appropriate to the guest operating system and its VirtualBox guest additions.


### Guest-file event notifications

`VirtualBoxGuestFile.SubscribeEvents()` registers a listener with the open file's `IFile.EventSource`. By default it subscribes to `OnGuestFileStateChanged`, `OnGuestFileOffsetChanged`, `OnGuestFileRead`, `OnGuestFileWrite`, and `OnGuestFileSizeChanged`; callers may provide a non-empty, duplicate-free subset. `WaitForEvent(timeoutMilliseconds)` waits for one notification and returns an immutable `VirtualBoxGuestFileEvent` containing its event type, or null when the wait expires. The runtime acknowledges each received event with `IEventSource.EventProcessed` before returning the snapshot; detailed event payloads are not exposed by this initial notification surface.

PowerShell exposes this through `Register-VBoxGuestFileEvent`, `Wait-VBoxGuestFileEvent`, and `Unregister-VBoxGuestFileEvent`. Dispose the subscription when finished. The owning `VirtualBoxGuestFile` also tracks subscriptions and unregisters/releases them before closing the underlying file handle, including when the parent guest session is disposed.


## Persistent guest-directory handles

`VirtualBoxGuestSession.OpenDirectory(path, filter)` opens a reusable directory handle instead of materialising the complete result set. `VirtualBoxGuestDirectory.ReadNext()` returns one immutable `VirtualBoxGuestDirectoryEntry`, or null at end of enumeration. `Read(maximumEntries)` reads a bounded batch, and `Rewind()` resets the cursor to the first matching entry on VirtualBox 7.1.8 and later. VirtualBox 6.1.4 and 7.0.6 do not expose `IDirectory.Rewind`, so the method throws `NotSupportedException` on those releases. The handle exposes its requested `Path` and `Filter` and implements `IDisposable`/`Close()`.

PowerShell provides `Open-VBoxGuestDirectory`, `Read-VBoxGuestDirectory`, `Reset-VBoxGuestDirectory`, and `Close-VBoxGuestDirectory`. The directory remains open between reads; callers should close it when finished. Its owning guest session tracks all open directory handles and disposes them before closing the session. The existing `GetDirectoryContents()` convenience method remains available for callers that prefer a fully materialised list.


## Moving guest filesystem objects

`VirtualBoxGuestSession.MoveFileSystemObject(sourcePath, destinationPath, options)` wraps `IGuestSession.FsObjMove` and waits for the returned VirtualBox progress object to complete. The operation is available through all four supported release adapters. Options map to the SDK's `FsObjMoveFlag` values:

- `Replace`: replace an existing destination where the guest filesystem permits it.
- `FollowLinks`: follow symbolic links while moving.
- `AllowDirectoryMoves`: permit moving directories.

PowerShell exposes the operation as `Move-VBoxGuestFileSystemObject`. It supports `-WhatIf` and `-Confirm`; use the explicit switches `-Replace`, `-FollowLinks`, and `-AllowDirectoryMoves` to opt into the corresponding guest-side behavior.


## Guest-session paths

`VirtualBoxGuestSession` exposes the guest's `CurrentDirectory` (read/write), `UserHome`, `UserDocuments`, and `PathStyle` properties. Setting `CurrentDirectory` changes the working directory used by subsequent guest-session filesystem operations; it does not change the working directory of processes that have already started. `MountPoints` returns a snapshot of the guest mount-point paths on VirtualBox 7.1 and later. On VirtualBox 6.1 and 7.0, reading `MountPoints` throws `NotSupportedException` rather than returning an empty list.

PowerShell exposes these values through `Get-VBoxGuestSessionPath`. Use `Set-VBoxGuestSessionCurrentDirectory -Session $session -Path <guest-path>` to update the directory; the cmdlet supports `-WhatIf` and `-Confirm`. `PathStyle` reports the guest path convention (`Dos`, `Unix`, or `Unknown`).


## Guest process stream I/O

`StartProcess` accepts `VirtualBoxGuestProcessOutputOptions.CaptureStandardOutput` and/or `CaptureStandardError`. These map to the Main API's `WaitForStdOut` and `WaitForStdErr` process-creation flags; output must be requested when the process is created. `VirtualBoxGuestProcess.ReadOutput` reads bytes from standard output or standard error using the API's pipe handles. `WriteInput` sends bytes to standard input, retries partial writes, and can send EOF separately after all bytes have been accepted. Reads return raw bytes so callers control text encoding.

PowerShell exposes `-OutputOptions` on `Start-VBoxGuestProcess`, `Read-VBoxGuestProcessOutput -Stream StandardOutput|StandardError`, and `Write-VBoxGuestProcessInput` (with `-EndOfFile`, `-BufferSize`, `-WhatIf`, and `-Confirm`).


`VirtualBoxGuestProcess` also exposes `ExecutablePath`, `Name`, `Arguments`, and `Environment` snapshots. Argument and environment entries remain separate strings; environment entries are returned as `NAME=value` strings rather than being split, preserving values that contain `=`. Use `Get-VBoxGuestProcessInformation` for a PowerShell object projection of this metadata and the current process status.


## Guest-session environment snapshots

`EnvironmentBase` returns the base environment as raw strings, and `EnvironmentChanges` returns the session's scheduled changes. The latter can be replaced as a complete list; entries are passed through unchanged so values containing additional `=` characters are preserved. Existing `ScheduleEnvironmentVariable`, `UnscheduleEnvironmentVariable`, `GetBaseEnvironmentVariable`, and `BaseEnvironmentVariableExists` methods remain available for targeted changes and lookups. PowerShell exposes `Get-VBoxGuestSessionEnvironment` and the `-WhatIf`-aware `Set-VBoxGuestSessionEnvironmentChanges`.


`VirtualBoxGuestSession.GetProcess(pid)` retrieves an owned process interface for a process associated with the session, including processes not created by the current wrapper instance. The session tracks the returned handle and disposes it with its other child process handles. PowerShell exposes this through `Get-VBoxGuestProcess -Session $session -ProcessId <pid>`.


`VirtualBoxGuestProcess.WaitForAny` exposes `IProcess.WaitForArray` with typed `VirtualBoxGuestProcessWaitForFlag` values and a `VirtualBoxGuestProcessWaitResult`. Duplicate wait flags are removed; empty or undefined flag sets are rejected. PowerShell exposes the same operation as `Wait-VBoxGuestProcessAny`.


`VirtualBoxGuestSession.WaitForAny` exposes `IGuestSession.WaitForArray` with typed `VirtualBoxGuestSessionWaitForFlag` values and a `VirtualBoxGuestSessionWaitResult`. Duplicate flags are removed; empty or undefined flag sets are rejected. PowerShell exposes this as `Wait-VBoxGuestSessionAny`.


`VirtualBoxGuestSession.Id` and `ProtocolVersion` expose the session identifier and negotiated Guest Control protocol version. PowerShell surfaces these alongside the existing session snapshot through `Get-VBoxGuestSessionInformation`.


### Guest-session identity

`VirtualBoxGuestSession.Id` exposes the VirtualBox guest-session identifier, and `VirtualBoxGuestSession.ProtocolVersion` exposes the negotiated Guest Additions protocol version. Both are queried from the live session through the version-specific Main API adapter; access after disposal throws `ObjectDisposedException`.


## Per-process environment overrides

`VirtualBoxGuestSession.StartProcess` and `Start-VBoxGuestProcess` accept an optional `Environment` collection. Each entry must use `NAME=value` format; values may contain additional `=` characters. The supplied entries are passed to `IGuestSession.ProcessCreate` as that process' environment array and do not modify the guest session's scheduled environment changes. The environment is forwarded for all supported SDK adapters (6.1.4, 7.0.6, 7.1.8 and 7.2.24).

```powershell
$process = Start-VBoxGuestProcess -Session $session `
    -ExecutablePath '/usr/bin/env' `
    -Environment @('LANG=en_GB.UTF-8', 'APP_MODE=maintenance')
```

The process factory receives a defensive snapshot of the entries. Invalid entries (missing a non-empty name before the first `=`, or containing a null character) are rejected before COM is called. Legacy guest-session factories that do not expose the extended process-creation callback reject non-empty environment overrides rather than silently ignoring them.


`VirtualBoxGuestSession.StartProcessEx(...)` uses `IGuestSession.ProcessCreateEx` and accepts a `cpuAffinity` list of guest CPU numbers. The upstream API currently exposes only `ProcessPriority.Default`; affinity is best-effort and may be ignored by Guest Additions or the guest OS. VirtualBox 6.1.4 and 7.0.6 do not expose the working-directory parameter on `ProcessCreateEx`, so specifying `workingDirectory` with this method is rejected on those releases. `Start-VBoxGuestProcessEx` exposes the extended operation with `-CpuAffinity`, `-WhatIf`, and `-Confirm`.

## Guest process creation flags

`VirtualBoxGuestSession.StartProcess` and `Start-VBoxGuestProcess` expose `CreationOptions` for the Guest Control `ProcessCreateFlag` values: wait only for process start, ignore orphaned processes, hidden-window execution, user-profile loading, stdout/stderr wait support, argument expansion and unquoted arguments. The managed values are reconciled against the generated COM contracts for VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24.

```powershell
$options = [VirtualBox.Runtime.VirtualBoxGuestProcessCreationOptions]::Hidden -bor `
    [VirtualBox.Runtime.VirtualBoxGuestProcessCreationOptions]::WaitForProcessStartOnly
$process = Start-VBoxGuestProcess -Session $session -ExecutablePath 'C:\Tools\worker.exe' `
    -CreationOptions $options -Environment @('APP_MODE=worker')
```

The COM `ProcessCreate` flags argument is a SAFEARRAY of individual enum values, not a combined integer bitmask. The runtime therefore expands the managed flags into distinct SDK enum values and deduplicates stdout/stderr capture flags when the convenience `OutputOptions` and `CreationOptions` overlap.


## Typed guest process status

`VirtualBoxGuestProcess.Status` remains the raw integer for compatibility. `StatusKind` provides the corresponding `VirtualBoxGuestProcessStatus` enum (`Starting`, `Started`, `Paused`, `Terminating`, normal/abnormal termination, timeout states, `Down` and `Error`). The enum values are verified against all four supported SDK releases. Unknown future values are preserved as unnamed enum values and remain available through the raw `Status` property.


## Bulk host/guest filesystem transfer

`VirtualBoxGuestSession.CopyFromGuest(sources, filters, flags, destination)` copies multiple guest files/directories to the host; `CopyToGuest` performs the reverse. `sources`, `filters`, and `flags` are parallel arrays with exactly one entry per source. Filters use DOS/NT `*` and `?` wildcards. Each flags entry is passed as a comma-separated string to Guest Additions; the upstream XIDL currently leaves the flag list unspecified, so the SDK deliberately preserves caller-supplied strings instead of inventing an enum. A source ending in a path delimiter copies that directory's contents rather than the directory itself. Both operations wait for the returned progress object to finish and propagate its result. The PowerShell commands `Copy-VBoxGuestFileSystemObjectsFromGuest` and `Copy-VBoxGuestFileSystemObjectsToGuest` support `-WhatIf` and `-Confirm`.

## Host/guest directory transfer

`VirtualBoxGuestSession.CopyDirectoryFromGuest(guestPath, hostPath, options)` copies a guest directory tree to the host. `CopyDirectoryToGuest(hostPath, guestPath, options)` copies a host directory tree into the guest. Both wait for the Guest Control progress result and propagate operation failures. The `VirtualBoxGuestDirectoryCopyOptions` flags are shared with guest-to-guest directory copy: `CopyIntoExisting`, `Recursive`, and `FollowLinks`. VirtualBox 6.1.4 supports only `CopyIntoExisting`; recursive and follow-link options are available from VirtualBox 7.0 onward. Host paths use the host OS path syntax and guest paths use the guest OS path syntax.

PowerShell commands `Copy-VBoxGuestDirectoryFromGuest` and `Copy-VBoxGuestDirectoryToGuest` expose these operations, including `-Options`, `-WhatIf`, and `-Confirm`:

```powershell
Copy-VBoxGuestDirectoryFromGuest -Session $guestSession -GuestPath '/var/log/app' -HostPath 'C:\Temp\app' -Options Recursive -WhatIf
Copy-VBoxGuestDirectoryToGuest -Session $guestSession -HostPath 'C:\Temp\payload' -GuestPath '/tmp/payload' -Options Recursive -WhatIf
```

## Guest-to-guest file and directory copy

`VirtualBoxGuestSession.CopyFile` and `CopyDirectory` expose the guest-to-guest Main API operations without routing file contents through the host. The PowerShell commands `Copy-VBoxGuestFile` and `Copy-VBoxGuestDirectory` expose them and support `-WhatIf`/`-Confirm`.

**Upstream implementation limitation:** the VirtualBox XIDL currently marks `IGuestSession.FileCopy` and `IGuestSession.DirectoryCopy` as `E_NOTIMPL`. These SDK methods preserve the ABI and propagate that HRESULT; do not assume guest-to-guest copying is available in current Guest Additions. Use `CopyFromGuest`/`CopyToGuest` for bulk host/guest file transfers, and `CopyDirectoryFromGuest`/`CopyDirectoryToGuest` for recursive directory transfers. The file-copy options (`NoReplace`, `FollowLinks`, `Update`) and directory-copy options (`CopyIntoExisting`, `Recursive`, `FollowLinks`) are retained for forward compatibility; VirtualBox 6.1.4 exposes only the first directory flag, with the additional flags present from 7.0 onward.


## Guest-session event notifications

`VirtualBoxGuestSession.SubscribeEvents()` registers a listener with the session's `IGuestSession.EventSource`. This source exposes exactly two session categories: `OnGuestSessionStateChanged` and `OnGuestSessionRegistered`. By default the SDK subscribes to both; pass a non-empty collection of `VirtualBoxGuestSessionEventType` values to restrict them. Duplicate or undefined values are rejected. Guest-process notifications are a separate `IProcess.EventSource` contract and use `VirtualBoxGuestProcessEventType`; they are not valid guest-session event categories.

Call `WaitForEvent(timeoutMilliseconds)` on the returned `VirtualBoxGuestSessionEventSubscription` to retrieve one immutable `VirtualBoxGuestSessionEvent` or `null` when the timeout expires. `OnGuestSessionRegistered` includes `SessionId` and `Registered`; `OnGuestSessionStateChanged` includes `SessionId`, raw numeric `Status` and structured `Error` (`VirtualBoxErrorInfo`) with `ErrorMessage` as a convenience projection. `Error` is copied from the native `IVirtualBoxErrorInfo` interface, including its optional `Next` chain; no COM error-info or session pointer is retained. The timeout is expressed in milliseconds and cannot exceed `Int32.MaxValue`. The event payload is read before the event is acknowledged with `IEventSource.EventProcessed`.

Dispose the subscription when it is no longer needed. The guest session owns subscriptions created through `SubscribeEvents()` and disposes them before closing the underlying COM session, including when the session itself is disposed. The subscription does not expose raw COM event or listener pointers.


## Remote guest-session file and directory collections

`GetFileHandles()` and `GetDirectoryNames()` return immutable, point-in-time snapshots of the remote `IGuestSession.Files` and `IGuestSession.Directories` COM collections. The file snapshot contains each open file's VirtualBox identifier and guest-side filename. The directory snapshot contains each open directory's guest-side directory name. The runtime releases every COM interface reference acquired while reading these arrays; the returned values are managed snapshots and do not own or close the remote handles.

These APIs are deliberately distinct from the existing `Files` and `Directories` properties on `VirtualBoxGuestSession`, which track managed file and directory handles created and owned by the current PowerShell/.NET client. The remote collection reflects the SDK's actual COM collection at the instant of the query and can change immediately afterward.


## Guest-directory event notifications

VirtualBox 7.1.8 and 7.2.24 expose `IDirectory.EventSource` for open guest-directory handles. `VirtualBoxGuestDirectory.SubscribeEvents()` subscribes to `OnGuestDirectoryRegistered`, `OnGuestDirectoryStateChanged` and `OnGuestDirectoryRead` by default; callers may select a non-empty subset. `WaitForEvent(timeoutMilliseconds)` returns an immutable `VirtualBoxGuestDirectoryEvent` or `null` on timeout.

The event includes `Type`; category-specific payloads are populated as follows:

- `OnGuestDirectoryRegistered`: `Registered`.
- `OnGuestDirectoryStateChanged`: raw numeric `Status` and structured `Error` (`VirtualBoxErrorInfo`), with `ErrorMessage` as a convenience text projection.
- `OnGuestDirectoryRead`: `Path`, immutable `ObjectInformation` (`VirtualBoxGuestFileInformation`), `Owner` and the raw `Groups` string.

The raw directory status is preserved so newer enum values are not lost. `Error` is copied from the native `IVirtualBoxErrorInfo` COM interface into a managed `VirtualBoxErrorInfo` snapshot, including its optional `Next` chain. Filesystem metadata is copied from the event's `IFsObjInfo` interface. The current upstream XIDL declares `Groups` as a single `wstring` (not a SAFEARRAY); its source notes that array support is a future TODO, so this property preserves the raw string and does not claim to enumerate every group. BSTR and interface values are converted before the native event is acknowledged. No directory or metadata COM interface pointer is retained in the returned event.

The subscription owns its event source and listener references. The directory owns subscriptions created through it and disposes them before closing the directory handle. Earlier SDK releases do not expose this event source and throw `NotSupportedException` when subscription is requested.


## Guest-process event notifications

Every supported SDK release exposes `IProcess.EventSource`. `VirtualBoxGuestProcess.SubscribeEvents()` subscribes to process registration, state changes, standard-input notifications and output notifications by default; callers may supply a non-empty subset of the four `VirtualBoxGuestProcessEventType` categories. `WaitForEvent(timeoutMilliseconds)` returns an immutable `VirtualBoxGuestProcessEvent` or `null` on timeout.

Every event includes `Type` and the guest `ProcessId`. Event-specific fields are populated only for their matching category:

- `OnGuestProcessRegistered`: `Registered`.
- `OnGuestProcessStateChanged`: raw numeric `Status` and structured `Error` (`VirtualBoxErrorInfo`), with `ErrorMessage` as a convenience text projection.
- `OnGuestProcessInputNotify`: raw numeric `InputStatus`, I/O `Handle` and byte count `Processed`. The upstream XIDL currently marks this event as not implemented, so callers should not expect VirtualBox to emit it.
- `OnGuestProcessOutput`: I/O `Handle`, byte count `Processed` and `Data`.

The raw status values are retained so newer VirtualBox enum values are not lost by an older managed SDK. `Error` is copied from the native `IVirtualBoxErrorInfo` COM interface into a managed `VirtualBoxErrorInfo` snapshot with result code/detail, interface identifier, component, text and the optional `Next` error chain; no COM error-info pointer is retained. `Data` returns a defensive byte-array copy; modifying it does not change the event snapshot. The process COM interface pointer carried by the native event is not exposed or retained—the stable process identifier is returned instead. Unknown future event categories retain their category and process identifier without inventing category-specific fields.

The process owns subscriptions created through it and disposes them before releasing its COM process reference. Event listeners are unregistered and their COM pointers/references released deterministically. Payload fields are read before `IEventSource.EventProcessed` acknowledges the native event, and the event's owned COM reference is released after conversion.
