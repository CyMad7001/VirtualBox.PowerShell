namespace VirtualBox.Generator.Discovery;

public enum ComXidlTargetApplicability
{
    Applicable,
    Excluded,
    Unknown
}

/// <summary>Determines whether an XIDL declaration participates in the Windows COM/MIDL projection.</summary>
public static class ComXidlTargetPolicy
{
    public static ComXidlTargetApplicability Classify(IReadOnlyDictionary<string, string>? metadata)
    {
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
}
