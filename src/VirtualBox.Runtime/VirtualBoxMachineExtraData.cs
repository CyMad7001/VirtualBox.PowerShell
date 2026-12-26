using System;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Sets a machine extra-data value.</summary>
    /// <param name="key">The non-empty extra-data key.</param>
    /// <param name="value">The value to store. An empty string removes the key.</param>
    public void SetExtraData(string key, string value)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("An extra-data key is required.", nameof(key));
        if (value is null)
            throw new ArgumentNullException(nameof(value));

        if (IsRegistered)
        {
            ExecuteWrite(
                mutable => InvokeSetExtraData(mutable, (item, k, v) => item.SetExtraData(k, v), key, value, "IMachine.SetExtraData (6.1)"),
                mutable => InvokeSetExtraData(mutable, (item, k, v) => item.SetExtraData(k, v), key, value, "IMachine.SetExtraData (7.0)"),
                mutable => InvokeSetExtraData(mutable, (item, k, v) => item.SetExtraData(k, v), key, value, "IMachine.SetExtraData (7.1)"),
                mutable => InvokeSetExtraData(mutable, (item, k, v) => item.SetExtraData(k, v), key, value, "IMachine.SetExtraData (7.2)"));
            return;
        }

        var machineDispatch = GetDispatchContext(Adapter);

        switch (machineDispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                InvokeSetExtraData(((VirtualBox.Interop.V6_1_4.IMachine)machineDispatch.RawObject), (item, k, v) => item.SetExtraData(k, v), key, value, "IMachine.SetExtraData (6.1)");
                break;
            case "VirtualBox.Interop.V7_0_6":
                InvokeSetExtraData(((VirtualBox.Interop.V7_0_6.IMachine)machineDispatch.RawObject), (item, k, v) => item.SetExtraData(k, v), key, value, "IMachine.SetExtraData (7.0)");
                break;
            case "VirtualBox.Interop.V7_1_8":
                InvokeSetExtraData(((VirtualBox.Interop.V7_1_8.IMachine)machineDispatch.RawObject), (item, k, v) => item.SetExtraData(k, v), key, value, "IMachine.SetExtraData (7.1)");
                break;
            case "VirtualBox.Interop.V7_2_24":
                InvokeSetExtraData(((VirtualBox.Interop.V7_2_24.IMachine)machineDispatch.RawObject), (item, k, v) => item.SetExtraData(k, v), key, value, "IMachine.SetExtraData (7.2)");
                break;
            default:
                throw new NotSupportedException("The machine COM interface does not match a supported VirtualBox release family.");
        }
    }

    private static void InvokeSetExtraData<TMachine>(
        TMachine machine,
        Func<TMachine, IntPtr, IntPtr, int> setter,
        string key,
        string value,
        string operation)
    {
        using var keyHandle = BStrHandle.Allocate(key);
        using var valueHandle = BStrHandle.Allocate(value);
        var result = setter(machine, keyHandle.DangerousGetHandle(), valueHandle.DangerousGetHandle());
        HResult.ThrowIfFailed(result, operation);
    }
}
