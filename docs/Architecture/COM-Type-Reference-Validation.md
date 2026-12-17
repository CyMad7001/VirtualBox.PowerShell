# COM type-reference validation

Reconciliation now builds a GUID-keyed reference graph from implemented-interface declarations and every captured return, parameter, and variable type descriptor. It validates references against the type-library inventory, traversing pointer/SAFEARRAY/CARRAY element descriptors and alias targets.

Names are diagnostic labels only; they are never used as an identity fallback. Missing or empty GUIDs, ambiguous duplicate type GUIDs, and declared-kind mismatches are errors. The system IUnknown and IDispatch identities are treated as known external COM base interfaces. Any reference-graph error makes the reconciliation report incompatible.
