using System;

namespace VirtualBox.Runtime;

/// <summary>Release-neutral snapshot of a VirtualBox storage controller.</summary>
public sealed class VirtualBoxStorageController
{
    internal VirtualBoxStorageController(string name, string bus, string controllerType, uint portCount, uint maxPortCount, uint instance, bool useHostIOCache, bool bootable)
    {
        Name = name;
        Bus = bus;
        ControllerType = controllerType;
        PortCount = portCount;
        MaxPortCount = maxPortCount;
        Instance = instance;
        UseHostIOCache = useHostIOCache;
        Bootable = bootable;
    }

    public string Name { get; }
    public string Bus { get; }
    public string ControllerType { get; }
    public uint PortCount { get; }
    public uint MaxPortCount { get; }
    public uint Instance { get; }
    public bool UseHostIOCache { get; }
    public bool Bootable { get; }
}
