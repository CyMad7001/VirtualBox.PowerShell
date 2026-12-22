using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using VirtualBox.Interop.V7_2_24;

namespace VirtualBox.Runtime;

public sealed class VirtualBoxConnection : IDisposable
{
    private IVirtualBox? _virtualBox;

    private VirtualBoxConnection(IVirtualBox virtualBox, string version)
    {
        _virtualBox = virtualBox;
        Version = version;
    }

    public string Version { get; }

    public IVirtualBox Raw => Volatile.Read(ref _virtualBox)
        ?? throw new ObjectDisposedException(nameof(VirtualBoxConnection));

    public static VirtualBoxConnection Connect()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("VirtualBox COM automation is supported only on Windows.");
        var virtualBox = VirtualBoxComFactory.CreateVirtualBox();
        try
        {
            HResult.ThrowIfFailed(virtualBox.Version(out var versionPointer), "IVirtualBox.Version");
            using var version = BStrHandle.FromOwned(versionPointer);
            return new VirtualBoxConnection(virtualBox, version.ToManagedString());
        }
        catch
        {
            ComObjectMarshaller.Release(virtualBox);
            throw;
        }
    }

    public IReadOnlyList<VirtualBoxMachine> GetMachines()
    {
        HResult.ThrowIfFailed(Raw.Machines(out var arrayPointer), "IVirtualBox.Machines");
        using var machines = ComSafeArrayHandle.FromOwned(arrayPointer);
        return ComSafeArrayMarshaller.ReadInterfaceArray<IMachine>(machines)
            .Select(machine => new VirtualBoxMachine(machine)).ToArray();
    }

    public VirtualBoxMachine FindMachine(string nameOrId)
    {
        if (string.IsNullOrWhiteSpace(nameOrId)) throw new ArgumentException("A machine name or identifier is required.", nameof(nameOrId));
        using var key = BStrHandle.Allocate(nameOrId);
        HResult.ThrowIfFailed(Raw.FindMachine(key.DangerousGetHandle(), out var machinePointer), "IVirtualBox.FindMachine");
        return new VirtualBoxMachine(ComObjectMarshaller.FromIUnknown<IMachine>(machinePointer));
    }

    public string HomeFolder => ReadBstr(Raw.HomeFolder, "IVirtualBox.HomeFolder");

    public ComObjectLease<IHost> GetHost()
    {
        HResult.ThrowIfFailed(Raw.Host(out var pointer), "IVirtualBox.Host");
        return new ComObjectLease<IHost>(ComObjectMarshaller.FromIUnknown<IHost>(pointer));
    }

    public ComObjectLease<ISystemProperties> GetSystemProperties()
    {
        HResult.ThrowIfFailed(Raw.SystemProperties(out var pointer), "IVirtualBox.SystemProperties");
        return new ComObjectLease<ISystemProperties>(ComObjectMarshaller.FromIUnknown<ISystemProperties>(pointer));
    }

    public void Dispose()
    {
        var virtualBox = Interlocked.Exchange(ref _virtualBox, null);
        ComObjectMarshaller.Release(virtualBox);
    }

    private static string ReadBstr(BstrGetter getter, string operation)
    {
        HResult.ThrowIfFailed(getter(out var pointer), operation);
        using var value = BStrHandle.FromOwned(pointer);
        return value.ToManagedString();
    }

    private delegate int BstrGetter(out IntPtr value);
}
