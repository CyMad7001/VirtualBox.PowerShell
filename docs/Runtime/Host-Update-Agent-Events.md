# Host update-agent events

VirtualBox 7.0.6, 7.1.8 and 7.2.24 expose `IUpdateAgent.EventSource`. The runtime provides `VirtualBoxHostUpdateAgentEventSubscription` and `VirtualBoxHostUpdateAgentExtensions.SubscribeToHostUpdateAgentEvents` for the Host, ExtensionPack and GuestAdditions update agents.

The event categories and payloads are:

| Event | `VBoxEventType` | Payload |
|---|---:|---|
| `OnUpdateAgentAvailable` | 112 | `Version`, raw `Channel`, raw `Severity`, `DownloadURL`, `WebURL`, `ReleaseNotes` |
| `OnUpdateAgentError` | 113 | `Msg`, `RcError` |
| `OnUpdateAgentSettingsChanged` | 114 | `AttributeHint` |
| `OnUpdateAgentStateChanged` | 115 | raw `State` |

The payload model keeps enum-like values as raw integers so newer values are not lost. Strings are copied from COM-owned BSTRs. `WaitForEvent` returns `null` when its timeout expires. Dispose unregisters the listener and releases the listener pointer, listener RCW and event-source RCW; event acknowledgements are issued in a `finally`-equivalent path even when payload decoding fails.

PowerShell lifecycle:

```powershell
$subscription = Register-VBoxHostUpdateAgentEvent -Kind Host
try {
    $event = Wait-VBoxHostUpdateAgentEvent -Subscription $subscription -TimeoutMilliseconds 5000
    if ($null -ne $event) { $event }
}
finally {
    Unregister-VBoxHostUpdateAgentEvent -Subscription $subscription
}
```

Pass `-EventType` to restrict registration to selected categories. The default registers all four. VirtualBox 6.1.4 has no `IUpdateAgent` or update-agent event interfaces; the managed operation throws `NotSupportedException` there.

The event interface IIDs and event values are verified against the official upstream XIDL for 7.0.6, 7.1.8 and 7.2.24. The implementation is also covered by generated COM interface IID tests; runtime behavior is subject to the CI run recorded in the implementation checkpoint.
