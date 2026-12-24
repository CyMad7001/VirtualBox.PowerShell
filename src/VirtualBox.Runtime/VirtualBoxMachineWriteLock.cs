using System;
using System.Runtime.InteropServices;
using VirtualBox.Interop.V7_2_24;

namespace VirtualBox.Runtime;

internal static class VirtualBoxMachineWriteLock
{
    internal static void ExecuteV61(VirtualBox.Interop.V6_1_4.IMachine machine, Action<VirtualBox.Interop.V6_1_4.IMachine> operation) =>
        Execute(machine, CreateSessionV61,
            (item, session) => item.LockMachine(session, VirtualBox.Interop.V6_1_4.LockType.Write),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IMachine>(pointer),
            operation,
            item => item.SaveSettings());

    internal static void ExecuteV70(VirtualBox.Interop.V7_0_6.IMachine machine, Action<VirtualBox.Interop.V7_0_6.IMachine> operation) =>
        Execute(machine, CreateSessionV70,
            (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_0_6.LockType.Write),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IMachine>(pointer),
            operation,
            item => item.SaveSettings());

    internal static void ExecuteV71(VirtualBox.Interop.V7_1_8.IMachine machine, Action<VirtualBox.Interop.V7_1_8.IMachine> operation) =>
        Execute(machine, CreateSessionV71,
            (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_1_8.LockType.Write),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IMachine>(pointer),
            operation,
            item => item.SaveSettings());

    internal static void ExecuteV72(VirtualBox.Interop.V7_2_24.IMachine machine, Action<VirtualBox.Interop.V7_2_24.IMachine> operation) =>
        Execute(machine, CreateSessionV72,
            (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_2_24.LockType.Write),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IMachine>(pointer),
            operation,
            item => item.SaveSettings());

    private static void Execute<TMachine>(
        TMachine machine,
        Func<ISession> createSession,
        Func<TMachine, IntPtr, int> lockMachine,
        Func<IntPtr, TMachine> createMutableMachine,
        Action<TMachine> operation,
        Func<TMachine, int> saveSettings)
        where TMachine : class
    {
        var session = createSession();
        var locked = false;
        TMachine? mutableMachine = null;
        Exception? operationException = null;
        try
        {
            var sessionPointer = ComObjectMarshaller.GetInterfacePointer<ISession>(session);
            try
            {
                HResult.ThrowIfFailed(lockMachine(machine, sessionPointer), "IMachine.LockMachine (Write)");
                locked = true;
            }
            finally
            {
                Marshal.Release(sessionPointer);
            }

            HResult.ThrowIfFailed(session.Machine(out var mutableMachinePointer), "ISession.Machine");
            mutableMachine = createMutableMachine(mutableMachinePointer);
            operation(mutableMachine);
            HResult.ThrowIfFailed(saveSettings(mutableMachine), "IMachine.SaveSettings");
        }
        catch (Exception exception)
        {
            operationException = exception;
            throw;
        }
        finally
        {
            try
            {
                if (locked)
                    MachineRuntimeOperations.UnlockSessionIfLocked(session);
            }
            catch when (operationException is not null)
            {
                // Preserve the original COM operation failure if session cleanup also fails.
            }
            finally
            {
                ComObjectMarshaller.Release(mutableMachine);
                ComObjectMarshaller.Release(session);
            }
        }
    }

    private static ISession CreateSessionV61() =>
        (ISession)(object)VirtualBox.Interop.V6_1_4.VirtualBoxComFactory.CreateSession();
    private static ISession CreateSessionV70() =>
        (ISession)(object)VirtualBox.Interop.V7_0_6.VirtualBoxComFactory.CreateSession();
    private static ISession CreateSessionV71() =>
        (ISession)(object)VirtualBox.Interop.V7_1_8.VirtualBoxComFactory.CreateSession();
    private static ISession CreateSessionV72() =>
        VirtualBox.Interop.V7_2_24.VirtualBoxComFactory.CreateSession();
}
