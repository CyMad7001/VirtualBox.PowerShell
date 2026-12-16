namespace VirtualBox.Generator.Discovery;

/// <summary>Combined output of XIDL/COM identity and COM vtable layout reconciliation.</summary>
public sealed record ComDiscoveryReport(
    string SchemaVersion,
    string XidlVersion,
    string ComInventorySchemaVersion,
    ComInterfaceReconciliation InterfaceReconciliation,
    ComVtableLayoutResolution VtableLayouts,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics,
    bool IsCompatible);
