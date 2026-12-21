namespace VirtualBox.Generator.Discovery;

public enum ComXidlTargetApplicability
{
    Applicable,
    Excluded,
    Unknown
}

/// <summary>Determines whether an XIDL declaration participates in the public Windows COM/MIDL Main API projection.</summary>
public static class ComXidlTargetPolicy
{
    public static ComXidlTargetApplicability Classify(IReadOnlyDictionary<string, string>? metadata)
    {
        if (metadata is not null)
        {
            if (IsEnabled(metadata, "internal"))
                return ComXidlTargetApplicability.Excluded;
            if (metadata.TryGetValue("wsmap", out var wsmap) &&
                wsmap.Equals("suppress", StringComparison.OrdinalIgnoreCase))
                return ComXidlTargetApplicability.Excluded;
        }

        if (metadata is null || !metadata.TryGetValue("xidlConditionalTarget", out var target) ||
            string.IsNullOrWhiteSpace(target))
            return ComXidlTargetApplicability.Applicable;

        var segments = target.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (segments.Length == 0)
            return ComXidlTargetApplicability.Applicable;
        if (segments.Any(segment => segment.Equals("xpidl", StringComparison.OrdinalIgnoreCase) ||
                                    segment.Equals("wsdl", StringComparison.OrdinalIgnoreCase)))
            return ComXidlTargetApplicability.Excluded;
        if (segments.All(segment => segment.Equals("midl", StringComparison.OrdinalIgnoreCase)))
            return ComXidlTargetApplicability.Applicable;
        return ComXidlTargetApplicability.Unknown;
    }

    public static ComXidlTargetApplicability Classify(ApiCoclass? coclass)
    {
        if (coclass is null)
            return ComXidlTargetApplicability.Unknown;

        var metadataApplicability = Classify(coclass.Metadata);
        if (metadataApplicability != ComXidlTargetApplicability.Applicable)
            return metadataApplicability;

        // The LocalService registration is a private service activation surface, not a Main API coclass.
        if (string.Equals(coclass.ModuleContext, "LocalService", StringComparison.OrdinalIgnoreCase))
            return ComXidlTargetApplicability.Excluded;

        return ComXidlTargetApplicability.Applicable;
    }

    private static bool IsEnabled(IReadOnlyDictionary<string, string> metadata, string key) =>
        metadata.TryGetValue(key, out var value) &&
        (value.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
         value == "1");
}
