using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace VirtualBox.Runtime;

/// <summary>
/// Owns a VirtualBox COM object activated through the interop contract selected for its API family.
/// </summary>
public sealed class VirtualBoxComSession : IDisposable
{
    private object? _instance;

    internal VirtualBoxComSession(VirtualBoxReleaseProfile profile, object instance)
    {
        Profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _instance = instance ?? throw new ArgumentNullException(nameof(instance));
    }

    public VirtualBoxReleaseProfile Profile { get; }

    /// <summary>
    /// Gets the owned COM object activated for the release profile.
    /// Query only for interfaces in <see cref="Profile"/>.InteropNamespace.
    /// </summary>
    public object Raw => Volatile.Read(ref _instance)
        ?? throw new ObjectDisposedException(nameof(VirtualBoxComSession));

    /// <summary>
    /// Releases the owned COM reference once. Repeated or concurrent disposal is harmless.
    /// </summary>
    public void Dispose()
    {
        var instance = Interlocked.Exchange(ref _instance, null);
        if (instance is not null && Marshal.IsComObject(instance))
            Marshal.ReleaseComObject(instance);
    }
}

/// <summary>
/// Activates VirtualBox using the generated COM interface that matches the requested API version.
/// </summary>
public static class VirtualBoxComActivation
{
    /// <summary>Activates the version-matched VirtualBoxClient COM class used to obtain machine sessions.</summary>
    public static VirtualBoxComSession CreateVirtualBoxClient(string version)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("VirtualBox COM automation is supported only on Windows.");

        var profile = VirtualBoxReleaseProfile.Resolve(version);
        var clientType = Type.GetTypeFromProgID("VirtualBox.VirtualBoxClient", throwOnError: true)
            ?? throw new InvalidOperationException("The VirtualBox.VirtualBoxClient COM class is not registered.");
        object instance;
        try
        {
            instance = Activator.CreateInstance(clientType)
                ?? throw new InvalidOperationException($"The VirtualBox {profile.Version} client activation returned null.");
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }

        return new VirtualBoxComSession(profile, instance);
    }

    public static VirtualBoxComSession CreateVirtualBox(string version)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("VirtualBox COM automation is supported only on Windows.");

        var profile = VirtualBoxReleaseProfile.Resolve(version);
        var factoryTypeName = profile.InteropNamespace + ".VirtualBoxComFactory, VirtualBox.Interop";
        var factoryType = Type.GetType(factoryTypeName, throwOnError: true)
            ?? throw new InvalidOperationException($"The interop factory '{factoryTypeName}' could not be loaded.");
        var factoryMethod = factoryType.GetMethod("CreateVirtualBox", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null)
            ?? throw new MissingMethodException(factoryType.FullName, "CreateVirtualBox");

        object instance;
        try
        {
            instance = factoryMethod.Invoke(null, null)
                ?? throw new InvalidOperationException($"The VirtualBox {profile.Version} COM factory returned null.");
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }

        return new VirtualBoxComSession(profile, instance);
    }
}
