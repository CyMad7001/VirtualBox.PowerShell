# IMedium lock-token lifecycle

`IMedium.LockRead` and `IMedium.LockWrite` return an owned `IToken` interface pointer. The token is the lock lifetime: `IToken.Abandon()` releases it explicitly, and releasing the final COM reference is the fallback unlock path documented by the SDK.

The runtime adopts the returned pointer into `ComObjectLease<IToken>`, exposes it as `VirtualBoxMediumLock`, calls `Abandon()` on deterministic disposal, and releases the owned RCW reference in a `finally` path. The lock handle's finalizer releases the token reference without making an explicit COM method call. The medium wrapper tracks active lock handles and refuses to close the medium until they are released. All `WithMedium` dispatch is synchronized with `Dispose`, so a concurrent close cannot race a medium COM operation.

The lock methods and `IToken.Abandon` are present with matching interface identity across the supported release families. Oracle's SDK references document the token behavior:

- [VirtualBox 6.1.50 SDK Reference](https://download.virtualbox.org/virtualbox/6.1.50/SDKRef.pdf)
- [VirtualBox 7.0.0 SDK Reference](https://download.virtualbox.org/virtualbox/7.0.0/SDKRef.pdf)
- [VirtualBox 7.1.0 SDK Reference](https://download.virtualbox.org/virtualbox/7.1.0/SDKRef.pdf)
- [VirtualBox 7.2.2 SDK Reference](https://download.virtualbox.org/virtualbox/7.2.2/SDKRef.pdf)

The opt-in installed-server integration test acquires read and write locks, verifies the corresponding medium states, confirms disposal is rejected while a lock is active, and verifies the medium returns to `Created` after token release.
