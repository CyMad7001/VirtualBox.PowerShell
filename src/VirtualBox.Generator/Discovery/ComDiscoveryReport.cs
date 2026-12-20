namespace VirtualBox.Generator.Discovery;

/// <summary>Combined XIDL type validation and XIDL/COM ABI reconciliation evidence.</summary>
public sealed record ComDiscoveryReport(
    string SchemaVersion,
    string XidlVersion,
    string ComInventorySchemaVersion,
    ApiTypeIndex TypeIndex,
    ComTypeValidationResult TypeValidation,
    ComInterfaceReconciliation InterfaceReconciliation,
    ComCoclassReconciliation CoclassReconciliation,
    ComVtableLayoutResolution VtableLayouts,
    ComMethodReconciliation MethodReconciliation,
    ComTypeLayoutResolution UserDefinedTypeLayouts,
    ComTypeReferenceResolution TypeReferences,
    ComArrayShapeResolution ArrayShapes,
    ComSafeArrayMarshalingResolution SafeArrayMarshaling,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics,
    bool IsCompatible);
