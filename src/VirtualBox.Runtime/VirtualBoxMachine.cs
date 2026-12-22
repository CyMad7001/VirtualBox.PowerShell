using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using VirtualBox.Interop.V7_2_24;

namespace VirtualBox.Runtime;

public sealed class VirtualBoxMachine : IDisposable
{
    private IMachine? _machine;

    internal VirtualBoxMachine(IMachine machine) => _machine = machine ?? throw new ArgumentNullException(nameof(machine));

    public IMachine Raw => Volatile.Read(ref _machine)
        ?? throw new ObjectDisposedException(nameof(VirtualBoxMachine));

    public string Name => ReadBstr(Raw.Name, "IMachine.Name");
    public string Id => ReadBstr(Raw.Id, "IMachine.Id");
    public string Description => ReadBstr(Raw.Description, "IMachine.Description");
    public string OSTypeId => ReadBstr(Raw.OSTypeId, "IMachine.OSTypeId");

    public MachineState State
    {
        get
        {
            HResult.ThrowIfFailed(Raw.State(out var value), "IMachine.State");
            return value;
        }
    }

    public uint CPUCount
    {
        get
        {
            HResult.ThrowIfFailed(Raw.CPUCount(out var value), "IMachine.CPUCount");
            return value;
        }
    }

    public uint MemorySize
    {
        get
        {
            HResult.ThrowIfFailed(Raw.MemorySize(out var value), "IMachine.MemorySize");
            return value;
        }
    }

    public void SaveSettings() => HResult.ThrowIfFailed(Raw.SaveSettings(), "IMachine.SaveSettings");

    public VirtualBoxProgress Launch(string frontend = "headless", IEnumerable<string>? environmentChanges = null)
    {
        var session = VirtualBoxComFactory.CreateSession();
        try
        {
            using var frontendName = BStrHandle.Allocate(frontend);
            using var environment = ComSafeArrayMarshaller.CreateBstrArray(environmentChanges ?? Array.Empty<string>());
            var sessionPointer = ComObjectMarshaller.GetInterfacePointer<ISession>(session);
            try
            {
                HResult.ThrowIfFailed(Raw.LaunchVMProcess(sessionPointer, frontendName.DangerousGetHandle(), environment.DangerousGetHandle(), out var progressPointer), "IMachine.LaunchVMProcess");
                return new VirtualBoxProgress(ComObjectMarshaller.FromIUnknown<IProgress>(progressPointer), session);
            }
            finally { Marshal.Release(sessionPointer); }
        }
        catch
        {
            ComObjectMarshaller.Release(session);
            throw;
        }
    }

    public VirtualBoxProgress SaveState()
    {
        HResult.ThrowIfFailed(Raw.SaveState(out var progressPointer), "IMachine.SaveState");
        return new VirtualBoxProgress(ComObjectMarshaller.FromIUnknown<IProgress>(progressPointer));
    }

    public VirtualBoxProgress PowerDown()
    {
        var session = VirtualBoxComFactory.CreateSession();
        var locked = false;
        try
        {
            var sessionPointer = ComObjectMarshaller.GetInterfacePointer<ISession>(session);
            try
            {
                HResult.ThrowIfFailed(Raw.LockMachine(sessionPointer, LockType.Write), "IMachine.LockMachine");
                locked = true;
            }
            finally { Marshal.Release(sessionPointer); }

            HResult.ThrowIfFailed(session.Console(out var consolePointer), "ISession.Console");
            var console = ComObjectMarshaller.FromIUnknown<IConsole>(consolePointer);
            try
            {
                HResult.ThrowIfFailed(console.PowerDown(out var progressPointer), "IConsole.PowerDown");
                var progress = ComObjectMarshaller.FromIUnknown<IProgress>(progressPointer);
                return new VirtualBoxProgress(progress, session,
                    () => HResult.ThrowIfFailed(session.UnlockMachine(), "ISession.UnlockMachine"));
            }
            finally { ComObjectMarshaller.Release(console); }
        }
        catch
        {
            if (locked)
            {
                try { session.UnlockMachine(); }
                catch { /* Preserve the original COM failure. */ }
            }
            ComObjectMarshaller.Release(session);
            throw;
        }
    }

    public VirtualBoxSnapshotOperation TakeSnapshot(string name, string? description = null, bool pause = false)
    {
        using var snapshotName = BStrHandle.Allocate(name);
        using var snapshotDescription = BStrHandle.Allocate(description ?? string.Empty);
        HResult.ThrowIfFailed(Raw.TakeSnapshot(snapshotName.DangerousGetHandle(), snapshotDescription.DangerousGetHandle(), pause ? 1 : 0,
            out var idPointer, out var progressPointer), "IMachine.TakeSnapshot");
        using var id = BStrHandle.FromOwned(idPointer);
        var progress = ComObjectMarshaller.FromIUnknown<IProgress>(progressPointer);
        return new VirtualBoxSnapshotOperation(id.ToManagedString(), new VirtualBoxProgress(progress));
    }

    public VirtualBoxProgress DeleteSnapshot(string snapshotId)
    {
        using var id = BStrHandle.Allocate(snapshotId);
        HResult.ThrowIfFailed(Raw.DeleteSnapshot(id.DangerousGetHandle(), out var progressPointer), "IMachine.DeleteSnapshot");
        return new VirtualBoxProgress(ComObjectMarshaller.FromIUnknown<IProgress>(progressPointer));
    }

    public void Dispose()
    {
        var machine = Interlocked.Exchange(ref _machine, null);
        ComObjectMarshaller.Release(machine);
    }

    private static string ReadBstr(BstrGetter getter, string operation)
    {
        HResult.ThrowIfFailed(getter(out var pointer), operation);
        using var value = BStrHandle.FromOwned(pointer);
        return value.ToManagedString();
    }

    private delegate int BstrGetter(out IntPtr value);
}
