namespace VirtualBox.Runtime;

/// <summary>Immutable snapshot of a VirtualBox extended error and its optional inner-error chain.</summary>
public sealed class VirtualBoxErrorInfo
{
    internal VirtualBoxErrorInfo(int resultCode, int resultDetail, string interfaceId,
        string component, string text, VirtualBoxErrorInfo? next)
    {
        ResultCode = resultCode;
        ResultDetail = resultDetail;
        InterfaceId = interfaceId ?? throw new System.ArgumentNullException(nameof(interfaceId));
        Component = component ?? throw new System.ArgumentNullException(nameof(component));
        Text = text ?? throw new System.ArgumentNullException(nameof(text));
        Next = next;
    }

    /// <summary>The result code reported by the failing VirtualBox component.</summary>
    public int ResultCode { get; }

    /// <summary>Optional runtime-specific detail code.</summary>
    public int ResultDetail { get; }

    /// <summary>The interface identifier associated with the error.</summary>
    public string InterfaceId { get; }

    /// <summary>The component that produced the error.</summary>
    public string Component { get; }

    /// <summary>Human-readable error description.</summary>
    public string Text { get; }

    /// <summary>The previous error in VirtualBox's extended error chain, if present.</summary>
    public VirtualBoxErrorInfo? Next { get; }
}
