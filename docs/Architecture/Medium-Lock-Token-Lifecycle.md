# IMedium lock-token lifecycle

`IMedium.LockRead` and `IMedium.LockWrite` return an owned `IToken` interface pointer. The token is the lock lifetime: `IToken.Abandon()` releases it explicitly, and releasing the final COM reference is the fallback unlock path documented by the SDK.

The runtime adopts the returned pointer into `ComObjectLease<IToken>` and exposes it as `VirtualBoxMediumLock`. Deterministic disposal calls `Abandon()` first and releases the owned RCW reference only after that call succeeds. If `Abandon()` fails, the token and medium active-lock guard remain intact so the caller can retry. The finalizer makes a best-effort `Abandon()` attempt as a last resort. The SDK warns that merely dropping the final object reference can trigger asynchronous cleanup (COM may take several minutes to detect the lost client), so explicit disposal is required for deterministic release. The medium wrapper tracks active lock handles and refuses to close the medium until they are released. All `WithMedium` dispatch is synchronized with `Dispose`, so a concurrent close cannot race a medium COM operation.

The lock methods and `IToken.Abandon` are present with matching interface identity across the supported release families. Oracle's SDK references document the token behavior:

- [VirtualBox 6.1.50 SDK Reference](https://download.virtualbox.org/virtualbox/6.1.50/SDKRef.pdf)
- [VirtualBox 7.0.0 SDK Reference](https://download.virtualbox.org/virtualbox/7.0.0/SDKRef.pdf)
- [VirtualBox 7.1.0 SDK Reference](https://download.virtualbox.org/virtualbox/7.1.0/SDKRef.pdf)
- [VirtualBox 7.2.2 SDK Reference](https://download.virtualbox.org/virtualbox/7.2.2/SDKRef.pdf)

The opt-in installed-server integration test acquires read and write locks, verifies the corresponding medium states, confirms disposal is rejected while a lock is active, and verifies the medium returns to `Created` after token release.
