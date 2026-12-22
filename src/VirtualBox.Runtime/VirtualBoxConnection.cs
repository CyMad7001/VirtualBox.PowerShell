using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using VirtualBox.Interop.V7_2_24;

namespace VirtualBox.Runtime;

public sealed class VirtualBoxConnection : IDisposable
{
    private VirtualBoxComSession? _session;

    private VirtualBoxConnection(VirtualBoxComSession session, string version)
    {
        _session = session;
        Version = version;
    }

    public string Version { get; }

    /// <summary>
    /// Gets the raw VirtualBox 7.2 COM interface. The runtime wrapper currently
    /// supports only the 7.2 interface family; callers must not cast this object
    /// to an interface from another generated release namespace.
    /// </summary>
    public IVirtualBox Raw
    {
        get
        {
            var session = Volatile.Read(ref _session)
                ?? throw new ObjectDisposedException(nameof(VirtualBoxConnection));
            return (IVirtualBox)session.Raw;
        }
    }

    /// <summary>
    /// Connects using the currently supported VirtualBox 7.2 COM contract.
    /// </summary>
    public static VirtualBoxConnection Connect() => Connect("7.2.24");

    /// <summary>
    /// Connects using a pinned VirtualBox API version profile.
    /// Only the 7.2 interface family is currently wired to the managed runtime
    /// wrappers. Other generated release profiles are rejected before COM activation.
    /// </summary>
    /// <param name="interopVersion">A supported VirtualBox API version, such as 7.2.24.</param>
    public static VirtualBoxConnection Connect(string interopVersion)
    {
        var profile = VirtualBoxReleaseProfile.Resolve(interopVersion);
        if (profile.Major != 7 || profile.Minor != 2)
        {
            throw new NotSupportedException(
                $"The managed runtime adapter currently targets the VirtualBox 7.2 COM contract. " +
                $"The requested {profile.Version} profile ({profile.InteropNamespace}) does not have a runtime adapter.");
        }

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("VirtualBox COM automation is supported only on Windows.");

        var session = VirtualBoxComActivation.CreateVirtualBox(profile.Version);
        try
        {
            var virtualBox = (IVirtualBox)session.Raw;
            HResult.ThrowIfFailed(virtualBox.Version(out var versionPointer), "IVirtualBox.Version");
            using var version = BStrHandle.FromOwned(versionPointer);
            return new VirtualBoxConnection(session, version.ToManagedString());
        }
        catch
        {
            session.Dispose();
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
        var session = Interlocked.Exchange(ref _session, null);
        session?.Dispose();
    }

    private static string ReadBstr(BstrGetter getter, string operation)
    {
        HResult.ThrowIfFailed(getter(out var pointer), operation);
        using var value = BStrHandle.FromOwned(pointer);
        return value.ToManagedString();
    }

    private delegate int BstrGetter(out IntPtr value);
}
