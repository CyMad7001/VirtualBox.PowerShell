using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using VirtualBox.Interop.V7_2_24;

namespace VirtualBox.Runtime;

internal interface IVirtualBoxRuntimeAdapter : IDisposable
{
    object RawObject { get; }
    string Version { get; }
    string HomeFolder { get; }
    IReadOnlyList<VirtualBoxMachine> GetMachines();
    VirtualBoxMachine FindMachine(string nameOrId);
    VirtualBoxMachine OpenMachine(string settingsFile, SecureString? password);
    VirtualBoxMachine CreateMachine(VirtualBoxMachineCreateOptions options);
    void RegisterMachine(VirtualBoxMachine machine);
    VirtualBoxHost GetHost();
    IReadOnlyList<VirtualBoxHostNetworkInterface> GetHostNetworkInterfaces();
    IReadOnlyList<VirtualBoxDhcpServer> GetDhcpServers();
    IReadOnlyList<VirtualBoxHostUsbDevice> GetHostUsbDevices();
    IReadOnlyList<VirtualBoxUsbDeviceFilter> GetHostUsbDeviceFilters();
    VirtualBoxSystemProperties GetSystemProperties();
    object GetHostObject();
    object GetSystemPropertiesObject();
}

internal interface IVirtualBoxMachineAdapter : IDisposable
{
    object RawObject { get; }
    string Name { get; }
    string Id { get; }
    string Description { get; }
    string OSTypeId { get; }
    MachineState State { get; }
    uint CPUCount { get; }
    uint MemorySize { get; }
    string SettingsFilePath { get; }
    string SnapshotFolder { get; }
    uint CPUExecutionCap { get; }
    VirtualBoxMachineConfiguration GetConfigurationInfo();
    string GetExtraData(string key);
    IReadOnlyList<string> GetExtraDataKeys();
    IReadOnlyList<string> GetGroups();
    void SetName(string value);
    void SetDescription(string value);
    void SetOSTypeId(string value);
    void SetGroups(IReadOnlyList<string> values);
    void SetCPUCount(uint value);
    void SetMemorySize(uint value);
    IReadOnlyList<VirtualBoxStorageController> GetStorageControllers();
    IReadOnlyList<VirtualBoxMediumAttachment> GetMediumAttachments();
    IReadOnlyList<VirtualBoxSharedFolder> GetSharedFolders();
    IReadOnlyList<VirtualBoxUsbController> GetUsbControllers();
    VirtualBoxNetworkAdapter GetNetworkAdapter(uint slot);
    IReadOnlyList<VirtualBoxUsbDeviceFilter> GetUsbDeviceFilters();
    bool GuestEnteredAcpiMode { get; }
    bool PowerButtonHandled { get; }
    string SessionState { get; }
    uint SessionProcessId { get; }
    VirtualBoxSnapshot? GetCurrentSnapshotInfo();
    VirtualBoxSnapshot FindSnapshotInfo(string? nameOrId);
    VirtualBoxProgress RestoreSnapshot(string snapshotId);
    VirtualBoxGuestProperty GetGuestProperty(string name);
    IReadOnlyList<VirtualBoxGuestProperty> GetGuestProperties(string patterns);
    void SetGuestProperty(string name, string value, string flags);
    void DeleteGuestProperty(string name);
    void SaveSettings();
    VirtualBoxProgress UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode cleanupMode);
    VirtualBoxProgress Launch(string frontend, IEnumerable<string>? environmentChanges);
    VirtualBoxProgress SaveState();
    VirtualBoxProgress PowerDown();
    VirtualBoxSnapshotOperation TakeSnapshot(string name, string? description, bool pause);
    VirtualBoxProgress DeleteSnapshot(string snapshotId);
    void Pause();
    void Resume();
    void Reset();
    void SendPowerButton();
    void SendSleepButton();
}

internal sealed class VirtualBoxRuntimeAdapter<TVirtualBox, TMachine> : IVirtualBoxRuntimeAdapter
    where TVirtualBox : class
    where TMachine : class
{
    private readonly VirtualBoxComSession _session;
    private readonly Func<TVirtualBox, string> _getVersion;
    private readonly Func<TVirtualBox, string> _getHomeFolder;
    private readonly Func<TVirtualBox, IReadOnlyList<TMachine>> _getMachines;
    private readonly Func<TVirtualBox, string, TMachine> _findMachine;
    private readonly Func<TVirtualBox, VirtualBoxHost> _getHost;
    private readonly Func<TVirtualBox, IReadOnlyList<VirtualBoxHostNetworkInterface>> _getHostNetworkInterfaces;
    private readonly Func<TVirtualBox, IReadOnlyList<VirtualBoxDhcpServer>> _getDhcpServers;
    private readonly Func<TVirtualBox, IReadOnlyList<VirtualBoxHostUsbDevice>> _getHostUsbDevices;
    private readonly Func<TVirtualBox, IReadOnlyList<VirtualBoxUsbDeviceFilter>> _getHostUsbDeviceFilters;
    private readonly Func<TVirtualBox, VirtualBoxSystemProperties> _getSystemProperties;
    private readonly Func<TVirtualBox, object> _getHostObject;
    private readonly Func<TVirtualBox, object> _getSystemPropertiesObject;
    private readonly Func<TMachine, IVirtualBoxMachineAdapter> _createMachineAdapter;
    private readonly Func<TVirtualBox, VirtualBoxMachineCreateOptions, TMachine> _createMachine;
    private readonly Func<TVirtualBox, string, SecureString?, TMachine> _openMachine;
    private readonly Action<TVirtualBox, object> _registerMachine;

    internal VirtualBoxRuntimeAdapter(
        VirtualBoxComSession session,
        Func<TVirtualBox, string> getVersion,
        Func<TVirtualBox, string> getHomeFolder,
        Func<TVirtualBox, IReadOnlyList<TMachine>> getMachines,
        Func<TVirtualBox, string, TMachine> findMachine,
        Func<TVirtualBox, VirtualBoxHost> getHost,
        Func<TVirtualBox, IReadOnlyList<VirtualBoxHostNetworkInterface>> getHostNetworkInterfaces,
        Func<TVirtualBox, IReadOnlyList<VirtualBoxDhcpServer>> getDhcpServers,
        Func<TVirtualBox, IReadOnlyList<VirtualBoxUsbDeviceFilter>> getHostUsbDeviceFilters,
        Func<TVirtualBox, IReadOnlyList<VirtualBoxHostUsbDevice>> getHostUsbDevices,
        Func<TVirtualBox, VirtualBoxSystemProperties> getSystemProperties,
        Func<TVirtualBox, object> getHostObject,
        Func<TVirtualBox, object> getSystemPropertiesObject,
        Func<TMachine, IVirtualBoxMachineAdapter> createMachineAdapter,
        Func<TVirtualBox, VirtualBoxMachineCreateOptions, TMachine> createMachine,
        Func<TVirtualBox, string, SecureString?, TMachine> openMachine,
        Action<TVirtualBox, object> registerMachine)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _getVersion = getVersion ?? throw new ArgumentNullException(nameof(getVersion));
        _getHomeFolder = getHomeFolder ?? throw new ArgumentNullException(nameof(getHomeFolder));
        _getMachines = getMachines ?? throw new ArgumentNullException(nameof(getMachines));
        _findMachine = findMachine ?? throw new ArgumentNullException(nameof(findMachine));
        _getHost = getHost ?? throw new ArgumentNullException(nameof(getHost));
        _getHostNetworkInterfaces = getHostNetworkInterfaces ?? throw new ArgumentNullException(nameof(getHostNetworkInterfaces));
        _getDhcpServers = getDhcpServers ?? throw new ArgumentNullException(nameof(getDhcpServers));
        _getHostUsbDevices = getHostUsbDevices ?? throw new ArgumentNullException(nameof(getHostUsbDevices));
        _getHostUsbDeviceFilters = getHostUsbDeviceFilters ?? throw new ArgumentNullException(nameof(getHostUsbDeviceFilters));
        _getSystemProperties = getSystemProperties ?? throw new ArgumentNullException(nameof(getSystemProperties));
        _getHostObject = getHostObject ?? throw new ArgumentNullException(nameof(getHostObject));
        _getSystemPropertiesObject = getSystemPropertiesObject ?? throw new ArgumentNullException(nameof(getSystemPropertiesObject));
        _createMachineAdapter = createMachineAdapter ?? throw new ArgumentNullException(nameof(createMachineAdapter));
        _createMachine = createMachine ?? throw new ArgumentNullException(nameof(createMachine));
        _openMachine = openMachine ?? throw new ArgumentNullException(nameof(openMachine));
        _registerMachine = registerMachine ?? throw new ArgumentNullException(nameof(registerMachine));
    }

    private TVirtualBox Raw => (TVirtualBox)_session.Raw;

    public object RawObject => _session.Raw;
    public string Version => _getVersion(Raw);
    public string HomeFolder => _getHomeFolder(Raw);

    public IReadOnlyList<VirtualBoxMachine> GetMachines() =>
        _getMachines(Raw).Select(machine => new VirtualBoxMachine(_createMachineAdapter(machine))).ToArray();

    public VirtualBoxMachine FindMachine(string nameOrId)
    {
        if (string.IsNullOrWhiteSpace(nameOrId))
            throw new ArgumentException("A machine name or identifier is required.", nameof(nameOrId));

        return new VirtualBoxMachine(_createMachineAdapter(_findMachine(Raw, nameOrId)));
    }

    public VirtualBoxMachine CreateMachine(VirtualBoxMachineCreateOptions options)
    {
        if (options is null) throw new ArgumentNullException(nameof(options));
        var machine = _createMachine(Raw, options);
        try { return new VirtualBoxMachine(_createMachineAdapter(machine)); }
        catch { ComObjectMarshaller.Release(machine); throw; }
    }

    public VirtualBoxMachine OpenMachine(string settingsFile, SecureString? password)
    {
        if (string.IsNullOrWhiteSpace(settingsFile))
            throw new ArgumentException("A machine settings-file path is required.", nameof(settingsFile));
        if (password is not null && password.Length == 0)
            throw new ArgumentException("An encrypted-machine password must not be empty.", nameof(password));

        var machine = _openMachine(Raw, settingsFile, password);
        try { return new VirtualBoxMachine(_createMachineAdapter(machine)); }
        catch { ComObjectMarshaller.Release(machine); throw; }
    }

    public void RegisterMachine(VirtualBoxMachine machine)
    {
        if (machine is null) throw new ArgumentNullException(nameof(machine));
        _registerMachine(Raw, machine.RawObject);
    }

    public VirtualBoxHost GetHost() => _getHost(Raw);
    public IReadOnlyList<VirtualBoxHostNetworkInterface> GetHostNetworkInterfaces() => _getHostNetworkInterfaces(Raw);
    public IReadOnlyList<VirtualBoxDhcpServer> GetDhcpServers() => _getDhcpServers(Raw);
    public IReadOnlyList<VirtualBoxHostUsbDevice> GetHostUsbDevices() => _getHostUsbDevices(Raw);
    public IReadOnlyList<VirtualBoxUsbDeviceFilter> GetHostUsbDeviceFilters() => _getHostUsbDeviceFilters(Raw);
    public VirtualBoxSystemProperties GetSystemProperties() => _getSystemProperties(Raw);
    public object GetHostObject() => _getHostObject(Raw);
    public object GetSystemPropertiesObject() => _getSystemPropertiesObject(Raw);
    public void Dispose() => _session.Dispose();
}

internal sealed class VirtualBoxMachineSettingsAdapter<TMachine>
    where TMachine : class
{
    private readonly Action<TMachine, string> _setName;
    private readonly Action<TMachine, string> _setDescription;
    private readonly Action<TMachine, string> _setOSTypeId;
    private readonly Action<TMachine, IReadOnlyList<string>> _setGroups;
    private readonly Action<TMachine, uint> _setCPUCount;
    private readonly Action<TMachine, uint> _setMemorySize;

    internal VirtualBoxMachineSettingsAdapter(
        Action<TMachine, string> setName,
        Action<TMachine, string> setDescription,
        Action<TMachine, string> setOSTypeId,
        Action<TMachine, IReadOnlyList<string>> setGroups,
        Action<TMachine, uint> setCPUCount,
        Action<TMachine, uint> setMemorySize)
    {
        _setName = setName ?? throw new ArgumentNullException(nameof(setName));
        _setDescription = setDescription ?? throw new ArgumentNullException(nameof(setDescription));
        _setOSTypeId = setOSTypeId ?? throw new ArgumentNullException(nameof(setOSTypeId));
        _setGroups = setGroups ?? throw new ArgumentNullException(nameof(setGroups));
        _setCPUCount = setCPUCount ?? throw new ArgumentNullException(nameof(setCPUCount));
        _setMemorySize = setMemorySize ?? throw new ArgumentNullException(nameof(setMemorySize));
    }

    internal void SetName(TMachine machine, string value) => _setName(machine, value);
    internal void SetDescription(TMachine machine, string value) => _setDescription(machine, value);
    internal void SetOSTypeId(TMachine machine, string value) => _setOSTypeId(machine, value);
    internal void SetGroups(TMachine machine, IReadOnlyList<string> values) => _setGroups(machine, values);
    internal void SetCPUCount(TMachine machine, uint value) => _setCPUCount(machine, value);
    internal void SetMemorySize(TMachine machine, uint value) => _setMemorySize(machine, value);
}

internal sealed class VirtualBoxMachineRuntimeAdapter<TMachine> : IVirtualBoxMachineAdapter
    where TMachine : class
{
    private TMachine? _machine;
    private readonly Func<TMachine, string> _name;
    private readonly Func<TMachine, string> _id;
    private readonly Func<TMachine, string> _description;
    private readonly Func<TMachine, string> _osTypeId;
    private readonly Func<TMachine, MachineState> _state;
    private readonly Func<TMachine, uint> _cpuCount;
    private readonly Func<TMachine, uint> _memorySize;
    private readonly Func<TMachine, string> _settingsFilePath;
    private readonly Func<TMachine, string> _snapshotFolder;
    private readonly Func<TMachine, uint> _cpuExecutionCap;
    private readonly Func<TMachine, VirtualBoxMachineConfiguration> _getConfigurationInfo;
    private readonly Func<TMachine, string, string> _getExtraData;
    private readonly Func<TMachine, IReadOnlyList<string>> _getExtraDataKeys;
    private readonly Func<TMachine, IReadOnlyList<string>> _getGroups;
    private readonly Func<TMachine, IReadOnlyList<VirtualBoxStorageController>> _getStorageControllers;
    private readonly Func<TMachine, IReadOnlyList<VirtualBoxMediumAttachment>> _getMediumAttachments;
    private readonly Func<TMachine, IReadOnlyList<VirtualBoxSharedFolder>> _getSharedFolders;
    private readonly Func<TMachine, IReadOnlyList<VirtualBoxUsbController>> _getUsbControllers;
    private readonly Func<TMachine, uint, VirtualBoxNetworkAdapter> _getNetworkAdapter;
    private readonly Func<TMachine, IReadOnlyList<VirtualBoxUsbDeviceFilter>> _getUsbDeviceFilters;
    private readonly Action<TMachine> _saveSettings;
    private readonly Func<TMachine, string, IEnumerable<string>?, VirtualBoxProgress> _launch;
    private readonly Func<TMachine, VirtualBoxProgress> _saveState;
    private readonly Func<TMachine, VirtualBoxProgress> _powerDown;
    private readonly Func<TMachine, string, string?, bool, VirtualBoxSnapshotOperation> _takeSnapshot;
    private readonly Func<TMachine, string, VirtualBoxProgress> _deleteSnapshot;
    private readonly Action<TMachine, VirtualBoxConsoleCommand> _consoleCommand;
    private readonly Func<TMachine, bool> _guestEnteredAcpiMode;
    private readonly Func<TMachine, bool> _powerButtonHandled;
    private readonly Func<TMachine, string> _sessionState;
    private readonly Func<TMachine, uint> _sessionProcessId;
    private readonly Func<TMachine, VirtualBoxSnapshot?> _getCurrentSnapshotInfo;
    private readonly Func<TMachine, string?, VirtualBoxSnapshot> _findSnapshotInfo;
    private readonly Func<TMachine, string, VirtualBoxProgress> _restoreSnapshot;
    private readonly Func<TMachine, string, VirtualBoxGuestProperty> _getGuestProperty;
    private readonly Func<TMachine, string, IReadOnlyList<VirtualBoxGuestProperty>> _getGuestProperties;
    private readonly Action<TMachine, string, string, string> _setGuestProperty;
    private readonly Action<TMachine, string> _deleteGuestProperty;
    private readonly Func<TMachine, VirtualBoxMachineCleanupMode, VirtualBoxProgress> _unregisterAndDeleteConfig;
    private readonly VirtualBoxMachineSettingsAdapter<TMachine> _settingsAdapter;

    internal VirtualBoxMachineRuntimeAdapter(
        TMachine machine,
        Func<TMachine, string> name,
        Func<TMachine, string> id,
        Func<TMachine, string> description,
        Func<TMachine, string> osTypeId,
        Func<TMachine, MachineState> state,
        Func<TMachine, uint> cpuCount,
        Func<TMachine, uint> memorySize,
        Func<TMachine, string> settingsFilePath,
        Func<TMachine, string> snapshotFolder,
        Func<TMachine, uint> cpuExecutionCap,
        Func<TMachine, VirtualBoxMachineConfiguration> getConfigurationInfo,
        Func<TMachine, string, string> getExtraData,
        Func<TMachine, IReadOnlyList<string>> getExtraDataKeys,
        Func<TMachine, IReadOnlyList<string>> getGroups,
        Func<TMachine, IReadOnlyList<VirtualBoxStorageController>> getStorageControllers,
        Func<TMachine, IReadOnlyList<VirtualBoxMediumAttachment>> getMediumAttachments,
        Action<TMachine> saveSettings,
        Func<TMachine, string, IEnumerable<string>?, VirtualBoxProgress> launch,
        Func<TMachine, VirtualBoxProgress> saveState,
        Func<TMachine, VirtualBoxProgress> powerDown,
        Func<TMachine, string, string?, bool, VirtualBoxSnapshotOperation> takeSnapshot,
        Func<TMachine, string, VirtualBoxProgress> deleteSnapshot,
        Action<TMachine, VirtualBoxConsoleCommand> consoleCommand,
        Func<TMachine, bool> guestEnteredAcpiMode,
        Func<TMachine, bool> powerButtonHandled,
        Func<TMachine, string> sessionState,
        Func<TMachine, uint> sessionProcessId,
        Func<TMachine, VirtualBoxSnapshot?> getCurrentSnapshotInfo,
        Func<TMachine, string?, VirtualBoxSnapshot> findSnapshotInfo,
        Func<TMachine, string, VirtualBoxProgress> restoreSnapshot,
        Func<TMachine, string, VirtualBoxGuestProperty> getGuestProperty,
        Func<TMachine, string, IReadOnlyList<VirtualBoxGuestProperty>> getGuestProperties,
        Action<TMachine, string, string, string> setGuestProperty,
        Action<TMachine, string> deleteGuestProperty,
        Func<TMachine, IReadOnlyList<VirtualBoxSharedFolder>> getSharedFolders,
        Func<TMachine, IReadOnlyList<VirtualBoxUsbController>> getUsbControllers,
        Func<TMachine, uint, VirtualBoxNetworkAdapter> getNetworkAdapter,
        Func<TMachine, IReadOnlyList<VirtualBoxUsbDeviceFilter>> getUsbDeviceFilters,
        Func<TMachine, VirtualBoxMachineCleanupMode, VirtualBoxProgress> unregisterAndDeleteConfig,
        VirtualBoxMachineSettingsAdapter<TMachine> settingsAdapter)
    {
        _machine = machine ?? throw new ArgumentNullException(nameof(machine));
        _name = name;
        _id = id;
        _description = description;
        _osTypeId = osTypeId;
        _state = state;
        _cpuCount = cpuCount;
        _memorySize = memorySize;
        _settingsFilePath = settingsFilePath;
        _snapshotFolder = snapshotFolder;
        _cpuExecutionCap = cpuExecutionCap;
        _getConfigurationInfo = getConfigurationInfo;
        _getExtraData = getExtraData;
        _getExtraDataKeys = getExtraDataKeys;
        _getGroups = getGroups;
        _getStorageControllers = getStorageControllers;
        _getMediumAttachments = getMediumAttachments;
        _saveSettings = saveSettings;
        _launch = launch;
        _saveState = saveState;
        _powerDown = powerDown;
        _takeSnapshot = takeSnapshot;
        _deleteSnapshot = deleteSnapshot;
        _consoleCommand = consoleCommand;
        _guestEnteredAcpiMode = guestEnteredAcpiMode;
        _powerButtonHandled = powerButtonHandled;
        _sessionState = sessionState;
        _sessionProcessId = sessionProcessId;
        _getCurrentSnapshotInfo = getCurrentSnapshotInfo ?? throw new ArgumentNullException(nameof(getCurrentSnapshotInfo));
        _findSnapshotInfo = findSnapshotInfo ?? throw new ArgumentNullException(nameof(findSnapshotInfo));
        _restoreSnapshot = restoreSnapshot ?? throw new ArgumentNullException(nameof(restoreSnapshot));
        _getGuestProperty = getGuestProperty ?? throw new ArgumentNullException(nameof(getGuestProperty));
        _getGuestProperties = getGuestProperties ?? throw new ArgumentNullException(nameof(getGuestProperties));
        _setGuestProperty = setGuestProperty ?? throw new ArgumentNullException(nameof(setGuestProperty));
        _deleteGuestProperty = deleteGuestProperty ?? throw new ArgumentNullException(nameof(deleteGuestProperty));
        _getSharedFolders = getSharedFolders ?? throw new ArgumentNullException(nameof(getSharedFolders));
        _getUsbControllers = getUsbControllers ?? throw new ArgumentNullException(nameof(getUsbControllers));
        _getNetworkAdapter = getNetworkAdapter ?? throw new ArgumentNullException(nameof(getNetworkAdapter));
        _getUsbDeviceFilters = getUsbDeviceFilters ?? throw new ArgumentNullException(nameof(getUsbDeviceFilters));
        _unregisterAndDeleteConfig = unregisterAndDeleteConfig ?? throw new ArgumentNullException(nameof(unregisterAndDeleteConfig));
        _settingsAdapter = settingsAdapter ?? throw new ArgumentNullException(nameof(settingsAdapter));
    }

    private TMachine Raw => Volatile.Read(ref _machine)
        ?? throw new ObjectDisposedException(nameof(VirtualBoxMachine));

    public object RawObject => Raw;
    public string Name => _name(Raw);
    public string Id => _id(Raw);
    public string Description => _description(Raw);
    public string OSTypeId => _osTypeId(Raw);
    public MachineState State => _state(Raw);
    public uint CPUCount => _cpuCount(Raw);
    public uint MemorySize => _memorySize(Raw);
    public string SettingsFilePath => _settingsFilePath(Raw);
    public string SnapshotFolder => _snapshotFolder(Raw);
    public uint CPUExecutionCap => _cpuExecutionCap(Raw);
    public VirtualBoxMachineConfiguration GetConfigurationInfo() => _getConfigurationInfo(Raw);
    public string GetExtraData(string key) => _getExtraData(Raw, key);
    public IReadOnlyList<string> GetExtraDataKeys() => _getExtraDataKeys(Raw);
    public IReadOnlyList<string> GetGroups() => _getGroups(Raw);
    public void SetName(string value) => _settingsAdapter.SetName(Raw, value);
    public void SetDescription(string value) => _settingsAdapter.SetDescription(Raw, value);
    public void SetOSTypeId(string value) => _settingsAdapter.SetOSTypeId(Raw, value);
    public void SetGroups(IReadOnlyList<string> values) => _settingsAdapter.SetGroups(Raw, values);
    public void SetCPUCount(uint value) => _settingsAdapter.SetCPUCount(Raw, value);
    public void SetMemorySize(uint value) => _settingsAdapter.SetMemorySize(Raw, value);
    public IReadOnlyList<VirtualBoxStorageController> GetStorageControllers() => _getStorageControllers(Raw);
    public IReadOnlyList<VirtualBoxMediumAttachment> GetMediumAttachments() => _getMediumAttachments(Raw);
    public IReadOnlyList<VirtualBoxSharedFolder> GetSharedFolders() => _getSharedFolders(Raw);
    public IReadOnlyList<VirtualBoxUsbController> GetUsbControllers() => _getUsbControllers(Raw);
    public VirtualBoxNetworkAdapter GetNetworkAdapter(uint slot) => _getNetworkAdapter(Raw, slot);
    public IReadOnlyList<VirtualBoxUsbDeviceFilter> GetUsbDeviceFilters() => _getUsbDeviceFilters(Raw);
    public bool GuestEnteredAcpiMode => _guestEnteredAcpiMode(Raw);
    public bool PowerButtonHandled => _powerButtonHandled(Raw);
    public string SessionState => _sessionState(Raw);
    public uint SessionProcessId => _sessionProcessId(Raw);
    public VirtualBoxSnapshot? GetCurrentSnapshotInfo() => _getCurrentSnapshotInfo(Raw);
    public VirtualBoxSnapshot FindSnapshotInfo(string? nameOrId) => _findSnapshotInfo(Raw, nameOrId);
    public VirtualBoxProgress RestoreSnapshot(string snapshotId) => _restoreSnapshot(Raw, snapshotId);
    public VirtualBoxGuestProperty GetGuestProperty(string name) => _getGuestProperty(Raw, name);
    public IReadOnlyList<VirtualBoxGuestProperty> GetGuestProperties(string patterns) => _getGuestProperties(Raw, patterns);
    public void SetGuestProperty(string name, string value, string flags) => _setGuestProperty(Raw, name, value, flags);
    public void DeleteGuestProperty(string name) => _deleteGuestProperty(Raw, name);
    public void SaveSettings() => _saveSettings(Raw);
    public VirtualBoxProgress UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode cleanupMode) => _unregisterAndDeleteConfig(Raw, cleanupMode);
    public VirtualBoxProgress Launch(string frontend, IEnumerable<string>? environmentChanges) => _launch(Raw, frontend, environmentChanges);
    public VirtualBoxProgress SaveState() => _saveState(Raw);
    public VirtualBoxProgress PowerDown() => _powerDown(Raw);
    public VirtualBoxSnapshotOperation TakeSnapshot(string name, string? description, bool pause)
    {
        var machine = Raw;
        // VirtualBox treats pause=false as a live snapshot request. For a
        // non-running machine, force the offline/paused mode; for a running
        // machine, preserve the caller's requested live-vs-paused behavior.
        var pauseForSnapshot = _state(machine) == MachineState.Running ? pause : true;
        return _takeSnapshot(machine, name, description, pauseForSnapshot);
    }
    public VirtualBoxProgress DeleteSnapshot(string snapshotId) => _deleteSnapshot(Raw, snapshotId);
    public void Pause() => _consoleCommand(Raw, VirtualBoxConsoleCommand.Pause);
    public void Resume() => _consoleCommand(Raw, VirtualBoxConsoleCommand.Resume);
    public void Reset() => _consoleCommand(Raw, VirtualBoxConsoleCommand.Reset);
    public void SendPowerButton() => _consoleCommand(Raw, VirtualBoxConsoleCommand.PowerButton);
    public void SendSleepButton() => _consoleCommand(Raw, VirtualBoxConsoleCommand.SleepButton);

    public void Dispose()
    {
        var machine = Interlocked.Exchange(ref _machine, null);
        ComObjectMarshaller.Release(machine);
    }
}

internal enum VirtualBoxConsoleCommand
{
    Pause,
    Resume,
    Reset,
    PowerButton,
    SleepButton
}

internal static class MachineRuntimeOperations
{
    internal static void SetBstrProperty(string value, Func<IntPtr, int> setter, string operation)
    {
        if (value is null) throw new ArgumentNullException(nameof(value));
        using var bstr = BStrHandle.Allocate(value);
        HResult.ThrowIfFailed(setter(bstr.DangerousGetHandle()), operation);
    }

    internal static void SetBstrArrayProperty(IReadOnlyList<string> values, Func<IntPtr, int> setter, string operation)
    {
        if (values is null) throw new ArgumentNullException(nameof(values));
        using var safeArray = ComSafeArrayMarshaller.CreateBstrArray(values);
        HResult.ThrowIfFailed(setter(safeArray.DangerousGetHandle()), operation);
    }

    internal static void SetUIntProperty(uint value, Func<uint, int> setter, string operation)
    {
        HResult.ThrowIfFailed(setter(value), operation);
    }

    private const int ErrorNotImplemented = unchecked((int)0x80004001);

    internal static long? ReadOptionalInt64(Func<(int Result, long Value)> getter, string operation)
    {
        if (getter is null) throw new ArgumentNullException(nameof(getter));
        var result = getter();
        if (result.Result == ErrorNotImplemented) return null;
        HResult.ThrowIfFailed(result.Result, operation);
        return result.Value;
    }

    internal static uint? ReadOptionalUInt32(Func<(int Result, uint Value)> getter, string operation)
    {
        if (getter is null) throw new ArgumentNullException(nameof(getter));
        var result = getter();
        if (result.Result == ErrorNotImplemented) return null;
        HResult.ThrowIfFailed(result.Result, operation);
        return result.Value;
    }

    internal delegate int UnregisterMachine<TMachine>(TMachine machine, VirtualBoxMachineCleanupMode cleanupMode, out IntPtr media);
    internal delegate int DeleteMachineConfig<TMachine>(TMachine machine, IntPtr media, out IntPtr progress);

    internal static VirtualBoxProgress UnregisterAndDeleteConfig<TMachine>(
        TMachine machine,
        VirtualBoxMachineCleanupMode cleanupMode,
        int maximumCleanupMode,
        string releaseName,
        UnregisterMachine<TMachine> unregister,
        DeleteMachineConfig<TMachine> deleteConfig)
        where TMachine : class
    {
        if (!Enum.IsDefined(typeof(VirtualBoxMachineCleanupMode), cleanupMode))
            throw new ArgumentOutOfRangeException(nameof(cleanupMode), cleanupMode, "Unknown VirtualBox machine cleanup mode.");
        if ((int)cleanupMode > maximumCleanupMode)
            throw new NotSupportedException($"VirtualBox {releaseName} does not support cleanup mode '{cleanupMode}'.");

        var unregisterResult = unregister(machine, cleanupMode, out var mediaPointer);
        using var media = ComSafeArrayHandle.FromOwned(mediaPointer);
        HResult.ThrowIfFailed(unregisterResult, $"IMachine.Unregister ({releaseName})");

        var deleteResult = deleteConfig(machine, media.DangerousGetHandle(), out var progressPointer);
        if (deleteResult < 0)
        {
            if (progressPointer != IntPtr.Zero) Marshal.Release(progressPointer);
            HResult.ThrowIfFailed(deleteResult, $"IMachine.DeleteConfig ({releaseName})");
        }
        if (progressPointer == IntPtr.Zero)
            throw new InvalidOperationException($"IMachine.DeleteConfig ({releaseName}) succeeded without returning an IProgress interface.");

        var progress = ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IProgress>(progressPointer);
        return new VirtualBoxProgress(progress);
    }

    internal static void UnlockSessionForState(SessionState state, Func<int> unlockMachine)
    {
        if (unlockMachine is null) throw new ArgumentNullException(nameof(unlockMachine));
        Trace.WriteLine($"[VirtualBox.Runtime] Shared/locked session release: state before UnlockMachine={state}.");
        if (state == SessionState.Null || state == SessionState.Unlocking)
        {
            Trace.WriteLine($"[VirtualBox.Runtime] Session release skipped for state {state}.");
            return;
        }

        // LockMachine(Shared) may establish a link to another process's session. In that
        // case ISession.State remains Unlocked, but UnlockMachine is still mandatory.
        var result = unlockMachine();
        Trace.WriteLine($"[VirtualBox.Runtime] ISession.UnlockMachine returned HRESULT=0x{result:X8}.");
        HResult.ThrowIfFailed(result, "ISession.UnlockMachine");
    }

    internal static void UnlockSessionIfLocked(ISession session)
    {
        HResult.ThrowIfFailed(session.State(out var state), "ISession.State");
        Trace.WriteLine($"[VirtualBox.Runtime] ISession.State before cleanup={state}.");
        if (state == SessionState.Null)
            return;

        if (state != SessionState.Unlocking)
        {
            try
            {
                UnlockSessionForState(state, () => session.UnlockMachine());
            }
            catch
            {
                // The server may have started unlocking between State and UnlockMachine.
                HResult.ThrowIfFailed(session.State(out state), "ISession.State");
                if (state != SessionState.Unlocking && state != SessionState.Unlocked && state != SessionState.Null)
                    throw;
            }
        }

        if (state == SessionState.Unlocked)
            return;

        var timeout = System.Diagnostics.Stopwatch.StartNew();
        while (timeout.Elapsed < TimeSpan.FromSeconds(10))
        {
            HResult.ThrowIfFailed(session.State(out state), "ISession.State");
            if (state == SessionState.Null || state == SessionState.Unlocked)
                return;

            System.Threading.Thread.Sleep(10);
        }

        throw new TimeoutException($"VirtualBox session did not reach the Unlocked state (current state: {state}).");
    }

    internal static void UnlockLaunchSession(Func<SessionState> getState, Func<int> unlockMachine)
    {
        if (getState is null) throw new ArgumentNullException(nameof(getState));
        if (unlockMachine is null) throw new ArgumentNullException(nameof(unlockMachine));

        // LaunchVMProcess creates a caller-side shared session separate from the VM process session.
        // Its state may already be Unlocking when launch progress completes, but the caller must
        // still issue UnlockMachine. Do not gate this call on State and do not wait for Unlocked:
        // that transition can only occur after the VM process stops.
        var state = getState();
        Trace.WriteLine($"[VirtualBox.Runtime] LaunchVMProcess caller session state before UnlockMachine={state}.");
        try
        {
            var result = unlockMachine();
            Trace.WriteLine($"[VirtualBox.Runtime] Launch caller ISession.UnlockMachine returned HRESULT=0x{result:X8}.");
            HResult.ThrowIfFailed(result, $"ISession.UnlockMachine after LaunchVMProcess (session state: {state})");
        }
        catch
        {
            // Another part of the server may have started or completed the unlock concurrently.
            var stateAfterUnlock = getState();
            Trace.WriteLine($"[VirtualBox.Runtime] Launch caller session state after UnlockMachine failure={stateAfterUnlock}.");
            if (stateAfterUnlock != SessionState.Unlocking &&
                stateAfterUnlock != SessionState.Unlocked &&
                stateAfterUnlock != SessionState.Null)
                throw;
        }
    }

    public static VirtualBoxProgress Launch<TMachine>(
        TMachine machine,
        Func<ISession> createSession,
        Func<TMachine, IntPtr, IntPtr, IntPtr, IntPtr> launch,
        string frontend,
        IEnumerable<string>? environmentChanges)
    {
        var session = createSession();
        try
        {
            using var frontendName = BStrHandle.Allocate(frontend);
            using var environment = ComSafeArrayMarshaller.CreateBstrArray(environmentChanges ?? Array.Empty<string>());
            var sessionPointer = ComObjectMarshaller.GetInterfacePointer<ISession>(session);
            try
            {
                var progressPointer = launch(
                    machine,
                    sessionPointer,
                    frontendName.DangerousGetHandle(),
                    environment.DangerousGetHandle());
                return new VirtualBoxProgress(
                    ComObjectMarshaller.FromIUnknown<IProgress>(progressPointer),
                    session,
                    () => UnlockLaunchSession(
                        () =>
                        {
                            HResult.ThrowIfFailed(session.State(out var state), "ISession.State");
                            return state;
                        },
                        () => session.UnlockMachine()));
            }
            finally
            {
                Marshal.Release(sessionPointer);
            }
        }
        catch
        {
            try { UnlockSessionIfLocked(session); }
            catch { /* Preserve the original launch failure. */ }
            ComObjectMarshaller.Release(session);
            throw;
        }
    }

    public static void SaveSettings<TMachine>(
        TMachine machine,
        Func<ISession> createSession,
        Func<TMachine, IntPtr, int> lockMachine,
        Func<IntPtr, TMachine> createMutableMachine,
        Action<TMachine> saveSettings)
    {
        var session = createSession();
        var locked = false;
        try
        {
            var sessionPointer = ComObjectMarshaller.GetInterfacePointer<ISession>(session);
            try
            {
                HResult.ThrowIfFailed(lockMachine(machine, sessionPointer), "IMachine.LockMachine");
                locked = true;
            }
            finally
            {
                Marshal.Release(sessionPointer);
            }

            HResult.ThrowIfFailed(session.Machine(out var mutableMachinePointer), "ISession.Machine");
            var mutableMachine = createMutableMachine(mutableMachinePointer);
            try
            {
                saveSettings(mutableMachine);
            }
            finally
            {
                ComObjectMarshaller.Release(mutableMachine);
            }
        }
        catch
        {
            if (locked)
            {
                try { UnlockSessionIfLocked(session); }
                catch { /* Preserve the original COM failure. */ }
            }

            ComObjectMarshaller.Release(session);
            throw;
        }

        try
        {
            if (locked)
                UnlockSessionIfLocked(session);
        }
        finally
        {
            ComObjectMarshaller.Release(session);
        }
    }

    public static VirtualBoxProgress SaveState<TMachine>(
        TMachine machine,
        Func<ISession> createSession,
        Func<TMachine, IntPtr, int> lockMachine,
        Func<IntPtr, TMachine> createMutableMachine,
        Func<TMachine, IntPtr> saveState)
        where TMachine : class
    {
        var session = createSession();
        var locked = false;
        TMachine? mutableMachine = null;
        try
        {
            var sessionPointer = ComObjectMarshaller.GetInterfacePointer<ISession>(session);
            try
            {
                HResult.ThrowIfFailed(lockMachine(machine, sessionPointer), "IMachine.LockMachine");
                locked = true;
            }
            finally
            {
                Marshal.Release(sessionPointer);
            }

            HResult.ThrowIfFailed(session.Machine(out var mutableMachinePointer), "ISession.Machine");
            mutableMachine = createMutableMachine(mutableMachinePointer);
            var progressPointer = saveState(mutableMachine);
            var progress = ComObjectMarshaller.FromIUnknown<IProgress>(progressPointer);
            return new VirtualBoxProgress(
                progress,
                session,
                () => UnlockSessionIfLocked(session));
        }
        catch
        {
            if (locked)
            {
                try { UnlockSessionIfLocked(session); }
                catch { /* Preserve the original COM failure. */ }
            }

            ComObjectMarshaller.Release(session);
            throw;
        }
        finally
        {
            ComObjectMarshaller.Release(mutableMachine);
        }
    }

    public static VirtualBoxProgress PowerDown<TMachine, TConsole>(
        TMachine machine,
        Func<ISession> createSession,
        Func<TMachine, IntPtr, int> lockMachine,
        Func<IntPtr, TConsole> createConsole,
        Func<TConsole, IntPtr> powerDown)
        where TConsole : class
    {
        var session = createSession();
        var locked = false;
        try
        {
            var sessionPointer = ComObjectMarshaller.GetInterfacePointer<ISession>(session);
            try
            {
                HResult.ThrowIfFailed(lockMachine(machine, sessionPointer), "IMachine.LockMachine");
                locked = true;
            }
            finally
            {
                Marshal.Release(sessionPointer);
            }

            HResult.ThrowIfFailed(session.Console(out var consolePointer), "ISession.Console");
            var console = createConsole(consolePointer);
            try
            {
                var progressPointer = powerDown(console);
                var progress = ComObjectMarshaller.FromIUnknown<IProgress>(progressPointer);
                return new VirtualBoxProgress(
                    progress,
                    session,
                    () => UnlockSessionIfLocked(session));
            }
            finally
            {
                ComObjectMarshaller.Release(console);
            }
        }
        catch
        {
            if (locked)
            {
                try { UnlockSessionIfLocked(session); }
                catch { /* Preserve the original COM failure. */ }
            }

            ComObjectMarshaller.Release(session);
            throw;
        }
    }

    public static bool ConsoleQuery<TMachine, TConsole>(
        TMachine machine,
        Func<ISession> createSession,
        Func<TMachine, IntPtr, int> lockMachine,
        Func<IntPtr, TConsole> createConsole,
        Func<TConsole, (int Result, string Operation, int Value)> query)
        where TConsole : class
    {
        var session = createSession();
        var locked = false;
        bool value;
        try
        {
            var sessionPointer = ComObjectMarshaller.GetInterfacePointer<ISession>(session);
            try
            {
                HResult.ThrowIfFailed(lockMachine(machine, sessionPointer), "IMachine.LockMachine");
                locked = true;
            }
            finally
            {
                Marshal.Release(sessionPointer);
            }

            HResult.ThrowIfFailed(session.Console(out var consolePointer), "ISession.Console");
            var console = createConsole(consolePointer);
            try
            {
                var result = query(console);
                HResult.ThrowIfFailed(result.Result, result.Operation);
                value = result.Value != 0;
            }
            finally
            {
                ComObjectMarshaller.Release(console);
            }
        }
        catch
        {
            if (locked)
            {
                try { UnlockSessionIfLocked(session); }
                catch { /* Preserve the original query failure. */ }
            }

            ComObjectMarshaller.Release(session);
            throw;
        }

        try
        {
            if (locked)
                UnlockSessionIfLocked(session);
            return value;
        }
        finally
        {
            ComObjectMarshaller.Release(session);
        }
    }

    public static (int Result, string Operation) DispatchConsoleCommand<TConsole>(
        TConsole console,
        VirtualBoxConsoleCommand command,
        Func<TConsole, int> pause,
        Func<TConsole, int> resume,
        Func<TConsole, int> reset,
        Func<TConsole, int> powerButton,
        Func<TConsole, int> sleepButton)
    {
        return command switch
        {
            VirtualBoxConsoleCommand.Pause => (pause(console), "IConsole.Pause"),
            VirtualBoxConsoleCommand.Resume => (resume(console), "IConsole.Resume"),
            VirtualBoxConsoleCommand.Reset => (reset(console), "IConsole.Reset"),
            VirtualBoxConsoleCommand.PowerButton => (powerButton(console), "IConsole.PowerButton"),
            VirtualBoxConsoleCommand.SleepButton => (sleepButton(console), "IConsole.SleepButton"),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, null)
        };
    }

    public static void ConsoleCommand<TMachine, TConsole>(
        TMachine machine,
        Func<ISession> createSession,
        Func<TMachine, IntPtr, int> lockMachine,
        Func<IntPtr, TConsole> createConsole,
        Func<TConsole, (int Result, string Operation)> command)
        where TConsole : class
    {
        var session = createSession();
        var locked = false;
        try
        {
            var sessionPointer = ComObjectMarshaller.GetInterfacePointer<ISession>(session);
            try
            {
                HResult.ThrowIfFailed(lockMachine(machine, sessionPointer), "IMachine.LockMachine");
                locked = true;
            }
            finally
            {
                Marshal.Release(sessionPointer);
            }

            HResult.ThrowIfFailed(session.Console(out var consolePointer), "ISession.Console");
            var console = createConsole(consolePointer);
            try
            {
                var result = command(console);
                HResult.ThrowIfFailed(result.Result, result.Operation);
            }
            finally
            {
                ComObjectMarshaller.Release(console);
            }
        }
        catch
        {
            if (locked)
            {
                try { UnlockSessionIfLocked(session); }
                catch { /* Preserve the original console-operation failure. */ }
            }

            ComObjectMarshaller.Release(session);
            throw;
        }

        try
        {
            if (locked)
                UnlockSessionIfLocked(session);
        }
        finally
        {
            ComObjectMarshaller.Release(session);
        }
    }

    public static VirtualBoxSnapshotOperation TakeSnapshot<TMachine>(
        TMachine machine,
        Func<ISession> createSession,
        Func<TMachine, IntPtr, int> lockMachine,
        Func<IntPtr, TMachine> createMutableMachine,
        string name,
        string? description,
        bool pause,
        Func<TMachine, IntPtr, IntPtr, int, (IntPtr SnapshotId, IntPtr Progress)> takeSnapshot)
        where TMachine : class
    {
        var session = createSession();
        var locked = false;
        TMachine? mutableMachine = null;
        try
        {
            var sessionPointer = ComObjectMarshaller.GetInterfacePointer<ISession>(session);
            try
            {
                HResult.ThrowIfFailed(lockMachine(machine, sessionPointer), "IMachine.LockMachine");
                locked = true;
            }
            finally
            {
                Marshal.Release(sessionPointer);
            }

            HResult.ThrowIfFailed(session.Machine(out var mutableMachinePointer), "ISession.Machine");
            mutableMachine = createMutableMachine(mutableMachinePointer);
            using var snapshotName = BStrHandle.Allocate(name);
            using var snapshotDescription = BStrHandle.Allocate(description ?? string.Empty);
            var result = takeSnapshot(
                mutableMachine,
                snapshotName.DangerousGetHandle(),
                snapshotDescription.DangerousGetHandle(),
                pause ? 1 : 0);

            using var id = BStrHandle.FromOwned(result.SnapshotId);
            var progress = ComObjectMarshaller.FromIUnknown<IProgress>(result.Progress);
            return new VirtualBoxSnapshotOperation(
                id.ToManagedString(),
                new VirtualBoxProgress(
                    progress,
                    session,
                    () => UnlockSessionIfLocked(session)));
        }
        catch
        {
            if (locked)
            {
                try { UnlockSessionIfLocked(session); }
                catch { /* Preserve the original COM failure. */ }
            }

            ComObjectMarshaller.Release(session);
            throw;
        }
        finally
        {
            ComObjectMarshaller.Release(mutableMachine);
        }
    }

    public static VirtualBoxProgress DeleteSnapshot<TMachine>(
        TMachine machine,
        Func<ISession> createSession,
        Func<TMachine, IntPtr, int> lockMachine,
        Func<IntPtr, TMachine> createMutableMachine,
        string snapshotId,
        Func<TMachine, IntPtr, IntPtr> deleteSnapshot)
        where TMachine : class
    {
        var session = createSession();
        var locked = false;
        TMachine? mutableMachine = null;
        try
        {
            var sessionPointer = ComObjectMarshaller.GetInterfacePointer<ISession>(session);
            try
            {
                HResult.ThrowIfFailed(lockMachine(machine, sessionPointer), "IMachine.LockMachine");
                locked = true;
            }
            finally
            {
                Marshal.Release(sessionPointer);
            }

            HResult.ThrowIfFailed(session.Machine(out var mutableMachinePointer), "ISession.Machine");
            mutableMachine = createMutableMachine(mutableMachinePointer);
            using var id = BStrHandle.Allocate(snapshotId);
            var progressPointer = deleteSnapshot(mutableMachine, id.DangerousGetHandle());
            var progress = ComObjectMarshaller.FromIUnknown<IProgress>(progressPointer);
            return new VirtualBoxProgress(
                progress,
                session,
                () => UnlockSessionIfLocked(session));
        }
        catch
        {
            if (locked)
            {
                try { UnlockSessionIfLocked(session); }
                catch { /* Preserve the original COM failure. */ }
            }

            ComObjectMarshaller.Release(session);
            throw;
        }
        finally
        {
            ComObjectMarshaller.Release(mutableMachine);
        }
    }
    public static VirtualBoxProgress RestoreSnapshot<TMachine, TSnapshot>(
        TMachine machine,
        Func<ISession> createSession,
        Func<TMachine, IntPtr, int> lockMachine,
        Func<IntPtr, TMachine> createMutableMachine,
        string snapshotId,
        Func<TMachine, IntPtr, (int Result, IntPtr Snapshot)> findSnapshot,
        Func<IntPtr, TSnapshot> createSnapshot,
        Func<TMachine, TSnapshot, (int Result, IntPtr Progress)> restoreSnapshot)
        where TMachine : class
        where TSnapshot : class
    {
        var session = createSession();
        var locked = false;
        TMachine? mutableMachine = null;
        TSnapshot? snapshot = null;
        try
        {
            var sessionPointer = ComObjectMarshaller.GetInterfacePointer<ISession>(session);
            try
            {
                HResult.ThrowIfFailed(lockMachine(machine, sessionPointer), "IMachine.LockMachine");
                locked = true;
            }
            finally
            {
                Marshal.Release(sessionPointer);
            }

            HResult.ThrowIfFailed(session.Machine(out var mutableMachinePointer), "ISession.Machine");
            mutableMachine = createMutableMachine(mutableMachinePointer);
            using var id = BStrHandle.Allocate(snapshotId);
            var findResult = findSnapshot(mutableMachine, id.DangerousGetHandle());
            if (findResult.Snapshot == IntPtr.Zero)
            {
                HResult.ThrowIfFailed(findResult.Result, "IMachine.FindSnapshot");
                throw new InvalidOperationException("IMachine.FindSnapshot succeeded without returning an ISnapshot interface.");
            }

            snapshot = createSnapshot(findResult.Snapshot);
            HResult.ThrowIfFailed(findResult.Result, "IMachine.FindSnapshot");
            var restoreResult = restoreSnapshot(mutableMachine, snapshot);
            if (restoreResult.Progress == IntPtr.Zero)
            {
                HResult.ThrowIfFailed(restoreResult.Result, "IMachine.RestoreSnapshot");
                throw new InvalidOperationException("IMachine.RestoreSnapshot succeeded without returning an IProgress interface.");
            }

            var progress = ComObjectMarshaller.FromIUnknown<IProgress>(restoreResult.Progress);
            try
            {
                HResult.ThrowIfFailed(restoreResult.Result, "IMachine.RestoreSnapshot");
                return new VirtualBoxProgress(progress, session, () => UnlockSessionIfLocked(session));
            }
            catch
            {
                ComObjectMarshaller.Release(progress);
                throw;
            }
        }
        catch
        {
            if (locked)
            {
                try { UnlockSessionIfLocked(session); }
                catch { /* Preserve the original COM failure. */ }
            }

            ComObjectMarshaller.Release(session);
            throw;
        }
        finally
        {
            ComObjectMarshaller.Release(snapshot);
            ComObjectMarshaller.Release(mutableMachine);
        }
    }

}

internal static class VirtualBoxRuntimeAdapterFactory
{
    internal static bool Supports(VirtualBoxReleaseProfile profile) =>
        profile.InteropNamespace is
            "VirtualBox.Interop.V6_1_4" or
            "VirtualBox.Interop.V7_0_6" or
            "VirtualBox.Interop.V7_1_8" or
            "VirtualBox.Interop.V7_2_24";

    internal static IVirtualBoxRuntimeAdapter Create(VirtualBoxReleaseProfile profile, VirtualBoxComSession session)
    {
        if (profile is null) throw new ArgumentNullException(nameof(profile));
        if (session is null) throw new ArgumentNullException(nameof(session));

        if (!string.Equals(profile.InteropNamespace, session.Profile.InteropNamespace, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"The COM session was activated for '{session.Profile.InteropNamespace}', but the requested runtime adapter targets '{profile.InteropNamespace}'.",
                nameof(session));
        }

        return profile.InteropNamespace switch
        {
            "VirtualBox.Interop.V6_1_4" => CreateV61(session),
            "VirtualBox.Interop.V7_0_6" => CreateV70(session),
            "VirtualBox.Interop.V7_1_8" => CreateV71(session),
            "VirtualBox.Interop.V7_2_24" => CreateV72(session),
            _ => throw new NotSupportedException($"No runtime adapter is registered for '{profile.InteropNamespace}'.")
        };
    }

    private static IVirtualBoxRuntimeAdapter CreateV61(VirtualBoxComSession session) =>
        new VirtualBoxRuntimeAdapter<VirtualBox.Interop.V6_1_4.IVirtualBox, VirtualBox.Interop.V6_1_4.IMachine>(
            session,
            virtualBox => ReadBstr(virtualBox.Version, "IVirtualBox.Version"),
            virtualBox => ReadBstr(virtualBox.HomeFolder, "IVirtualBox.HomeFolder"),
            virtualBox =>
            {
                HResult.ThrowIfFailed(virtualBox.Machines(out var pointer), "IVirtualBox.Machines");
                using var array = ComSafeArrayHandle.FromOwned(pointer);
                return ComSafeArrayMarshaller.ReadInterfaceArray<VirtualBox.Interop.V6_1_4.IMachine>(array);
            },
            (virtualBox, key) =>
            {
                using var name = BStrHandle.Allocate(key);
                HResult.ThrowIfFailed(virtualBox.FindMachine(name.DangerousGetHandle(), out var pointer), "IVirtualBox.FindMachine");
                return ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IMachine>(pointer);
            },
            virtualBox => ReadHost(virtualBox.Host, pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IHost>(pointer),
                (VirtualBox.Interop.V6_1_4.IHost value, out uint result) => value.ProcessorCount(out result),
                (VirtualBox.Interop.V6_1_4.IHost value, out uint result) => value.ProcessorOnlineCount(out result),
                (VirtualBox.Interop.V6_1_4.IHost value, out uint result) => value.ProcessorCoreCount(out result),
                (VirtualBox.Interop.V6_1_4.IHost value, out uint result) => value.ProcessorOnlineCoreCount(out result),
                (VirtualBox.Interop.V6_1_4.IHost value, out uint result) => value.MemorySize(out result),
                (VirtualBox.Interop.V6_1_4.IHost value, out uint result) => value.MemoryAvailable(out result),
                (VirtualBox.Interop.V6_1_4.IHost value, out IntPtr result) => value.OperatingSystem(out result),
                (VirtualBox.Interop.V6_1_4.IHost value, out IntPtr result) => value.OSVersion(out result),
                (VirtualBox.Interop.V6_1_4.IHost value, out long result) => value.UTCTime(out result),
                hostDrives: null,
                hostDriveSnapshot: null,
                audioDevices: null,
                audioDeviceSnapshot: null,
                videoInputDevices: (VirtualBox.Interop.V6_1_4.IHost value, out IntPtr result) => value.VideoInputDevices(out result),
                videoInputDeviceSnapshot: rawDevice => ReadHostVideoInputDevice((VirtualBox.Interop.V6_1_4.IHostVideoInputDevice)rawDevice),
                dvdDrives: (VirtualBox.Interop.V6_1_4.IHost value, out IntPtr result) => value.DVDDrives(out result),
                floppyDrives: (VirtualBox.Interop.V6_1_4.IHost value, out IntPtr result) => value.FloppyDrives(out result),
                nameServers: (VirtualBox.Interop.V6_1_4.IHost value, out IntPtr result) => value.NameServers(out result),
                domainName: (VirtualBox.Interop.V6_1_4.IHost value, out IntPtr result) => value.DomainName(out result),
                searchStrings: (VirtualBox.Interop.V6_1_4.IHost value, out IntPtr result) => value.SearchStrings(out result)),
            virtualBox => ReadHostNetworkInterfaces(
                virtualBox,
                item => { var resultCode = item.Host(out var pointer); return (resultCode, pointer); },
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IHost>(pointer),
                (VirtualBox.Interop.V6_1_4.IHost item, out IntPtr result) => item.NetworkInterfaces(out result),
                (VirtualBox.Interop.V6_1_4.IHostNetworkInterface item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V6_1_4.IHostNetworkInterface item, out IntPtr result) => item.ShortName(out result),
                (VirtualBox.Interop.V6_1_4.IHostNetworkInterface item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V6_1_4.IHostNetworkInterface item, out IntPtr result) => item.NetworkName(out result),
                (VirtualBox.Interop.V6_1_4.IHostNetworkInterface item, out int result) => item.DHCPEnabled(out result),
                (VirtualBox.Interop.V6_1_4.IHostNetworkInterface item, out IntPtr result) => item.IPAddress(out result),
                (VirtualBox.Interop.V6_1_4.IHostNetworkInterface item, out IntPtr result) => item.NetworkMask(out result),
                (VirtualBox.Interop.V6_1_4.IHostNetworkInterface item, out int result) => item.IPV6Supported(out result),
                (VirtualBox.Interop.V6_1_4.IHostNetworkInterface item, out IntPtr result) => item.IPV6Address(out result),
                (VirtualBox.Interop.V6_1_4.IHostNetworkInterface item, out uint result) => item.IPV6NetworkMaskPrefixLength(out result),
                (VirtualBox.Interop.V6_1_4.IHostNetworkInterface item, out IntPtr result) => item.HardwareAddress(out result),
                (VirtualBox.Interop.V6_1_4.IHostNetworkInterface item, out VirtualBox.Interop.V6_1_4.HostNetworkInterfaceMediumType result) => item.MediumType(out result),
                (VirtualBox.Interop.V6_1_4.IHostNetworkInterface item, out VirtualBox.Interop.V6_1_4.HostNetworkInterfaceStatus result) => item.Status(out result),
                (VirtualBox.Interop.V6_1_4.IHostNetworkInterface item, out VirtualBox.Interop.V6_1_4.HostNetworkInterfaceType result) => item.InterfaceType(out result),
                (VirtualBox.Interop.V6_1_4.IHostNetworkInterface item, out int result) => item.Wireless(out result)),
            virtualBox => ReadDhcpServers(
                virtualBox,
                (VirtualBox.Interop.V6_1_4.IVirtualBox item, out IntPtr result) => item.DHCPServers(out result),
                (VirtualBox.Interop.V6_1_4.IDHCPServer item, out IntPtr result) => item.NetworkName(out result),
                (VirtualBox.Interop.V6_1_4.IDHCPServer item, out int result) => item.Enabled(out result),
                (VirtualBox.Interop.V6_1_4.IDHCPServer item, out IntPtr result) => item.IPAddress(out result),
                (VirtualBox.Interop.V6_1_4.IDHCPServer item, out IntPtr result) => item.NetworkMask(out result),
                (VirtualBox.Interop.V6_1_4.IDHCPServer item, out IntPtr result) => item.LowerIP(out result),
                (VirtualBox.Interop.V6_1_4.IDHCPServer item, out IntPtr result) => item.UpperIP(out result)),



             virtualBox => ReadHostUsbDeviceFilters(
                 virtualBox,
                 item => { var resultCode = item.Host(out var pointer); return (resultCode, pointer); },
                 pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IHost>(pointer),
                 (VirtualBox.Interop.V6_1_4.IHost item, out IntPtr result) => item.USBDeviceFilters(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDeviceFilter item, out IntPtr result) => item.Name(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDeviceFilter item, out int result) => item.Active(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDeviceFilter item, out IntPtr result) => item.VendorId(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDeviceFilter item, out IntPtr result) => item.ProductId(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDeviceFilter item, out IntPtr result) => item.Revision(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDeviceFilter item, out IntPtr result) => item.Manufacturer(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDeviceFilter item, out IntPtr result) => item.Product(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDeviceFilter item, out IntPtr result) => item.SerialNumber(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDeviceFilter item, out IntPtr result) => item.Port(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDeviceFilter item, out IntPtr result) => item.Remote(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDeviceFilter item, out uint result) => item.MaskedInterfaces(out result),
                 item =>
                 {
                     var resultCode = item.Action(out var action);
                     HResult.ThrowIfFailed(resultCode, "IHostUSBDeviceFilter.Action");
                     return action.ToString() switch
                     {
                         "Ignore" => VirtualBoxUsbDeviceFilterAction.Ignore,
                         "Hold" => VirtualBoxUsbDeviceFilterAction.Hold,
                         _ => throw new NotSupportedException($"Unsupported host USB filter action '{action}'.")
                     };
                 }),
             virtualBox => ReadHostUsbDevices(
                 virtualBox,
                 item => { var resultCode = item.Host(out var pointer); return (resultCode, pointer); },
                 pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IHost>(pointer),
                 (VirtualBox.Interop.V6_1_4.IHost item, out IntPtr result) => item.USBDevices(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out IntPtr result) => item.Id(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out ushort result) => item.VendorId(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out ushort result) => item.ProductId(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out ushort result) => item.Revision(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out IntPtr result) => item.Manufacturer(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out IntPtr result) => item.Product(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out IntPtr result) => item.SerialNumber(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out IntPtr result) => item.Address(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out ushort result) => item.Port(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out IntPtr result) => item.PortPath(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out ushort result) => item.Version(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out VirtualBox.Interop.V6_1_4.USBConnectionSpeed result) => item.Speed(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out int result) => item.Remote(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out IntPtr result) => item.DeviceInfo(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out IntPtr result) => item.Backend(out result),
                 (VirtualBox.Interop.V6_1_4.IHostUSBDevice item, out VirtualBox.Interop.V6_1_4.USBDeviceState result) => item.State(out result)),
             virtualBox => ReadSystemProperties(virtualBox.SystemProperties, pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ISystemProperties>(pointer),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out uint result) => value.MinGuestRAM(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out uint result) => value.MaxGuestRAM(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out uint result) => value.MinGuestVRAM(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out uint result) => value.MaxGuestVRAM(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out long result) => value.InfoVDSize(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out long result) => value.FreeDiskSpaceWarning(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out uint result) => value.FreeDiskSpacePercentWarning(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out long result) => value.FreeDiskSpaceError(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out uint result) => value.FreeDiskSpacePercentError(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out uint result) => value.LogHistoryCount(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out uint result) => value.MinGuestCPUCount(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out uint result) => value.MaxGuestCPUCount(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out uint result) => value.MaxGuestMonitors(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.DefaultMachineFolder(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.DefaultHardDiskFormat(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.LoggingLevel(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.VRDEAuthLibrary(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.WebServiceAuthLibrary(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.DefaultVRDEExtPack(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.AutostartDatabasePath(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.DefaultAdditionsISO(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.DefaultFrontend(out result),
                (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.ProxyURL(out result),
                 (VirtualBox.Interop.V6_1_4.ISystemProperties value, out VirtualBox.Interop.V6_1_4.AudioDriverType result) => value.DefaultAudioDriver(out result),
                 (VirtualBox.Interop.V6_1_4.ISystemProperties value, out VirtualBox.Interop.V6_1_4.ProxyMode result) => value.ProxyMode(out result),
                 defaultCryptoExtPack: null, languageId: null,
                 (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.SupportedClipboardModes(out result),
                 (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.SupportedDnDModes(out result),
                 typeof(VirtualBox.Interop.V6_1_4.ClipboardMode), typeof(VirtualBox.Interop.V6_1_4.DnDMode), null, null,
                  (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.SupportedPointingHIDTypes(out result),
                  typeof(VirtualBox.Interop.V6_1_4.PointingHIDType),
                  (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.SupportedKeyboardHIDTypes(out result),
                  typeof(VirtualBox.Interop.V6_1_4.KeyboardHIDType),
                  (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.SupportedVFSTypes(out result),
                  typeof(VirtualBox.Interop.V6_1_4.VFSType),
                  (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.SupportedImportOptions(out result),
                  typeof(VirtualBox.Interop.V6_1_4.ImportOptions),
                  (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.SupportedExportOptions(out result),
                  typeof(VirtualBox.Interop.V6_1_4.ExportOptions),
                  (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.SupportedRecordingAudioCodecs(out result),
                  typeof(VirtualBox.Interop.V6_1_4.RecordingAudioCodec),
                  (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.SupportedRecordingVideoCodecs(out result),
                  typeof(VirtualBox.Interop.V6_1_4.RecordingVideoCodec),
                  null, null, null, null,
                  (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.SupportedParavirtProviders(out result),
                  typeof(VirtualBox.Interop.V6_1_4.ParavirtProvider),
                  (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.SupportedNetworkAdapterTypes(out result),
                  typeof(VirtualBox.Interop.V6_1_4.NetworkAdapterType),
                  (VirtualBox.Interop.V6_1_4.ISystemProperties value, out IntPtr result) => value.SupportedNetworkAttachmentTypes(out result),
                  typeof(VirtualBox.Interop.V6_1_4.NetworkAttachmentType),
                  null,
                  value => ReadLegacySystemProperties(value,
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out int result) => item.RawModeSupported(out result),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out int result) => item.ExclusiveHwVirt(out result),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out uint result) => item.SerialPortCount(out result),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out uint result) => item.ParallelPortCount(out result),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out uint result) => item.MaxBootPosition(out result),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.SupportedFirmwareTypes(out result),
                      typeof(VirtualBox.Interop.V6_1_4.FirmwareType),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.SupportedUartTypes(out result),
                      typeof(VirtualBox.Interop.V6_1_4.UartType),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.SupportedUSBControllerTypes(out result),
                      typeof(VirtualBox.Interop.V6_1_4.USBControllerType),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.SupportedAudioControllerTypes(out result),
                      typeof(VirtualBox.Interop.V6_1_4.AudioControllerType),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.SupportedStorageBuses(out result),
                      typeof(VirtualBox.Interop.V6_1_4.StorageBus),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.SupportedStorageControllerTypes(out result),
                      typeof(VirtualBox.Interop.V6_1_4.StorageControllerType),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.SupportedChipsetTypes(out result),
                      typeof(VirtualBox.Interop.V6_1_4.ChipsetType),
                      null, null, null, null),
                  value => ReadAdditionalSystemProperties(value,
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.ScreenShotFormats(out result),
                      typeof(VirtualBox.Interop.V6_1_4.BitmapFormat),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.SupportedRecordingVSMethods(out result),
                      typeof(VirtualBox.Interop.V6_1_4.RecordingVideoScalingMethod),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.SupportedRecordingVRCModes(out result),
                      typeof(VirtualBox.Interop.V6_1_4.RecordingVideoRateControlMode),
                      null,
                      null,
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.SupportedGraphicsControllerTypes(out result),
                      typeof(VirtualBox.Interop.V6_1_4.GraphicsControllerType),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.SupportedCloneOptions(out result),
                      typeof(VirtualBox.Interop.V6_1_4.CloneOptions),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.SupportedAutostopTypes(out result),
                      typeof(VirtualBox.Interop.V6_1_4.AutostopType),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.SupportedVMProcPriorities(out result),
                      typeof(VirtualBox.Interop.V6_1_4.VMProcPriority),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.SupportedPortModes(out result),
                      typeof(VirtualBox.Interop.V6_1_4.PortMode),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.SupportedAudioDriverTypes(out result),
                      typeof(VirtualBox.Interop.V6_1_4.AudioDriverType),
                      (VirtualBox.Interop.V6_1_4.ISystemProperties item, out IntPtr result) => item.MediumFormats(out result),
                      (VirtualBox.Interop.V6_1_4.IMediumFormat item) => ReadMediumFormat(item))),
            virtualBox => GetInterface(virtualBox.Host, "IVirtualBox.Host", pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IHost>(pointer)),
            virtualBox => GetInterface(virtualBox.SystemProperties, "IVirtualBox.SystemProperties", pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ISystemProperties>(pointer)),
            CreateMachineV61,
            CreateMachineObjectV61,
            OpenMachineObjectV61,
            RegisterMachineObjectV61);

    private static IVirtualBoxRuntimeAdapter CreateV70(VirtualBoxComSession session) =>
        new VirtualBoxRuntimeAdapter<VirtualBox.Interop.V7_0_6.IVirtualBox, VirtualBox.Interop.V7_0_6.IMachine>(
            session,
            virtualBox => ReadBstr(virtualBox.Version, "IVirtualBox.Version"),
            virtualBox => ReadBstr(virtualBox.HomeFolder, "IVirtualBox.HomeFolder"),
            virtualBox =>
            {
                HResult.ThrowIfFailed(virtualBox.Machines(out var pointer), "IVirtualBox.Machines");
                using var array = ComSafeArrayHandle.FromOwned(pointer);
                return ComSafeArrayMarshaller.ReadInterfaceArray<VirtualBox.Interop.V7_0_6.IMachine>(array);
            },
            (virtualBox, key) =>
            {
                using var name = BStrHandle.Allocate(key);
                HResult.ThrowIfFailed(virtualBox.FindMachine(name.DangerousGetHandle(), out var pointer), "IVirtualBox.FindMachine");
                return ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IMachine>(pointer);
            },
            virtualBox => ReadHost(virtualBox.Host, pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IHost>(pointer),
                (VirtualBox.Interop.V7_0_6.IHost value, out uint result) => value.ProcessorCount(out result),
                (VirtualBox.Interop.V7_0_6.IHost value, out uint result) => value.ProcessorOnlineCount(out result),
                (VirtualBox.Interop.V7_0_6.IHost value, out uint result) => value.ProcessorCoreCount(out result),
                (VirtualBox.Interop.V7_0_6.IHost value, out uint result) => value.ProcessorOnlineCoreCount(out result),
                (VirtualBox.Interop.V7_0_6.IHost value, out uint result) => value.MemorySize(out result),
                (VirtualBox.Interop.V7_0_6.IHost value, out uint result) => value.MemoryAvailable(out result),
                (VirtualBox.Interop.V7_0_6.IHost value, out IntPtr result) => value.OperatingSystem(out result),
                (VirtualBox.Interop.V7_0_6.IHost value, out IntPtr result) => value.OSVersion(out result),
                (VirtualBox.Interop.V7_0_6.IHost value, out long result) => value.UTCTime(out result),
                hostDrives: (VirtualBox.Interop.V7_0_6.IHost value, out IntPtr result) => value.HostDrives(out result),
                hostDriveSnapshot: rawDrive => ReadHostPhysicalDrive((VirtualBox.Interop.V7_0_6.IHostDrive)rawDrive),
                audioDevices: (VirtualBox.Interop.V7_0_6.IHost value, out IntPtr result) => value.AudioDevices(out result),
                audioDeviceSnapshot: rawDevice => ReadHostAudioDevice((VirtualBox.Interop.V7_0_6.IHostAudioDevice)rawDevice),
                videoInputDevices: (VirtualBox.Interop.V7_0_6.IHost value, out IntPtr result) => value.VideoInputDevices(out result),
                videoInputDeviceSnapshot: rawDevice => ReadHostVideoInputDevice((VirtualBox.Interop.V7_0_6.IHostVideoInputDevice)rawDevice),
                dvdDrives: (VirtualBox.Interop.V7_0_6.IHost value, out IntPtr result) => value.DVDDrives(out result),
                floppyDrives: (VirtualBox.Interop.V7_0_6.IHost value, out IntPtr result) => value.FloppyDrives(out result),
                nameServers: (VirtualBox.Interop.V7_0_6.IHost value, out IntPtr result) => value.NameServers(out result),
                domainName: (VirtualBox.Interop.V7_0_6.IHost value, out IntPtr result) => value.DomainName(out result),
                searchStrings: (VirtualBox.Interop.V7_0_6.IHost value, out IntPtr result) => value.SearchStrings(out result)),
            virtualBox => ReadHostNetworkInterfaces(
                virtualBox,
                item => { var resultCode = item.Host(out var pointer); return (resultCode, pointer); },
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IHost>(pointer),
                (VirtualBox.Interop.V7_0_6.IHost item, out IntPtr result) => item.NetworkInterfaces(out result),
                (VirtualBox.Interop.V7_0_6.IHostNetworkInterface item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_0_6.IHostNetworkInterface item, out IntPtr result) => item.ShortName(out result),
                (VirtualBox.Interop.V7_0_6.IHostNetworkInterface item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V7_0_6.IHostNetworkInterface item, out IntPtr result) => item.NetworkName(out result),
                (VirtualBox.Interop.V7_0_6.IHostNetworkInterface item, out int result) => item.DHCPEnabled(out result),
                (VirtualBox.Interop.V7_0_6.IHostNetworkInterface item, out IntPtr result) => item.IPAddress(out result),
                (VirtualBox.Interop.V7_0_6.IHostNetworkInterface item, out IntPtr result) => item.NetworkMask(out result),
                (VirtualBox.Interop.V7_0_6.IHostNetworkInterface item, out int result) => item.IPV6Supported(out result),
                (VirtualBox.Interop.V7_0_6.IHostNetworkInterface item, out IntPtr result) => item.IPV6Address(out result),
                (VirtualBox.Interop.V7_0_6.IHostNetworkInterface item, out uint result) => item.IPV6NetworkMaskPrefixLength(out result),
                (VirtualBox.Interop.V7_0_6.IHostNetworkInterface item, out IntPtr result) => item.HardwareAddress(out result),
                (VirtualBox.Interop.V7_0_6.IHostNetworkInterface item, out VirtualBox.Interop.V7_0_6.HostNetworkInterfaceMediumType result) => item.MediumType(out result),
                (VirtualBox.Interop.V7_0_6.IHostNetworkInterface item, out VirtualBox.Interop.V7_0_6.HostNetworkInterfaceStatus result) => item.Status(out result),
                (VirtualBox.Interop.V7_0_6.IHostNetworkInterface item, out VirtualBox.Interop.V7_0_6.HostNetworkInterfaceType result) => item.InterfaceType(out result),
                (VirtualBox.Interop.V7_0_6.IHostNetworkInterface item, out int result) => item.Wireless(out result)),
            virtualBox => ReadDhcpServers(
                virtualBox,
                (VirtualBox.Interop.V7_0_6.IVirtualBox item, out IntPtr result) => item.DHCPServers(out result),
                (VirtualBox.Interop.V7_0_6.IDHCPServer item, out IntPtr result) => item.NetworkName(out result),
                (VirtualBox.Interop.V7_0_6.IDHCPServer item, out int result) => item.Enabled(out result),
                (VirtualBox.Interop.V7_0_6.IDHCPServer item, out IntPtr result) => item.IPAddress(out result),
                (VirtualBox.Interop.V7_0_6.IDHCPServer item, out IntPtr result) => item.NetworkMask(out result),
                (VirtualBox.Interop.V7_0_6.IDHCPServer item, out IntPtr result) => item.LowerIP(out result),
                (VirtualBox.Interop.V7_0_6.IDHCPServer item, out IntPtr result) => item.UpperIP(out result)),
            virtualBox => ReadHostUsbDeviceFilters(
                 virtualBox,
                 item => { var resultCode = item.Host(out var pointer); return (resultCode, pointer); },
                 pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IHost>(pointer),
                 (VirtualBox.Interop.V7_0_6.IHost item, out IntPtr result) => item.USBDeviceFilters(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDeviceFilter item, out IntPtr result) => item.Name(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDeviceFilter item, out int result) => item.Active(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDeviceFilter item, out IntPtr result) => item.VendorId(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDeviceFilter item, out IntPtr result) => item.ProductId(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDeviceFilter item, out IntPtr result) => item.Revision(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDeviceFilter item, out IntPtr result) => item.Manufacturer(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDeviceFilter item, out IntPtr result) => item.Product(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDeviceFilter item, out IntPtr result) => item.SerialNumber(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDeviceFilter item, out IntPtr result) => item.Port(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDeviceFilter item, out IntPtr result) => item.Remote(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDeviceFilter item, out uint result) => item.MaskedInterfaces(out result),
                 item =>
                 {
                     var resultCode = item.Action(out var action);
                     HResult.ThrowIfFailed(resultCode, "IHostUSBDeviceFilter.Action");
                     return action.ToString() switch
                     {
                         "Ignore" => VirtualBoxUsbDeviceFilterAction.Ignore,
                         "Hold" => VirtualBoxUsbDeviceFilterAction.Hold,
                         _ => throw new NotSupportedException($"Unsupported host USB filter action '{action}'.")
                     };
                 }),
             virtualBox => ReadHostUsbDevices(
                 virtualBox,
                 item => { var resultCode = item.Host(out var pointer); return (resultCode, pointer); },
                 pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IHost>(pointer),
                 (VirtualBox.Interop.V7_0_6.IHost item, out IntPtr result) => item.USBDevices(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out IntPtr result) => item.Id(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out ushort result) => item.VendorId(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out ushort result) => item.ProductId(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out ushort result) => item.Revision(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out IntPtr result) => item.Manufacturer(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out IntPtr result) => item.Product(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out IntPtr result) => item.SerialNumber(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out IntPtr result) => item.Address(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out ushort result) => item.Port(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out IntPtr result) => item.PortPath(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out ushort result) => item.Version(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out VirtualBox.Interop.V7_0_6.USBConnectionSpeed result) => item.Speed(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out int result) => item.Remote(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out IntPtr result) => item.DeviceInfo(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out IntPtr result) => item.Backend(out result),
                 (VirtualBox.Interop.V7_0_6.IHostUSBDevice item, out VirtualBox.Interop.V7_0_6.USBDeviceState result) => item.State(out result)),
             virtualBox => ReadSystemProperties(virtualBox.SystemProperties, pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ISystemProperties>(pointer),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out uint result) => value.MinGuestRAM(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out uint result) => value.MaxGuestRAM(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out uint result) => value.MinGuestVRAM(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out uint result) => value.MaxGuestVRAM(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out long result) => value.InfoVDSize(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out long result) => value.FreeDiskSpaceWarning(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out uint result) => value.FreeDiskSpacePercentWarning(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out long result) => value.FreeDiskSpaceError(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out uint result) => value.FreeDiskSpacePercentError(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out uint result) => value.LogHistoryCount(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out uint result) => value.MinGuestCPUCount(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out uint result) => value.MaxGuestCPUCount(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out uint result) => value.MaxGuestMonitors(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.DefaultMachineFolder(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.DefaultHardDiskFormat(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.LoggingLevel(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.VRDEAuthLibrary(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.WebServiceAuthLibrary(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.DefaultVRDEExtPack(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.AutostartDatabasePath(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.DefaultAdditionsISO(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.DefaultFrontend(out result),
                (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.ProxyURL(out result),
                 (VirtualBox.Interop.V7_0_6.ISystemProperties value, out VirtualBox.Interop.V7_0_6.AudioDriverType result) => value.DefaultAudioDriver(out result),
                 (VirtualBox.Interop.V7_0_6.ISystemProperties value, out VirtualBox.Interop.V7_0_6.ProxyMode result) => value.ProxyMode(out result),
                 (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.DefaultCryptoExtPack(out result),
                 (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.LanguageId(out result),
                 (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.SupportedClipboardModes(out result),
                 (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.SupportedDnDModes(out result),
                 typeof(VirtualBox.Interop.V7_0_6.ClipboardMode), typeof(VirtualBox.Interop.V7_0_6.DnDMode), null, null,
                  (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.SupportedPointingHIDTypes(out result),
                  typeof(VirtualBox.Interop.V7_0_6.PointingHIDType),
                  (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.SupportedKeyboardHIDTypes(out result),
                  typeof(VirtualBox.Interop.V7_0_6.KeyboardHIDType),
                  (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.SupportedVFSTypes(out result),
                  typeof(VirtualBox.Interop.V7_0_6.VFSType),
                  (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.SupportedImportOptions(out result),
                  typeof(VirtualBox.Interop.V7_0_6.ImportOptions),
                  (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.SupportedExportOptions(out result),
                  typeof(VirtualBox.Interop.V7_0_6.ExportOptions),
                  (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.SupportedRecordingAudioCodecs(out result),
                  typeof(VirtualBox.Interop.V7_0_6.RecordingAudioCodec),
                  (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.SupportedRecordingVideoCodecs(out result),
                  typeof(VirtualBox.Interop.V7_0_6.RecordingVideoCodec),
                  (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.SupportedRecordingFeatures(out result),
                  typeof(VirtualBox.Interop.V7_0_6.RecordingFeature),
                  null, null,
                  (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.SupportedParavirtProviders(out result),
                  typeof(VirtualBox.Interop.V7_0_6.ParavirtProvider),
                  (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.SupportedNetworkAdapterTypes(out result),
                  typeof(VirtualBox.Interop.V7_0_6.NetworkAdapterType),
                  (VirtualBox.Interop.V7_0_6.ISystemProperties value, out IntPtr result) => value.SupportedNetworkAttachmentTypes(out result),
                  typeof(VirtualBox.Interop.V7_0_6.NetworkAttachmentType),
                  null,
                  value => ReadLegacySystemProperties(value,
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out int result) => item.RawModeSupported(out result),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out int result) => item.ExclusiveHwVirt(out result),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out uint result) => item.SerialPortCount(out result),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out uint result) => item.ParallelPortCount(out result),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out uint result) => item.MaxBootPosition(out result),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedFirmwareTypes(out result),
                      typeof(VirtualBox.Interop.V7_0_6.FirmwareType),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedUartTypes(out result),
                      typeof(VirtualBox.Interop.V7_0_6.UartType),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedUSBControllerTypes(out result),
                      typeof(VirtualBox.Interop.V7_0_6.USBControllerType),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedAudioControllerTypes(out result),
                      typeof(VirtualBox.Interop.V7_0_6.AudioControllerType),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedStorageBuses(out result),
                      typeof(VirtualBox.Interop.V7_0_6.StorageBus),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedStorageControllerTypes(out result),
                      typeof(VirtualBox.Interop.V7_0_6.StorageControllerType),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedChipsetTypes(out result),
                      typeof(VirtualBox.Interop.V7_0_6.ChipsetType),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedIommuTypes(out result),
                      typeof(VirtualBox.Interop.V7_0_6.IommuType),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedTpmTypes(out result),
                      typeof(VirtualBox.Interop.V7_0_6.TpmType)),
                  value => ReadAdditionalSystemProperties(value,
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.ScreenShotFormats(out result),
                      typeof(VirtualBox.Interop.V7_0_6.BitmapFormat),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedRecordingVSModes(out result),
                      typeof(VirtualBox.Interop.V7_0_6.RecordingVideoScalingMode),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedRecordingVRCModes(out result),
                      typeof(VirtualBox.Interop.V7_0_6.RecordingRateControlMode),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedRecordingARCModes(out result),
                      typeof(VirtualBox.Interop.V7_0_6.RecordingRateControlMode),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedGraphicsControllerTypes(out result),
                      typeof(VirtualBox.Interop.V7_0_6.GraphicsControllerType),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedCloneOptions(out result),
                      typeof(VirtualBox.Interop.V7_0_6.CloneOptions),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedAutostopTypes(out result),
                      typeof(VirtualBox.Interop.V7_0_6.AutostopType),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedVMProcPriorities(out result),
                      typeof(VirtualBox.Interop.V7_0_6.VMProcPriority),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedPortModes(out result),
                      typeof(VirtualBox.Interop.V7_0_6.PortMode),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.SupportedAudioDriverTypes(out result),
                      typeof(VirtualBox.Interop.V7_0_6.AudioDriverType),
                      (VirtualBox.Interop.V7_0_6.ISystemProperties item, out IntPtr result) => item.MediumFormats(out result),
                      (VirtualBox.Interop.V7_0_6.IMediumFormat item) => ReadMediumFormat(item))),
            virtualBox => GetInterface(virtualBox.Host, "IVirtualBox.Host", pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IHost>(pointer)),
            virtualBox => GetInterface(virtualBox.SystemProperties, "IVirtualBox.SystemProperties", pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ISystemProperties>(pointer)),
            CreateMachineV70,
            CreateMachineObjectV70,
            OpenMachineObjectV70,
            RegisterMachineObjectV70);

    private static IVirtualBoxRuntimeAdapter CreateV71(VirtualBoxComSession session) =>
        new VirtualBoxRuntimeAdapter<VirtualBox.Interop.V7_1_8.IVirtualBox, VirtualBox.Interop.V7_1_8.IMachine>(
            session,
            virtualBox => ReadBstr(virtualBox.Version, "IVirtualBox.Version"),
            virtualBox => ReadBstr(virtualBox.HomeFolder, "IVirtualBox.HomeFolder"),
            virtualBox =>
            {
                HResult.ThrowIfFailed(virtualBox.Machines(out var pointer), "IVirtualBox.Machines");
                using var array = ComSafeArrayHandle.FromOwned(pointer);
                return ComSafeArrayMarshaller.ReadInterfaceArray<VirtualBox.Interop.V7_1_8.IMachine>(array);
            },
            (virtualBox, key) =>
            {
                using var name = BStrHandle.Allocate(key);
                HResult.ThrowIfFailed(virtualBox.FindMachine(name.DangerousGetHandle(), out var pointer), "IVirtualBox.FindMachine");
                return ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IMachine>(pointer);
            },
            virtualBox => ReadHost(virtualBox.Host, pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IHost>(pointer),
                (VirtualBox.Interop.V7_1_8.IHost value, out uint result) => value.ProcessorCount(out result),
                (VirtualBox.Interop.V7_1_8.IHost value, out uint result) => value.ProcessorOnlineCount(out result),
                (VirtualBox.Interop.V7_1_8.IHost value, out uint result) => value.ProcessorCoreCount(out result),
                (VirtualBox.Interop.V7_1_8.IHost value, out uint result) => value.ProcessorOnlineCoreCount(out result),
                (VirtualBox.Interop.V7_1_8.IHost value, out uint result) => value.MemorySize(out result),
                (VirtualBox.Interop.V7_1_8.IHost value, out uint result) => value.MemoryAvailable(out result),
                (VirtualBox.Interop.V7_1_8.IHost value, out IntPtr result) => value.OperatingSystem(out result),
                (VirtualBox.Interop.V7_1_8.IHost value, out IntPtr result) => value.OSVersion(out result),
                (VirtualBox.Interop.V7_1_8.IHost value, out long result) => value.UTCTime(out result),
                hostDrives: (VirtualBox.Interop.V7_1_8.IHost value, out IntPtr result) => value.HostDrives(out result),
                hostDriveSnapshot: rawDrive => ReadHostPhysicalDrive((VirtualBox.Interop.V7_1_8.IHostDrive)rawDrive),
                audioDevices: (VirtualBox.Interop.V7_1_8.IHost value, out IntPtr result) => value.AudioDevices(out result),
                audioDeviceSnapshot: rawDevice => ReadHostAudioDevice((VirtualBox.Interop.V7_1_8.IHostAudioDevice)rawDevice),
                videoInputDevices: (VirtualBox.Interop.V7_1_8.IHost value, out IntPtr result) => value.VideoInputDevices(out result),
                videoInputDeviceSnapshot: rawDevice => ReadHostVideoInputDevice((VirtualBox.Interop.V7_1_8.IHostVideoInputDevice)rawDevice),
                dvdDrives: (VirtualBox.Interop.V7_1_8.IHost value, out IntPtr result) => value.DVDDrives(out result),
                floppyDrives: (VirtualBox.Interop.V7_1_8.IHost value, out IntPtr result) => value.FloppyDrives(out result),
                nameServers: (VirtualBox.Interop.V7_1_8.IHost value, out IntPtr result) => value.NameServers(out result),
                domainName: (VirtualBox.Interop.V7_1_8.IHost value, out IntPtr result) => value.DomainName(out result),
                searchStrings: (VirtualBox.Interop.V7_1_8.IHost value, out IntPtr result) => value.SearchStrings(out result)),
            virtualBox => ReadHostNetworkInterfaces(
                virtualBox,
                item => { var resultCode = item.Host(out var pointer); return (resultCode, pointer); },
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IHost>(pointer),
                (VirtualBox.Interop.V7_1_8.IHost item, out IntPtr result) => item.NetworkInterfaces(out result),
                (VirtualBox.Interop.V7_1_8.IHostNetworkInterface item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_1_8.IHostNetworkInterface item, out IntPtr result) => item.ShortName(out result),
                (VirtualBox.Interop.V7_1_8.IHostNetworkInterface item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V7_1_8.IHostNetworkInterface item, out IntPtr result) => item.NetworkName(out result),
                (VirtualBox.Interop.V7_1_8.IHostNetworkInterface item, out int result) => item.DHCPEnabled(out result),
                (VirtualBox.Interop.V7_1_8.IHostNetworkInterface item, out IntPtr result) => item.IPAddress(out result),
                (VirtualBox.Interop.V7_1_8.IHostNetworkInterface item, out IntPtr result) => item.NetworkMask(out result),
                (VirtualBox.Interop.V7_1_8.IHostNetworkInterface item, out int result) => item.IPV6Supported(out result),
                (VirtualBox.Interop.V7_1_8.IHostNetworkInterface item, out IntPtr result) => item.IPV6Address(out result),
                (VirtualBox.Interop.V7_1_8.IHostNetworkInterface item, out uint result) => item.IPV6NetworkMaskPrefixLength(out result),
                (VirtualBox.Interop.V7_1_8.IHostNetworkInterface item, out IntPtr result) => item.HardwareAddress(out result),
                (VirtualBox.Interop.V7_1_8.IHostNetworkInterface item, out VirtualBox.Interop.V7_1_8.HostNetworkInterfaceMediumType result) => item.MediumType(out result),
                (VirtualBox.Interop.V7_1_8.IHostNetworkInterface item, out VirtualBox.Interop.V7_1_8.HostNetworkInterfaceStatus result) => item.Status(out result),
                (VirtualBox.Interop.V7_1_8.IHostNetworkInterface item, out VirtualBox.Interop.V7_1_8.HostNetworkInterfaceType result) => item.InterfaceType(out result),
                (VirtualBox.Interop.V7_1_8.IHostNetworkInterface item, out int result) => item.Wireless(out result)),
            virtualBox => ReadDhcpServers(
                virtualBox,
                (VirtualBox.Interop.V7_1_8.IVirtualBox item, out IntPtr result) => item.DHCPServers(out result),
                (VirtualBox.Interop.V7_1_8.IDHCPServer item, out IntPtr result) => item.NetworkName(out result),
                (VirtualBox.Interop.V7_1_8.IDHCPServer item, out int result) => item.Enabled(out result),
                (VirtualBox.Interop.V7_1_8.IDHCPServer item, out IntPtr result) => item.IPAddress(out result),
                (VirtualBox.Interop.V7_1_8.IDHCPServer item, out IntPtr result) => item.NetworkMask(out result),
                (VirtualBox.Interop.V7_1_8.IDHCPServer item, out IntPtr result) => item.LowerIP(out result),
                (VirtualBox.Interop.V7_1_8.IDHCPServer item, out IntPtr result) => item.UpperIP(out result)),
            virtualBox => ReadHostUsbDeviceFilters(
                 virtualBox,
                 item => { var resultCode = item.Host(out var pointer); return (resultCode, pointer); },
                 pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IHost>(pointer),
                 (VirtualBox.Interop.V7_1_8.IHost item, out IntPtr result) => item.USBDeviceFilters(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDeviceFilter item, out IntPtr result) => item.Name(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDeviceFilter item, out int result) => item.Active(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDeviceFilter item, out IntPtr result) => item.VendorId(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDeviceFilter item, out IntPtr result) => item.ProductId(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDeviceFilter item, out IntPtr result) => item.Revision(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDeviceFilter item, out IntPtr result) => item.Manufacturer(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDeviceFilter item, out IntPtr result) => item.Product(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDeviceFilter item, out IntPtr result) => item.SerialNumber(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDeviceFilter item, out IntPtr result) => item.Port(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDeviceFilter item, out IntPtr result) => item.Remote(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDeviceFilter item, out uint result) => item.MaskedInterfaces(out result),
                 item =>
                 {
                     var resultCode = item.Action(out var action);
                     HResult.ThrowIfFailed(resultCode, "IHostUSBDeviceFilter.Action");
                     return action.ToString() switch
                     {
                         "Ignore" => VirtualBoxUsbDeviceFilterAction.Ignore,
                         "Hold" => VirtualBoxUsbDeviceFilterAction.Hold,
                         _ => throw new NotSupportedException($"Unsupported host USB filter action '{action}'.")
                     };
                 }),
             virtualBox => ReadHostUsbDevices(
                 virtualBox,
                 item => { var resultCode = item.Host(out var pointer); return (resultCode, pointer); },
                 pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IHost>(pointer),
                 (VirtualBox.Interop.V7_1_8.IHost item, out IntPtr result) => item.USBDevices(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out IntPtr result) => item.Id(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out ushort result) => item.VendorId(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out ushort result) => item.ProductId(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out ushort result) => item.Revision(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out IntPtr result) => item.Manufacturer(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out IntPtr result) => item.Product(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out IntPtr result) => item.SerialNumber(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out IntPtr result) => item.Address(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out ushort result) => item.Port(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out IntPtr result) => item.PortPath(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out ushort result) => item.Version(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out VirtualBox.Interop.V7_1_8.USBConnectionSpeed result) => item.Speed(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out int result) => item.Remote(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out IntPtr result) => item.DeviceInfo(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out IntPtr result) => item.Backend(out result),
                 (VirtualBox.Interop.V7_1_8.IHostUSBDevice item, out VirtualBox.Interop.V7_1_8.USBDeviceState result) => item.State(out result)),
             virtualBox => ReadSystemProperties(virtualBox.SystemProperties, pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ISystemProperties>(pointer),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out uint result) => value.MinGuestRAM(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out uint result) => value.MaxGuestRAM(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out uint result) => value.MinGuestVRAM(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out uint result) => value.MaxGuestVRAM(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out long result) => value.InfoVDSize(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out long result) => value.FreeDiskSpaceWarning(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out uint result) => value.FreeDiskSpacePercentWarning(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out long result) => value.FreeDiskSpaceError(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out uint result) => value.FreeDiskSpacePercentError(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out uint result) => value.LogHistoryCount(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out uint result) => value.MinGuestCPUCount(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out uint result) => value.MaxGuestCPUCount(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out uint result) => value.MaxGuestMonitors(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.DefaultMachineFolder(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.DefaultHardDiskFormat(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.LoggingLevel(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.VRDEAuthLibrary(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.WebServiceAuthLibrary(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.DefaultVRDEExtPack(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.AutostartDatabasePath(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.DefaultAdditionsISO(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.DefaultFrontend(out result),
                (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.ProxyURL(out result),
                 (VirtualBox.Interop.V7_1_8.ISystemProperties value, out VirtualBox.Interop.V7_1_8.AudioDriverType result) => value.DefaultAudioDriver(out result),
                 (VirtualBox.Interop.V7_1_8.ISystemProperties value, out VirtualBox.Interop.V7_1_8.ProxyMode result) => value.ProxyMode(out result),
                 (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.DefaultCryptoExtPack(out result),
                 (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.LanguageId(out result),
                 (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.SupportedClipboardModes(out result),
                 (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.SupportedDnDModes(out result),
                 typeof(VirtualBox.Interop.V7_1_8.ClipboardMode), typeof(VirtualBox.Interop.V7_1_8.DnDMode),
                  (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.SupportedPlatformArchitectures(out result),
                  typeof(VirtualBox.Interop.V7_1_8.PlatformArchitecture),
                  (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.SupportedPointingHIDTypes(out result),
                  typeof(VirtualBox.Interop.V7_1_8.PointingHIDType),
                  (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.SupportedKeyboardHIDTypes(out result),
                  typeof(VirtualBox.Interop.V7_1_8.KeyboardHIDType),
                  (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.SupportedVFSTypes(out result),
                  typeof(VirtualBox.Interop.V7_1_8.VFSType),
                  (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.SupportedImportOptions(out result),
                  typeof(VirtualBox.Interop.V7_1_8.ImportOptions),
                  (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.SupportedExportOptions(out result),
                  typeof(VirtualBox.Interop.V7_1_8.ExportOptions),
                  (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.SupportedRecordingAudioCodecs(out result),
                  typeof(VirtualBox.Interop.V7_1_8.RecordingAudioCodec),
                  (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.SupportedRecordingVideoCodecs(out result),
                  typeof(VirtualBox.Interop.V7_1_8.RecordingVideoCodec),
                  (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.SupportedRecordingFeatures(out result),
                  typeof(VirtualBox.Interop.V7_1_8.RecordingFeature),
                  (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.SupportedGraphicsFeatures(out result),
                  typeof(VirtualBox.Interop.V7_1_8.GraphicsFeature),
                  null, null, null, null,
                  (VirtualBox.Interop.V7_1_8.ISystemProperties value, out IntPtr result) => value.SupportedNetworkAttachmentTypes(out result),
                  typeof(VirtualBox.Interop.V7_1_8.NetworkAttachmentType),
                  value => ReadPlatformProperties(value,
                      (VirtualBox.Interop.V7_1_8.ISystemProperties item, out IntPtr result) => item.Platform(out result),
                      pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_1_8.IPlatformProperties>(pointer),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out int result) => item.RawModeSupported(out result),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out int result) => item.ExclusiveHwVirt(out result),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out uint result) => item.SerialPortCount(out result),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out uint result) => item.ParallelPortCount(out result),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out uint result) => item.MaxBootPosition(out result),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out IntPtr result) => item.SupportedParavirtProviders(out result),
                      typeof(VirtualBox.Interop.V7_1_8.ParavirtProvider),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out IntPtr result) => item.SupportedFirmwareTypes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.FirmwareType),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out IntPtr result) => item.SupportedGfxControllerTypes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.GraphicsControllerType),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out IntPtr result) => item.SupportedNetAdpPromiscModePols(out result),
                      typeof(VirtualBox.Interop.V7_1_8.NetworkAdapterPromiscModePolicy),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out IntPtr result) => item.SupportedNetworkAdapterTypes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.NetworkAdapterType),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out IntPtr result) => item.SupportedUartTypes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.UartType),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out IntPtr result) => item.SupportedUSBControllerTypes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.USBControllerType),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out IntPtr result) => item.SupportedAudioControllerTypes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.AudioControllerType),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out IntPtr result) => item.SupportedBootDevices(out result),
                      typeof(VirtualBox.Interop.V7_1_8.DeviceType),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out IntPtr result) => item.SupportedStorageBuses(out result),
                      typeof(VirtualBox.Interop.V7_1_8.StorageBus),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out IntPtr result) => item.SupportedStorageControllerTypes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.StorageControllerType),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out IntPtr result) => item.SupportedChipsetTypes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.ChipsetType),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out IntPtr result) => item.SupportedIommuTypes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.IommuType),
                      (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out IntPtr result) => item.SupportedTpmTypes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.TpmType),
                      platform => ReadGuestOsTypes<VirtualBox.Interop.V7_1_8.IPlatformProperties, VirtualBox.Interop.V7_1_8.IGuestOSType>(
                          platform,
                          (VirtualBox.Interop.V7_1_8.IPlatformProperties item, out IntPtr result) => item.SupportedGuestOSTypes(out result),
                          guest => ReadGuestOsType(guest))),
                  null,
                  value => ReadAdditionalSystemProperties(value,
                      (VirtualBox.Interop.V7_1_8.ISystemProperties item, out IntPtr result) => item.ScreenShotFormats(out result),
                      typeof(VirtualBox.Interop.V7_1_8.BitmapFormat),
                      (VirtualBox.Interop.V7_1_8.ISystemProperties item, out IntPtr result) => item.SupportedRecordingVSModes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.RecordingVideoScalingMode),
                      (VirtualBox.Interop.V7_1_8.ISystemProperties item, out IntPtr result) => item.SupportedRecordingVRCModes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.RecordingRateControlMode),
                      (VirtualBox.Interop.V7_1_8.ISystemProperties item, out IntPtr result) => item.SupportedRecordingARCModes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.RecordingRateControlMode),
                      null, null,
                      (VirtualBox.Interop.V7_1_8.ISystemProperties item, out IntPtr result) => item.SupportedCloneOptions(out result),
                      typeof(VirtualBox.Interop.V7_1_8.CloneOptions),
                      (VirtualBox.Interop.V7_1_8.ISystemProperties item, out IntPtr result) => item.SupportedAutostopTypes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.AutostopType),
                      (VirtualBox.Interop.V7_1_8.ISystemProperties item, out IntPtr result) => item.SupportedVMProcPriorities(out result),
                      typeof(VirtualBox.Interop.V7_1_8.VMProcPriority),
                      (VirtualBox.Interop.V7_1_8.ISystemProperties item, out IntPtr result) => item.SupportedPortModes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.PortMode),
                      (VirtualBox.Interop.V7_1_8.ISystemProperties item, out IntPtr result) => item.SupportedAudioDriverTypes(out result),
                      typeof(VirtualBox.Interop.V7_1_8.AudioDriverType),
                      (VirtualBox.Interop.V7_1_8.ISystemProperties item, out IntPtr result) => item.MediumFormats(out result),
                      (VirtualBox.Interop.V7_1_8.IMediumFormat item) => ReadMediumFormat(item))),
            virtualBox => GetInterface(virtualBox.Host, "IVirtualBox.Host", pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IHost>(pointer)),
            virtualBox => GetInterface(virtualBox.SystemProperties, "IVirtualBox.SystemProperties", pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ISystemProperties>(pointer)),
            CreateMachineV71,
            CreateMachineObjectV71,
            OpenMachineObjectV71,
            RegisterMachineObjectV71);

    private static IVirtualBoxRuntimeAdapter CreateV72(VirtualBoxComSession session) =>
        new VirtualBoxRuntimeAdapter<VirtualBox.Interop.V7_2_24.IVirtualBox, VirtualBox.Interop.V7_2_24.IMachine>(
            session,
            virtualBox => ReadBstr(virtualBox.Version, "IVirtualBox.Version"),
            virtualBox => ReadBstr(virtualBox.HomeFolder, "IVirtualBox.HomeFolder"),
            virtualBox =>
            {
                HResult.ThrowIfFailed(virtualBox.Machines(out var pointer), "IVirtualBox.Machines");
                using var array = ComSafeArrayHandle.FromOwned(pointer);
                return ComSafeArrayMarshaller.ReadInterfaceArray<VirtualBox.Interop.V7_2_24.IMachine>(array);
            },
            (virtualBox, key) =>
            {
                using var name = BStrHandle.Allocate(key);
                HResult.ThrowIfFailed(virtualBox.FindMachine(name.DangerousGetHandle(), out var pointer), "IVirtualBox.FindMachine");
                return ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IMachine>(pointer);
            },
            virtualBox => ReadHost(virtualBox.Host, pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IHost>(pointer),
                (VirtualBox.Interop.V7_2_24.IHost value, out uint result) => value.ProcessorCount(out result),
                (VirtualBox.Interop.V7_2_24.IHost value, out uint result) => value.ProcessorOnlineCount(out result),
                (VirtualBox.Interop.V7_2_24.IHost value, out uint result) => value.ProcessorCoreCount(out result),
                (VirtualBox.Interop.V7_2_24.IHost value, out uint result) => value.ProcessorOnlineCoreCount(out result),
                (VirtualBox.Interop.V7_2_24.IHost value, out uint result) => value.MemorySize(out result),
                (VirtualBox.Interop.V7_2_24.IHost value, out uint result) => value.MemoryAvailable(out result),
                (VirtualBox.Interop.V7_2_24.IHost value, out IntPtr result) => value.OperatingSystem(out result),
                (VirtualBox.Interop.V7_2_24.IHost value, out IntPtr result) => value.OSVersion(out result),
                (VirtualBox.Interop.V7_2_24.IHost value, out long result) => value.UTCTime(out result),
                hostDrives: (VirtualBox.Interop.V7_2_24.IHost value, out IntPtr result) => value.HostDrives(out result),
                hostDriveSnapshot: rawDrive => ReadHostPhysicalDrive((VirtualBox.Interop.V7_2_24.IHostDrive)rawDrive),
                audioDevices: (VirtualBox.Interop.V7_2_24.IHost value, out IntPtr result) => value.AudioDevices(out result),
                audioDeviceSnapshot: rawDevice => ReadHostAudioDevice((VirtualBox.Interop.V7_2_24.IHostAudioDevice)rawDevice),
                videoInputDevices: (VirtualBox.Interop.V7_2_24.IHost value, out IntPtr result) => value.VideoInputDevices(out result),
                videoInputDeviceSnapshot: rawDevice => ReadHostVideoInputDevice((VirtualBox.Interop.V7_2_24.IHostVideoInputDevice)rawDevice),
                dvdDrives: (VirtualBox.Interop.V7_2_24.IHost value, out IntPtr result) => value.DVDDrives(out result),
                floppyDrives: (VirtualBox.Interop.V7_2_24.IHost value, out IntPtr result) => value.FloppyDrives(out result),
                nameServers: (VirtualBox.Interop.V7_2_24.IHost value, out IntPtr result) => value.NameServers(out result),
                domainName: (VirtualBox.Interop.V7_2_24.IHost value, out IntPtr result) => value.DomainName(out result),
                searchStrings: (VirtualBox.Interop.V7_2_24.IHost value, out IntPtr result) => value.SearchStrings(out result)),
            virtualBox => ReadHostNetworkInterfaces(
                virtualBox,
                item => { var resultCode = item.Host(out var pointer); return (resultCode, pointer); },
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IHost>(pointer),
                (VirtualBox.Interop.V7_2_24.IHost item, out IntPtr result) => item.NetworkInterfaces(out result),
                (VirtualBox.Interop.V7_2_24.IHostNetworkInterface item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_2_24.IHostNetworkInterface item, out IntPtr result) => item.ShortName(out result),
                (VirtualBox.Interop.V7_2_24.IHostNetworkInterface item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V7_2_24.IHostNetworkInterface item, out IntPtr result) => item.NetworkName(out result),
                (VirtualBox.Interop.V7_2_24.IHostNetworkInterface item, out int result) => item.DHCPEnabled(out result),
                (VirtualBox.Interop.V7_2_24.IHostNetworkInterface item, out IntPtr result) => item.IPAddress(out result),
                (VirtualBox.Interop.V7_2_24.IHostNetworkInterface item, out IntPtr result) => item.NetworkMask(out result),
                (VirtualBox.Interop.V7_2_24.IHostNetworkInterface item, out int result) => item.IPV6Supported(out result),
                (VirtualBox.Interop.V7_2_24.IHostNetworkInterface item, out IntPtr result) => item.IPV6Address(out result),
                (VirtualBox.Interop.V7_2_24.IHostNetworkInterface item, out uint result) => item.IPV6NetworkMaskPrefixLength(out result),
                (VirtualBox.Interop.V7_2_24.IHostNetworkInterface item, out IntPtr result) => item.HardwareAddress(out result),
                (VirtualBox.Interop.V7_2_24.IHostNetworkInterface item, out VirtualBox.Interop.V7_2_24.HostNetworkInterfaceMediumType result) => item.MediumType(out result),
                (VirtualBox.Interop.V7_2_24.IHostNetworkInterface item, out VirtualBox.Interop.V7_2_24.HostNetworkInterfaceStatus result) => item.Status(out result),
                (VirtualBox.Interop.V7_2_24.IHostNetworkInterface item, out VirtualBox.Interop.V7_2_24.HostNetworkInterfaceType result) => item.InterfaceType(out result),
                (VirtualBox.Interop.V7_2_24.IHostNetworkInterface item, out int result) => item.Wireless(out result)),
            virtualBox => ReadDhcpServers(
                virtualBox,
                (VirtualBox.Interop.V7_2_24.IVirtualBox item, out IntPtr result) => item.DHCPServers(out result),
                (VirtualBox.Interop.V7_2_24.IDHCPServer item, out IntPtr result) => item.NetworkName(out result),
                (VirtualBox.Interop.V7_2_24.IDHCPServer item, out int result) => item.Enabled(out result),
                (VirtualBox.Interop.V7_2_24.IDHCPServer item, out IntPtr result) => item.IPAddress(out result),
                (VirtualBox.Interop.V7_2_24.IDHCPServer item, out IntPtr result) => item.NetworkMask(out result),
                (VirtualBox.Interop.V7_2_24.IDHCPServer item, out IntPtr result) => item.LowerIP(out result),
                (VirtualBox.Interop.V7_2_24.IDHCPServer item, out IntPtr result) => item.UpperIP(out result)),
            virtualBox => ReadHostUsbDeviceFilters(
                 virtualBox,
                 item => { var resultCode = item.Host(out var pointer); return (resultCode, pointer); },
                 pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IHost>(pointer),
                 (VirtualBox.Interop.V7_2_24.IHost item, out IntPtr result) => item.USBDeviceFilters(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDeviceFilter item, out IntPtr result) => item.Name(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDeviceFilter item, out int result) => item.Active(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDeviceFilter item, out IntPtr result) => item.VendorId(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDeviceFilter item, out IntPtr result) => item.ProductId(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDeviceFilter item, out IntPtr result) => item.Revision(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDeviceFilter item, out IntPtr result) => item.Manufacturer(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDeviceFilter item, out IntPtr result) => item.Product(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDeviceFilter item, out IntPtr result) => item.SerialNumber(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDeviceFilter item, out IntPtr result) => item.Port(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDeviceFilter item, out IntPtr result) => item.Remote(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDeviceFilter item, out uint result) => item.MaskedInterfaces(out result),
                 item =>
                 {
                     var resultCode = item.Action(out var action);
                     HResult.ThrowIfFailed(resultCode, "IHostUSBDeviceFilter.Action");
                     return action.ToString() switch
                     {
                         "Ignore" => VirtualBoxUsbDeviceFilterAction.Ignore,
                         "Hold" => VirtualBoxUsbDeviceFilterAction.Hold,
                         _ => throw new NotSupportedException($"Unsupported host USB filter action '{action}'.")
                     };
                 }),
             virtualBox => ReadHostUsbDevices(
                 virtualBox,
                 item => { var resultCode = item.Host(out var pointer); return (resultCode, pointer); },
                 pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IHost>(pointer),
                 (VirtualBox.Interop.V7_2_24.IHost item, out IntPtr result) => item.USBDevices(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out IntPtr result) => item.Id(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out ushort result) => item.VendorId(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out ushort result) => item.ProductId(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out ushort result) => item.Revision(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out IntPtr result) => item.Manufacturer(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out IntPtr result) => item.Product(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out IntPtr result) => item.SerialNumber(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out IntPtr result) => item.Address(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out ushort result) => item.Port(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out IntPtr result) => item.PortPath(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out ushort result) => item.Version(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out VirtualBox.Interop.V7_2_24.USBConnectionSpeed result) => item.Speed(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out int result) => item.Remote(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out IntPtr result) => item.DeviceInfo(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out IntPtr result) => item.Backend(out result),
                 (VirtualBox.Interop.V7_2_24.IHostUSBDevice item, out VirtualBox.Interop.V7_2_24.USBDeviceState result) => item.State(out result)),
             virtualBox => ReadSystemProperties(virtualBox.SystemProperties, pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ISystemProperties>(pointer),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out uint result) => value.MinGuestRAM(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out uint result) => value.MaxGuestRAM(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out uint result) => value.MinGuestVRAM(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out uint result) => value.MaxGuestVRAM(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out long result) => value.InfoVDSize(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out long result) => value.FreeDiskSpaceWarning(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out uint result) => value.FreeDiskSpacePercentWarning(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out long result) => value.FreeDiskSpaceError(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out uint result) => value.FreeDiskSpacePercentError(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out uint result) => value.LogHistoryCount(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out uint result) => value.MinGuestCPUCount(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out uint result) => value.MaxGuestCPUCount(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out uint result) => value.MaxGuestMonitors(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.DefaultMachineFolder(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.DefaultHardDiskFormat(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.LoggingLevel(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.VRDEAuthLibrary(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.WebServiceAuthLibrary(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.DefaultVRDEExtPack(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.AutostartDatabasePath(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.DefaultAdditionsISO(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.DefaultFrontend(out result),
                (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.ProxyURL(out result),
                 (VirtualBox.Interop.V7_2_24.ISystemProperties value, out VirtualBox.Interop.V7_2_24.AudioDriverType result) => value.DefaultAudioDriver(out result),
                 (VirtualBox.Interop.V7_2_24.ISystemProperties value, out VirtualBox.Interop.V7_2_24.ProxyMode result) => value.ProxyMode(out result),
                 (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.DefaultCryptoExtPack(out result),
                 (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.LanguageId(out result),
                 (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.SupportedClipboardModes(out result),
                 (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.SupportedDnDModes(out result),
                 typeof(VirtualBox.Interop.V7_2_24.ClipboardMode), typeof(VirtualBox.Interop.V7_2_24.DnDMode),
                  (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.SupportedPlatformArchitectures(out result),
                  typeof(VirtualBox.Interop.V7_2_24.PlatformArchitecture),
                  (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.SupportedPointingHIDTypes(out result),
                  typeof(VirtualBox.Interop.V7_2_24.PointingHIDType),
                  (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.SupportedKeyboardHIDTypes(out result),
                  typeof(VirtualBox.Interop.V7_2_24.KeyboardHIDType),
                  (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.SupportedVFSTypes(out result),
                  typeof(VirtualBox.Interop.V7_2_24.VFSType),
                  (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.SupportedImportOptions(out result),
                  typeof(VirtualBox.Interop.V7_2_24.ImportOptions),
                  (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.SupportedExportOptions(out result),
                  typeof(VirtualBox.Interop.V7_2_24.ExportOptions),
                  (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.SupportedRecordingAudioCodecs(out result),
                  typeof(VirtualBox.Interop.V7_2_24.RecordingAudioCodec),
                  (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.SupportedRecordingVideoCodecs(out result),
                  typeof(VirtualBox.Interop.V7_2_24.RecordingVideoCodec),
                  (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.SupportedRecordingFeatures(out result),
                  typeof(VirtualBox.Interop.V7_2_24.RecordingFeature),
                  (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.SupportedGraphicsFeatures(out result),
                  typeof(VirtualBox.Interop.V7_2_24.GraphicsFeature),
                  null, null, null, null,
                  (VirtualBox.Interop.V7_2_24.ISystemProperties value, out IntPtr result) => value.SupportedNetworkAttachmentTypes(out result),
                  typeof(VirtualBox.Interop.V7_2_24.NetworkAttachmentType),
                  value => ReadPlatformProperties(value,
                      (VirtualBox.Interop.V7_2_24.ISystemProperties item, out IntPtr result) => item.Platform(out result),
                      pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_2_24.IPlatformProperties>(pointer),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out int result) => item.RawModeSupported(out result),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out int result) => item.ExclusiveHwVirt(out result),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out uint result) => item.SerialPortCount(out result),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out uint result) => item.ParallelPortCount(out result),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out uint result) => item.MaxBootPosition(out result),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out IntPtr result) => item.SupportedParavirtProviders(out result),
                      typeof(VirtualBox.Interop.V7_2_24.ParavirtProvider),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out IntPtr result) => item.SupportedFirmwareTypes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.FirmwareType),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out IntPtr result) => item.SupportedGfxControllerTypes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.GraphicsControllerType),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out IntPtr result) => item.SupportedNetAdpPromiscModePols(out result),
                      typeof(VirtualBox.Interop.V7_2_24.NetworkAdapterPromiscModePolicy),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out IntPtr result) => item.SupportedNetworkAdapterTypes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.NetworkAdapterType),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out IntPtr result) => item.SupportedUartTypes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.UartType),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out IntPtr result) => item.SupportedUSBControllerTypes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.USBControllerType),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out IntPtr result) => item.SupportedAudioControllerTypes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.AudioControllerType),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out IntPtr result) => item.SupportedBootDevices(out result),
                      typeof(VirtualBox.Interop.V7_2_24.DeviceType),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out IntPtr result) => item.SupportedStorageBuses(out result),
                      typeof(VirtualBox.Interop.V7_2_24.StorageBus),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out IntPtr result) => item.SupportedStorageControllerTypes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.StorageControllerType),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out IntPtr result) => item.SupportedChipsetTypes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.ChipsetType),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out IntPtr result) => item.SupportedIommuTypes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.IommuType),
                      (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out IntPtr result) => item.SupportedTpmTypes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.TpmType),
                      platform => ReadGuestOsTypes<VirtualBox.Interop.V7_2_24.IPlatformProperties, VirtualBox.Interop.V7_2_24.IGuestOSType>(
                          platform,
                          (VirtualBox.Interop.V7_2_24.IPlatformProperties item, out IntPtr result) => item.SupportedGuestOSTypes(out result),
                          guest => ReadGuestOsType(guest))),
                  null,
                  value => ReadAdditionalSystemProperties(value,
                      (VirtualBox.Interop.V7_2_24.ISystemProperties item, out IntPtr result) => item.ScreenShotFormats(out result),
                      typeof(VirtualBox.Interop.V7_2_24.BitmapFormat),
                      (VirtualBox.Interop.V7_2_24.ISystemProperties item, out IntPtr result) => item.SupportedRecordingVSModes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.RecordingVideoScalingMode),
                      (VirtualBox.Interop.V7_2_24.ISystemProperties item, out IntPtr result) => item.SupportedRecordingVRCModes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.RecordingRateControlMode),
                      (VirtualBox.Interop.V7_2_24.ISystemProperties item, out IntPtr result) => item.SupportedRecordingARCModes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.RecordingRateControlMode),
                      null, null,
                      (VirtualBox.Interop.V7_2_24.ISystemProperties item, out IntPtr result) => item.SupportedCloneOptions(out result),
                      typeof(VirtualBox.Interop.V7_2_24.CloneOptions),
                      (VirtualBox.Interop.V7_2_24.ISystemProperties item, out IntPtr result) => item.SupportedAutostopTypes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.AutostopType),
                      (VirtualBox.Interop.V7_2_24.ISystemProperties item, out IntPtr result) => item.SupportedVMProcPriorities(out result),
                      typeof(VirtualBox.Interop.V7_2_24.VMProcPriority),
                      (VirtualBox.Interop.V7_2_24.ISystemProperties item, out IntPtr result) => item.SupportedPortModes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.PortMode),
                      (VirtualBox.Interop.V7_2_24.ISystemProperties item, out IntPtr result) => item.SupportedAudioDriverTypes(out result),
                      typeof(VirtualBox.Interop.V7_2_24.AudioDriverType),
                      (VirtualBox.Interop.V7_2_24.ISystemProperties item, out IntPtr result) => item.MediumFormats(out result),
                      (VirtualBox.Interop.V7_2_24.IMediumFormat item) => ReadMediumFormat(item))),
            virtualBox => GetInterface(virtualBox.Host, "IVirtualBox.Host", pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IHost>(pointer)),
            virtualBox => GetInterface(virtualBox.SystemProperties, "IVirtualBox.SystemProperties", pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ISystemProperties>(pointer)),
            CreateMachineV72,
            CreateMachineObjectV72,
            OpenMachineObjectV72,
            RegisterMachineObjectV72);

    private static TMachine CompleteMachineCreation<TMachine>(int result, IntPtr machinePointer, string operation)
        where TMachine : class
    {
        if (result < 0)
        {
            if (machinePointer != IntPtr.Zero) Marshal.Release(machinePointer);
            HResult.ThrowIfFailed(result, operation);
        }
        return ComObjectMarshaller.FromIUnknown<TMachine>(machinePointer);
    }

    private static VirtualBox.Interop.V6_1_4.IMachine OpenMachineObjectV61(
        VirtualBox.Interop.V6_1_4.IVirtualBox virtualBox, string settingsFile, SecureString? password)
    {
        if (password is not null)
            throw new NotSupportedException("VirtualBox 6.1 does not expose password-protected OpenMachine.");
        using var settingsFileHandle = BStrHandle.Allocate(settingsFile);
        var result = virtualBox.OpenMachine(settingsFileHandle.DangerousGetHandle(), out var pointer);
        return CompleteMachineCreation<VirtualBox.Interop.V6_1_4.IMachine>(result, pointer, "IVirtualBox.OpenMachine (6.1)");
    }

    private static VirtualBox.Interop.V7_0_6.IMachine OpenMachineObjectV70(
        VirtualBox.Interop.V7_0_6.IVirtualBox virtualBox, string settingsFile, SecureString? password)
    {
        using var settingsFileHandle = BStrHandle.Allocate(settingsFile);
        using var passwordHandle = SecureBStrHandle.Allocate(password);
        var result = virtualBox.OpenMachine(settingsFileHandle.DangerousGetHandle(), passwordHandle.DangerousGetHandle(), out var pointer);
        return CompleteMachineCreation<VirtualBox.Interop.V7_0_6.IMachine>(result, pointer, "IVirtualBox.OpenMachine (7.0)");
    }

    private static VirtualBox.Interop.V7_1_8.IMachine OpenMachineObjectV71(
        VirtualBox.Interop.V7_1_8.IVirtualBox virtualBox, string settingsFile, SecureString? password)
    {
        using var settingsFileHandle = BStrHandle.Allocate(settingsFile);
        using var passwordHandle = SecureBStrHandle.Allocate(password);
        var result = virtualBox.OpenMachine(settingsFileHandle.DangerousGetHandle(), passwordHandle.DangerousGetHandle(), out var pointer);
        return CompleteMachineCreation<VirtualBox.Interop.V7_1_8.IMachine>(result, pointer, "IVirtualBox.OpenMachine (7.1)");
    }

    private static VirtualBox.Interop.V7_2_24.IMachine OpenMachineObjectV72(
        VirtualBox.Interop.V7_2_24.IVirtualBox virtualBox, string settingsFile, SecureString? password)
    {
        using var settingsFileHandle = BStrHandle.Allocate(settingsFile);
        using var passwordHandle = SecureBStrHandle.Allocate(password);
        var result = virtualBox.OpenMachine(settingsFileHandle.DangerousGetHandle(), passwordHandle.DangerousGetHandle(), out var pointer);
        return CompleteMachineCreation<VirtualBox.Interop.V7_2_24.IMachine>(result, pointer, "IVirtualBox.OpenMachine (7.2)");
    }

    private static VirtualBox.Interop.V6_1_4.IMachine CreateMachineObjectV61(VirtualBox.Interop.V6_1_4.IVirtualBox virtualBox, VirtualBoxMachineCreateOptions options)
    {
        if (options.PlatformArchitecture != VirtualBoxPlatformArchitecture.Host) throw new NotSupportedException("VirtualBox 6.1 does not expose the CreateMachine platform-architecture parameter.");
        if (options.IsEncrypted) throw new NotSupportedException("VirtualBox 6.1 does not expose encrypted machine creation.");
        using var settingsFile = BStrHandle.Allocate(options.SettingsFile ?? string.Empty);
        using var name = BStrHandle.Allocate(options.Name);
        using var groups = ComSafeArrayMarshaller.CreateBstrArray(options.Groups);
        using var osTypeId = BStrHandle.Allocate(options.OSTypeId);
        using var flags = BStrHandle.Allocate(options.Flags);
        var result = virtualBox.CreateMachine(settingsFile.DangerousGetHandle(), name.DangerousGetHandle(), groups.DangerousGetHandle(), osTypeId.DangerousGetHandle(), flags.DangerousGetHandle(), out var pointer);
        return CompleteMachineCreation<VirtualBox.Interop.V6_1_4.IMachine>(result, pointer, "IVirtualBox.CreateMachine (6.1)");
    }

    private static void RegisterMachineObjectV61(VirtualBox.Interop.V6_1_4.IVirtualBox virtualBox, object machine)
    {
        if (machine is not VirtualBox.Interop.V6_1_4.IMachine typed) throw new ArgumentException("The machine was not created by a VirtualBox 6.1 connection.", nameof(machine));
        var pointer = ComObjectMarshaller.GetInterfacePointer<VirtualBox.Interop.V6_1_4.IMachine>(typed);
        try { HResult.ThrowIfFailed(virtualBox.RegisterMachine(pointer), "IVirtualBox.RegisterMachine (6.1)"); }
        finally { Marshal.Release(pointer); }
    }

    private static VirtualBox.Interop.V7_0_6.IMachine CreateMachineObjectV70(VirtualBox.Interop.V7_0_6.IVirtualBox virtualBox, VirtualBoxMachineCreateOptions options)
    {
        if (options.PlatformArchitecture != VirtualBoxPlatformArchitecture.Host) throw new NotSupportedException("VirtualBox 7.0 does not expose the CreateMachine platform-architecture parameter.");
        using var settingsFile = BStrHandle.Allocate(options.SettingsFile ?? string.Empty);
        using var name = BStrHandle.Allocate(options.Name);
        using var groups = ComSafeArrayMarshaller.CreateBstrArray(options.Groups);
        using var osTypeId = BStrHandle.Allocate(options.OSTypeId);
        using var flags = BStrHandle.Allocate(options.Flags);
        using var cipher = BStrHandle.Allocate(options.EncryptionCipher);
        using var passwordId = BStrHandle.Allocate(options.EncryptionPasswordId);
        using var password = SecureBStrHandle.Allocate(options.EncryptionPassword);
        var result = virtualBox.CreateMachine(settingsFile.DangerousGetHandle(), name.DangerousGetHandle(), groups.DangerousGetHandle(), osTypeId.DangerousGetHandle(), flags.DangerousGetHandle(), cipher.DangerousGetHandle(), passwordId.DangerousGetHandle(), password.DangerousGetHandle(), out var pointer);
        return CompleteMachineCreation<VirtualBox.Interop.V7_0_6.IMachine>(result, pointer, "IVirtualBox.CreateMachine (7.0)");
    }

    private static void RegisterMachineObjectV70(VirtualBox.Interop.V7_0_6.IVirtualBox virtualBox, object machine)
    {
        if (machine is not VirtualBox.Interop.V7_0_6.IMachine typed) throw new ArgumentException("The machine was not created by a VirtualBox 7.0 connection.", nameof(machine));
        var pointer = ComObjectMarshaller.GetInterfacePointer<VirtualBox.Interop.V7_0_6.IMachine>(typed);
        try { HResult.ThrowIfFailed(virtualBox.RegisterMachine(pointer), "IVirtualBox.RegisterMachine (7.0)"); }
        finally { Marshal.Release(pointer); }
    }

    private static VirtualBox.Interop.V7_1_8.PlatformArchitecture GetHostPlatformArchitectureV71(VirtualBox.Interop.V7_1_8.IVirtualBox virtualBox)
    {
        var result = virtualBox.Host(out var pointer);
        if (result < 0)
        {
            if (pointer != IntPtr.Zero) Marshal.Release(pointer);
            HResult.ThrowIfFailed(result, "IVirtualBox.Host (7.1)");
        }
        var host = ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IHost>(pointer);
        try
        {
            HResult.ThrowIfFailed(host.Architecture(out var architecture), "IHost.Architecture (7.1)");
            if (architecture == VirtualBox.Interop.V7_1_8.PlatformArchitecture.None)
                throw new NotSupportedException("VirtualBox 7.1 did not report a usable host platform architecture.");
            return architecture;
        }
        finally { ComObjectMarshaller.Release(host); }
    }

    private static VirtualBox.Interop.V7_2_24.PlatformArchitecture GetHostPlatformArchitectureV72(VirtualBox.Interop.V7_2_24.IVirtualBox virtualBox)
    {
        var result = virtualBox.Host(out var pointer);
        if (result < 0)
        {
            if (pointer != IntPtr.Zero) Marshal.Release(pointer);
            HResult.ThrowIfFailed(result, "IVirtualBox.Host (7.2)");
        }
        var host = ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IHost>(pointer);
        try
        {
            HResult.ThrowIfFailed(host.Architecture(out var architecture), "IHost.Architecture (7.2)");
            if (architecture == VirtualBox.Interop.V7_2_24.PlatformArchitecture.None)
                throw new NotSupportedException("VirtualBox 7.2 did not report a usable host platform architecture.");
            return architecture;
        }
        finally { ComObjectMarshaller.Release(host); }
    }

    private static VirtualBox.Interop.V7_1_8.IMachine CreateMachineObjectV71(VirtualBox.Interop.V7_1_8.IVirtualBox virtualBox, VirtualBoxMachineCreateOptions options)
    {
        using var settingsFile = BStrHandle.Allocate(options.SettingsFile ?? string.Empty);
        using var name = BStrHandle.Allocate(options.Name);
        using var groups = ComSafeArrayMarshaller.CreateBstrArray(options.Groups);
        using var osTypeId = BStrHandle.Allocate(options.OSTypeId);
        using var flags = BStrHandle.Allocate(options.Flags);
        using var cipher = BStrHandle.Allocate(options.EncryptionCipher);
        using var passwordId = BStrHandle.Allocate(options.EncryptionPasswordId);
        using var password = SecureBStrHandle.Allocate(options.EncryptionPassword);
        var platform = options.PlatformArchitecture == VirtualBoxPlatformArchitecture.Host
            ? GetHostPlatformArchitectureV71(virtualBox)
            : (VirtualBox.Interop.V7_1_8.PlatformArchitecture)(int)options.PlatformArchitecture;
        var result = virtualBox.CreateMachine(settingsFile.DangerousGetHandle(), name.DangerousGetHandle(), platform, groups.DangerousGetHandle(), osTypeId.DangerousGetHandle(), flags.DangerousGetHandle(), cipher.DangerousGetHandle(), passwordId.DangerousGetHandle(), password.DangerousGetHandle(), out var pointer);
        return CompleteMachineCreation<VirtualBox.Interop.V7_1_8.IMachine>(result, pointer, "IVirtualBox.CreateMachine (7.1)");
    }

    private static void RegisterMachineObjectV71(VirtualBox.Interop.V7_1_8.IVirtualBox virtualBox, object machine)
    {
        if (machine is not VirtualBox.Interop.V7_1_8.IMachine typed) throw new ArgumentException("The machine was not created by a VirtualBox 7.1 connection.", nameof(machine));
        var pointer = ComObjectMarshaller.GetInterfacePointer<VirtualBox.Interop.V7_1_8.IMachine>(typed);
        try { HResult.ThrowIfFailed(virtualBox.RegisterMachine(pointer), "IVirtualBox.RegisterMachine (7.1)"); }
        finally { Marshal.Release(pointer); }
    }

    private static VirtualBox.Interop.V7_2_24.IMachine CreateMachineObjectV72(VirtualBox.Interop.V7_2_24.IVirtualBox virtualBox, VirtualBoxMachineCreateOptions options)
    {
        using var settingsFile = BStrHandle.Allocate(options.SettingsFile ?? string.Empty);
        using var name = BStrHandle.Allocate(options.Name);
        using var groups = ComSafeArrayMarshaller.CreateBstrArray(options.Groups);
        using var osTypeId = BStrHandle.Allocate(options.OSTypeId);
        using var flags = BStrHandle.Allocate(options.Flags);
        using var cipher = BStrHandle.Allocate(options.EncryptionCipher);
        using var passwordId = BStrHandle.Allocate(options.EncryptionPasswordId);
        using var password = SecureBStrHandle.Allocate(options.EncryptionPassword);
        var platform = options.PlatformArchitecture == VirtualBoxPlatformArchitecture.Host
            ? GetHostPlatformArchitectureV72(virtualBox)
            : (VirtualBox.Interop.V7_2_24.PlatformArchitecture)(int)options.PlatformArchitecture;
        var result = virtualBox.CreateMachine(settingsFile.DangerousGetHandle(), name.DangerousGetHandle(), platform, groups.DangerousGetHandle(), osTypeId.DangerousGetHandle(), flags.DangerousGetHandle(), cipher.DangerousGetHandle(), passwordId.DangerousGetHandle(), password.DangerousGetHandle(), out var pointer);
        return CompleteMachineCreation<VirtualBox.Interop.V7_2_24.IMachine>(result, pointer, "IVirtualBox.CreateMachine (7.2)");
    }

    private static void RegisterMachineObjectV72(VirtualBox.Interop.V7_2_24.IVirtualBox virtualBox, object machine)
    {
        if (machine is not VirtualBox.Interop.V7_2_24.IMachine typed) throw new ArgumentException("The machine was not created by a VirtualBox 7.2 connection.", nameof(machine));
        var pointer = ComObjectMarshaller.GetInterfacePointer<VirtualBox.Interop.V7_2_24.IMachine>(typed);
        try { HResult.ThrowIfFailed(virtualBox.RegisterMachine(pointer), "IVirtualBox.RegisterMachine (7.2)"); }
        finally { Marshal.Release(pointer); }
    }

    private static IVirtualBoxMachineAdapter CreateMachineV61(VirtualBox.Interop.V6_1_4.IMachine machine)
    {
        Func<ISession> createSession = CreateSessionV61;
        return new VirtualBoxMachineRuntimeAdapter<VirtualBox.Interop.V6_1_4.IMachine>(
            machine,
            value => ReadBstr(value.Name, "IMachine.Name"),
            value => ReadBstr(value.Id, "IMachine.Id"),
            value => ReadBstr(value.Description, "IMachine.Description"),
            value => ReadBstr(value.OSTypeId, "IMachine.OSTypeId"),
            value => { HResult.ThrowIfFailed(value.State(out var state), "IMachine.State"); return MapState(state); },
            value => { HResult.ThrowIfFailed(value.CPUCount(out var count), "IMachine.CPUCount"); return count; },
            value => { HResult.ThrowIfFailed(value.MemorySize(out var size), "IMachine.MemorySize"); return size; },
            value => ReadBstr(value.SettingsFilePath, "IMachine.SettingsFilePath"),
            value => ReadBstr(value.SnapshotFolder, "IMachine.SnapshotFolder"),
            value => { HResult.ThrowIfFailed(value.CPUExecutionCap(out var cap), "IMachine.CPUExecutionCap"); return cap; },
            value => new VirtualBoxMachineConfiguration(
                ReadBstr(value.HardwareVersion, "IMachine.HardwareVersion"),
                ReadBstr(value.HardwareUUID, "IMachine.HardwareUUID"),
                ReadUInt(value, (VirtualBox.Interop.V6_1_4.IMachine item, out uint result) => item.MemoryBalloonSize(out result), "IMachine.MemoryBalloonSize"),
                ReadBoolean(value, (VirtualBox.Interop.V6_1_4.IMachine item, out int result) => item.CPUHotPlugEnabled(out result), "IMachine.CPUHotPlugEnabled"),
                ReadBoolean(value, (VirtualBox.Interop.V6_1_4.IMachine item, out int result) => item.PageFusionEnabled(out result), "IMachine.PageFusionEnabled"),
                ReadUInt(value, (VirtualBox.Interop.V6_1_4.IMachine item, out uint result) => item.CPUIDPortabilityLevel(out result), "IMachine.CPUIDPortabilityLevel"),
                ReadUInt(value, (VirtualBox.Interop.V6_1_4.IMachine item, out uint result) => item.SnapshotCount(out result), "IMachine.SnapshotCount"),
                ReadLong(value, (VirtualBox.Interop.V6_1_4.IMachine item, out long result) => item.LastStateChange(out result), "IMachine.LastStateChange"),
                ReadBstr(value.StateFilePath, "IMachine.StateFilePath"),
                ReadBstr(value.LogFolder, "IMachine.LogFolder")),
            (value, key) =>
            {
                using var keyHandle = BStrHandle.Allocate(key);
                var resultCode = value.GetExtraData(keyHandle.DangerousGetHandle(), out var result);
                using var resultHandle = BStrHandle.FromOwned(result);
                HResult.ThrowIfFailed(resultCode, "IMachine.GetExtraData");
                return resultHandle.ToManagedString();
            },
            value =>
            {
                var resultCode = value.GetExtraDataKeys(out var pointer);
                using var array = ComSafeArrayHandle.FromOwned(pointer);
                HResult.ThrowIfFailed(resultCode, "IMachine.GetExtraDataKeys");
                return ComSafeArrayMarshaller.ReadBstrArray(array);
            },
            value =>
            {
                var resultCode = value.Groups(out var pointer);
                using var array = ComSafeArrayHandle.FromOwned(pointer);
                HResult.ThrowIfFailed(resultCode, "IMachine.Groups");
                return ComSafeArrayMarshaller.ReadBstrArray(array);
            },
            value => ReadStorageControllers(
                value,
                (VirtualBox.Interop.V6_1_4.IMachine item, out IntPtr result) => item.StorageControllers(out result),
                (VirtualBox.Interop.V6_1_4.IStorageController item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V6_1_4.IStorageController item, out VirtualBox.Interop.V6_1_4.StorageBus result) => item.Bus(out result),
                (VirtualBox.Interop.V6_1_4.IStorageController item, out VirtualBox.Interop.V6_1_4.StorageControllerType result) => item.ControllerType(out result),
                (VirtualBox.Interop.V6_1_4.IStorageController item, out uint result) => item.PortCount(out result),
                (VirtualBox.Interop.V6_1_4.IStorageController item, out uint result) => item.MaxPortCount(out result),
                (VirtualBox.Interop.V6_1_4.IStorageController item, out uint result) => item.Instance(out result),
                (VirtualBox.Interop.V6_1_4.IStorageController item, out int result) => item.UseHostIOCache(out result),
                (VirtualBox.Interop.V6_1_4.IStorageController item, out int result) => item.Bootable(out result)),
            value => ReadMediumAttachments(
                value,
                (VirtualBox.Interop.V6_1_4.IMachine item, out IntPtr result) => item.MediumAttachments(out result),
                (VirtualBox.Interop.V6_1_4.IMediumAttachment item, out IntPtr result) => item.Controller(out result),
                (VirtualBox.Interop.V6_1_4.IMediumAttachment item, out int result) => item.Port(out result),
                (VirtualBox.Interop.V6_1_4.IMediumAttachment item, out int result) => item.Device(out result),
                (VirtualBox.Interop.V6_1_4.IMediumAttachment item, out VirtualBox.Interop.V6_1_4.DeviceType result) => item.Type(out result),
                (VirtualBox.Interop.V6_1_4.IMediumAttachment item, out int result) => item.Passthrough(out result),
                (VirtualBox.Interop.V6_1_4.IMediumAttachment item, out IntPtr result) => item.Medium(out result),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IMedium>(pointer),
                (VirtualBox.Interop.V6_1_4.IMedium item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V6_1_4.IMedium item, out IntPtr result) => item.Location(out result),
                (VirtualBox.Interop.V6_1_4.IMedium item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V6_1_4.IMedium item, out IntPtr result) => item.Format(out result),
                (VirtualBox.Interop.V6_1_4.IMedium item, out VirtualBox.Interop.V6_1_4.MediumState result) => item.State(out result),
                (VirtualBox.Interop.V6_1_4.IMedium item, out VirtualBox.Interop.V6_1_4.MediumType result) => item.Type(out result)),
            value => MachineRuntimeOperations.SaveSettings(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V6_1_4.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IMachine>(pointer),
                mutable => HResult.ThrowIfFailed(mutable.SaveSettings(), "IMachine.SaveSettings")),
            (value, frontend, environment) => MachineRuntimeOperations.Launch(value, createSession,
                (item, session, name, changes) =>
                {
                    HResult.ThrowIfFailed(item.LaunchVMProcess(session, name, changes, out var progress), "IMachine.LaunchVMProcess");
                    return progress;
                }, frontend, environment),
            value => MachineRuntimeOperations.SaveState(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V6_1_4.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IMachine>(pointer),
                item =>
                {
                    HResult.ThrowIfFailed(item.SaveState(out var progress), "IMachine.SaveState");
                    return progress;
                }),
            value => MachineRuntimeOperations.PowerDown(value, createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V6_1_4.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IConsole>(pointer),
                console =>
                {
                    HResult.ThrowIfFailed(console.PowerDown(out var progress), "IConsole.PowerDown");
                    return progress;
                }),
            (value, name, description, pause) => MachineRuntimeOperations.TakeSnapshot(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V6_1_4.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IMachine>(pointer),
                name,
                description,
                pause,
                (item, snapshotName, snapshotDescription, pauseValue) =>
                {
                    HResult.ThrowIfFailed(item.TakeSnapshot(snapshotName, snapshotDescription, pauseValue, out var id, out var progress), "IMachine.TakeSnapshot");
                    return (id, progress);
                }),
            (value, id) => MachineRuntimeOperations.DeleteSnapshot(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V6_1_4.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IMachine>(pointer),
                id,
                DeleteSnapshotV61),
            (value, command) => MachineRuntimeOperations.ConsoleCommand(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V6_1_4.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IConsole>(pointer),
                console => MachineRuntimeOperations.DispatchConsoleCommand(
                    console,
                    command,
                    item => item.Pause(),
                    item => item.Resume(),
                    item => item.Reset(),
                    item => item.PowerButton(),
                    item => item.SleepButton())),
            value => MachineRuntimeOperations.ConsoleQuery(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V6_1_4.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IConsole>(pointer),
                console =>
                {
                    var result = console.GetGuestEnteredACPIMode(out var entered);
                    return (result, "IConsole.GetGuestEnteredACPIMode", entered);
                }),
            value => MachineRuntimeOperations.ConsoleQuery(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V6_1_4.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IConsole>(pointer),
                console =>
                {
                    var result = console.GetPowerButtonHandled(out var handled);
                    return (result, "IConsole.GetPowerButtonHandled", handled);
                }),
            value => { HResult.ThrowIfFailed(value.SessionState(out var state), "IMachine.SessionState"); return state.ToString(); },
            value => { HResult.ThrowIfFailed(value.SessionPID(out var processId), "IMachine.SessionPID"); return processId; },
            value => ReadCurrentSnapshot(
                value,
                (VirtualBox.Interop.V6_1_4.IMachine item, out IntPtr result) => item.CurrentSnapshot(out result),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ISnapshot>(pointer),
                (VirtualBox.Interop.V6_1_4.ISnapshot item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V6_1_4.ISnapshot item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V6_1_4.ISnapshot item, out IntPtr result) => item.Description(out result),
                (VirtualBox.Interop.V6_1_4.ISnapshot item, out long result) => item.TimeStamp(out result),
                (VirtualBox.Interop.V6_1_4.ISnapshot item, out uint result) => item.ChildrenCount(out result),
                (VirtualBox.Interop.V6_1_4.ISnapshot item, out int result) => item.Online(out result),
                (VirtualBox.Interop.V6_1_4.ISnapshot item, out IntPtr result) => item.Children(out result)),
            (value, nameOrId) => ReadSnapshotByNameOrId(
                value,
                nameOrId,
                (VirtualBox.Interop.V6_1_4.IMachine item, IntPtr id, out IntPtr result) => item.FindSnapshot(id, out result),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ISnapshot>(pointer),
                (VirtualBox.Interop.V6_1_4.ISnapshot item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V6_1_4.ISnapshot item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V6_1_4.ISnapshot item, out IntPtr result) => item.Description(out result),
                (VirtualBox.Interop.V6_1_4.ISnapshot item, out long result) => item.TimeStamp(out result),
                (VirtualBox.Interop.V6_1_4.ISnapshot item, out uint result) => item.ChildrenCount(out result),
                (VirtualBox.Interop.V6_1_4.ISnapshot item, out int result) => item.Online(out result),
                (VirtualBox.Interop.V6_1_4.ISnapshot item, out IntPtr result) => item.Children(out result)),
            (value, snapshotId) => MachineRuntimeOperations.RestoreSnapshot(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V6_1_4.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IMachine>(pointer),
                snapshotId,
                (item, id) => { var resultCode = item.FindSnapshot(id, out var pointer); return (resultCode, pointer); },
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ISnapshot>(pointer),
                (item, snapshot) =>
                {
                    var snapshotPointer = ComObjectMarshaller.GetInterfacePointer<VirtualBox.Interop.V6_1_4.ISnapshot>(snapshot);
                    try
                    {
                        var resultCode = item.RestoreSnapshot(snapshotPointer, out var pointer);
                        return (resultCode, pointer);
                    }
                    finally
                    {
                        Marshal.Release(snapshotPointer);
                    }
                }),
            (value, name) => ReadGuestProperty(
                value,
                name,
                (VirtualBox.Interop.V6_1_4.IMachine item, IntPtr key) =>
                {
                    var resultCode = item.GetGuestProperty(key, out var propertyValue, out var timeStamp, out var flags);
                    return (resultCode, propertyValue, timeStamp, flags);
                }),
            (value, patterns) => ReadGuestProperties(
                value,
                patterns,
                (VirtualBox.Interop.V6_1_4.IMachine item, IntPtr pattern) =>
                {
                    var resultCode = item.EnumerateGuestProperties(pattern, out var names, out var values, out var timestamps, out var flags);
                    return (resultCode, names, values, timestamps, flags);
                }),
            (value, name, propertyValue, flags) => WriteGuestProperty(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V6_1_4.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IMachine>(pointer),
                name,
                propertyValue,
                flags,
                (VirtualBox.Interop.V6_1_4.IMachine item, IntPtr key, IntPtr property) => item.SetGuestPropertyValue(key, property),
                (VirtualBox.Interop.V6_1_4.IMachine item, IntPtr key, IntPtr property, IntPtr propertyFlags) => item.SetGuestProperty(key, property, propertyFlags),
                item => item.SaveSettings()),
            (value, name) => RemoveGuestProperty(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V6_1_4.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IMachine>(pointer),
                name,
                (VirtualBox.Interop.V6_1_4.IMachine item, IntPtr key) => item.DeleteGuestProperty(key),
                item => item.SaveSettings()),
            value => ReadSharedFolders(
                value,
                item => { var resultCode = item.SharedFolders(out var pointer); return (resultCode, pointer); },
                (VirtualBox.Interop.V6_1_4.ISharedFolder item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V6_1_4.ISharedFolder item, out IntPtr result) => item.HostPath(out result),
                (VirtualBox.Interop.V6_1_4.ISharedFolder item, out int result) => item.Accessible(out result),
                (VirtualBox.Interop.V6_1_4.ISharedFolder item, out int result) => item.Writable(out result),
                (VirtualBox.Interop.V6_1_4.ISharedFolder item, out int result) => item.AutoMount(out result),
                (VirtualBox.Interop.V6_1_4.ISharedFolder item, out IntPtr result) => item.AutoMountPoint(out result),
                (VirtualBox.Interop.V6_1_4.ISharedFolder item, out IntPtr result) => item.LastAccessError(out result),
                (VirtualBox.Interop.V6_1_4.ISharedFolder item) => null),
            value => ReadUsbControllers(
                value,
                (VirtualBox.Interop.V6_1_4.IMachine item, out IntPtr result) => item.USBControllers(out result),
                (VirtualBox.Interop.V6_1_4.IUSBController item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V6_1_4.IUSBController item, out VirtualBox.Interop.V6_1_4.USBControllerType result) => item.Type(out result),
                (VirtualBox.Interop.V6_1_4.IUSBController item, out ushort result) => item.USBStandard(out result)),
            (value, slot) => ReadNetworkAdapter(
                value,
                slot,
                (VirtualBox.Interop.V6_1_4.IMachine item, uint adapterSlot) => { var resultCode = item.GetNetworkAdapter(adapterSlot, out var pointer); return (resultCode, pointer); },
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INetworkAdapter>(pointer),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out VirtualBox.Interop.V6_1_4.NetworkAdapterType result) => item.AdapterType(out result),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out uint result) => item.Slot(out result),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out int result) => item.Enabled(out result),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out IntPtr result) => item.MACAddress(out result),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out VirtualBox.Interop.V6_1_4.NetworkAttachmentType result) => item.AttachmentType(out result),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out IntPtr result) => item.BridgedInterface(out result),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out IntPtr result) => item.HostOnlyInterface(out result),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out IntPtr result) => item.InternalNetwork(out result),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out IntPtr result) => item.NATNetwork(out result),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out IntPtr result) => item.GenericDriver(out result),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out int result) => item.CableConnected(out result),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out VirtualBox.Interop.V6_1_4.NetworkAdapterPromiscModePolicy result) => item.PromiscModePolicy(out result),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out int result) => item.TraceEnabled(out result),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out IntPtr result) => item.TraceFile(out result),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out uint result) => item.BootPriority(out result),
                (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out IntPtr result) => item.BandwidthGroup(out result)),
            value => ReadMachineUsbDeviceFilters(
                value,
                item => { var result = item.USBDeviceFilters(out var pointer); return (result, pointer); },
                pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V6_1_4.IUSBDeviceFilters>(pointer),
                (VirtualBox.Interop.V6_1_4.IUSBDeviceFilters filters, out IntPtr result) => filters.DeviceFilters(out result),
                (VirtualBox.Interop.V6_1_4.IUSBDeviceFilter item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V6_1_4.IUSBDeviceFilter item, out int result) => item.Active(out result),
                (VirtualBox.Interop.V6_1_4.IUSBDeviceFilter item, out IntPtr result) => item.VendorId(out result),
                (VirtualBox.Interop.V6_1_4.IUSBDeviceFilter item, out IntPtr result) => item.ProductId(out result),
                (VirtualBox.Interop.V6_1_4.IUSBDeviceFilter item, out IntPtr result) => item.Revision(out result),
                (VirtualBox.Interop.V6_1_4.IUSBDeviceFilter item, out IntPtr result) => item.Manufacturer(out result),
                (VirtualBox.Interop.V6_1_4.IUSBDeviceFilter item, out IntPtr result) => item.Product(out result),
                (VirtualBox.Interop.V6_1_4.IUSBDeviceFilter item, out IntPtr result) => item.SerialNumber(out result),
                (VirtualBox.Interop.V6_1_4.IUSBDeviceFilter item, out IntPtr result) => item.Port(out result),
                (VirtualBox.Interop.V6_1_4.IUSBDeviceFilter item, out IntPtr result) => item.Remote(out result),
                (VirtualBox.Interop.V6_1_4.IUSBDeviceFilter item, out uint result) => item.MaskedInterfaces(out result)),
            (value, cleanupMode) => MachineRuntimeOperations.UnregisterAndDeleteConfig(
                value,
                cleanupMode,
                4,
                "6.1",
                (VirtualBox.Interop.V6_1_4.IMachine item, VirtualBoxMachineCleanupMode mode, out IntPtr media) => item.Unregister((VirtualBox.Interop.V6_1_4.CleanupMode)(int)mode, out media),
                (VirtualBox.Interop.V6_1_4.IMachine item, IntPtr media, out IntPtr progress) => item.DeleteConfig(media, out progress)),
            new VirtualBoxMachineSettingsAdapter<VirtualBox.Interop.V6_1_4.IMachine>(
                (item, value) => MachineRuntimeOperations.SetBstrProperty(value, pointer => item.Name(pointer), "IMachine.Name (6.1)"),
                (item, value) => MachineRuntimeOperations.SetBstrProperty(value, pointer => item.Description(pointer), "IMachine.Description (6.1)"),
                (item, value) => MachineRuntimeOperations.SetBstrProperty(value, pointer => item.OSTypeId(pointer), "IMachine.OSTypeId (6.1)"),
                (item, value) => MachineRuntimeOperations.SetBstrArrayProperty(value, pointer => item.Groups(pointer), "IMachine.Groups (6.1)"),
                (item, value) => MachineRuntimeOperations.SetUIntProperty(value, count => item.CPUCount(count), "IMachine.CPUCount (6.1)"),
                (item, value) => MachineRuntimeOperations.SetUIntProperty(value, size => item.MemorySize(size), "IMachine.MemorySize (6.1)")));


    }

    private static IVirtualBoxMachineAdapter CreateMachineV70(VirtualBox.Interop.V7_0_6.IMachine machine)
    {
        Func<ISession> createSession = CreateSessionV70;
        return new VirtualBoxMachineRuntimeAdapter<VirtualBox.Interop.V7_0_6.IMachine>(
            machine,
            value => ReadBstr(value.Name, "IMachine.Name"),
            value => ReadBstr(value.Id, "IMachine.Id"),
            value => ReadBstr(value.Description, "IMachine.Description"),
            value => ReadBstr(value.OSTypeId, "IMachine.OSTypeId"),
            value => { HResult.ThrowIfFailed(value.State(out var state), "IMachine.State"); return MapState(state); },
            value => { HResult.ThrowIfFailed(value.CPUCount(out var count), "IMachine.CPUCount"); return count; },
            value => { HResult.ThrowIfFailed(value.MemorySize(out var size), "IMachine.MemorySize"); return size; },
            value => ReadBstr(value.SettingsFilePath, "IMachine.SettingsFilePath"),
            value => ReadBstr(value.SnapshotFolder, "IMachine.SnapshotFolder"),
            value => { HResult.ThrowIfFailed(value.CPUExecutionCap(out var cap), "IMachine.CPUExecutionCap"); return cap; },
            value => new VirtualBoxMachineConfiguration(
                ReadBstr(value.HardwareVersion, "IMachine.HardwareVersion"),
                ReadBstr(value.HardwareUUID, "IMachine.HardwareUUID"),
                ReadUInt(value, (VirtualBox.Interop.V7_0_6.IMachine item, out uint result) => item.MemoryBalloonSize(out result), "IMachine.MemoryBalloonSize"),
                ReadBoolean(value, (VirtualBox.Interop.V7_0_6.IMachine item, out int result) => item.CPUHotPlugEnabled(out result), "IMachine.CPUHotPlugEnabled"),
                ReadBoolean(value, (VirtualBox.Interop.V7_0_6.IMachine item, out int result) => item.PageFusionEnabled(out result), "IMachine.PageFusionEnabled"),
                ReadUInt(value, (VirtualBox.Interop.V7_0_6.IMachine item, out uint result) => item.CPUIDPortabilityLevel(out result), "IMachine.CPUIDPortabilityLevel"),
                ReadUInt(value, (VirtualBox.Interop.V7_0_6.IMachine item, out uint result) => item.SnapshotCount(out result), "IMachine.SnapshotCount"),
                ReadLong(value, (VirtualBox.Interop.V7_0_6.IMachine item, out long result) => item.LastStateChange(out result), "IMachine.LastStateChange"),
                ReadBstr(value.StateFilePath, "IMachine.StateFilePath"),
                ReadBstr(value.LogFolder, "IMachine.LogFolder")),
            (value, key) =>
            {
                using var keyHandle = BStrHandle.Allocate(key);
                var resultCode = value.GetExtraData(keyHandle.DangerousGetHandle(), out var result);
                using var resultHandle = BStrHandle.FromOwned(result);
                HResult.ThrowIfFailed(resultCode, "IMachine.GetExtraData");
                return resultHandle.ToManagedString();
            },
            value =>
            {
                var resultCode = value.GetExtraDataKeys(out var pointer);
                using var array = ComSafeArrayHandle.FromOwned(pointer);
                HResult.ThrowIfFailed(resultCode, "IMachine.GetExtraDataKeys");
                return ComSafeArrayMarshaller.ReadBstrArray(array);
            },
            value =>
            {
                var resultCode = value.Groups(out var pointer);
                using var array = ComSafeArrayHandle.FromOwned(pointer);
                HResult.ThrowIfFailed(resultCode, "IMachine.Groups");
                return ComSafeArrayMarshaller.ReadBstrArray(array);
            },
            value => ReadStorageControllers(
                value,
                (VirtualBox.Interop.V7_0_6.IMachine item, out IntPtr result) => item.StorageControllers(out result),
                (VirtualBox.Interop.V7_0_6.IStorageController item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_0_6.IStorageController item, out VirtualBox.Interop.V7_0_6.StorageBus result) => item.Bus(out result),
                (VirtualBox.Interop.V7_0_6.IStorageController item, out VirtualBox.Interop.V7_0_6.StorageControllerType result) => item.ControllerType(out result),
                (VirtualBox.Interop.V7_0_6.IStorageController item, out uint result) => item.PortCount(out result),
                (VirtualBox.Interop.V7_0_6.IStorageController item, out uint result) => item.MaxPortCount(out result),
                (VirtualBox.Interop.V7_0_6.IStorageController item, out uint result) => item.Instance(out result),
                (VirtualBox.Interop.V7_0_6.IStorageController item, out int result) => item.UseHostIOCache(out result),
                (VirtualBox.Interop.V7_0_6.IStorageController item, out int result) => item.Bootable(out result)),
            value => ReadMediumAttachments(
                value,
                (VirtualBox.Interop.V7_0_6.IMachine item, out IntPtr result) => item.MediumAttachments(out result),
                (VirtualBox.Interop.V7_0_6.IMediumAttachment item, out IntPtr result) => item.Controller(out result),
                (VirtualBox.Interop.V7_0_6.IMediumAttachment item, out int result) => item.Port(out result),
                (VirtualBox.Interop.V7_0_6.IMediumAttachment item, out int result) => item.Device(out result),
                (VirtualBox.Interop.V7_0_6.IMediumAttachment item, out VirtualBox.Interop.V7_0_6.DeviceType result) => item.Type(out result),
                (VirtualBox.Interop.V7_0_6.IMediumAttachment item, out int result) => item.Passthrough(out result),
                (VirtualBox.Interop.V7_0_6.IMediumAttachment item, out IntPtr result) => item.Medium(out result),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IMedium>(pointer),
                (VirtualBox.Interop.V7_0_6.IMedium item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V7_0_6.IMedium item, out IntPtr result) => item.Location(out result),
                (VirtualBox.Interop.V7_0_6.IMedium item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_0_6.IMedium item, out IntPtr result) => item.Format(out result),
                (VirtualBox.Interop.V7_0_6.IMedium item, out VirtualBox.Interop.V7_0_6.MediumState result) => item.State(out result),
                (VirtualBox.Interop.V7_0_6.IMedium item, out VirtualBox.Interop.V7_0_6.MediumType result) => item.Type(out result)),
            value => MachineRuntimeOperations.SaveSettings(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_0_6.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IMachine>(pointer),
                mutable => HResult.ThrowIfFailed(mutable.SaveSettings(), "IMachine.SaveSettings")),
            (value, frontend, environment) => MachineRuntimeOperations.Launch(value, createSession,
                (item, session, name, changes) =>
                {
                    HResult.ThrowIfFailed(item.LaunchVMProcess(session, name, changes, out var progress), "IMachine.LaunchVMProcess");
                    return progress;
                }, frontend, environment),
            value => MachineRuntimeOperations.SaveState(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_0_6.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IMachine>(pointer),
                item =>
                {
                    HResult.ThrowIfFailed(item.SaveState(out var progress), "IMachine.SaveState");
                    return progress;
                }),
            value => MachineRuntimeOperations.PowerDown(value, createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_0_6.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IConsole>(pointer),
                console =>
                {
                    HResult.ThrowIfFailed(console.PowerDown(out var progress), "IConsole.PowerDown");
                    return progress;
                }),
            (value, name, description, pause) => MachineRuntimeOperations.TakeSnapshot(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_0_6.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IMachine>(pointer),
                name,
                description,
                pause,
                (item, snapshotName, snapshotDescription, pauseValue) =>
                {
                    HResult.ThrowIfFailed(item.TakeSnapshot(snapshotName, snapshotDescription, pauseValue, out var id, out var progress), "IMachine.TakeSnapshot");
                    return (id, progress);
                }),
            (value, id) => MachineRuntimeOperations.DeleteSnapshot(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_0_6.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IMachine>(pointer),
                id,
                DeleteSnapshotV70),
            (value, command) => MachineRuntimeOperations.ConsoleCommand(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_0_6.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IConsole>(pointer),
                console => MachineRuntimeOperations.DispatchConsoleCommand(
                    console,
                    command,
                    item => item.Pause(),
                    item => item.Resume(),
                    item => item.Reset(),
                    item => item.PowerButton(),
                    item => item.SleepButton())),
            value => MachineRuntimeOperations.ConsoleQuery(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_0_6.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IConsole>(pointer),
                console =>
                {
                    var result = console.GetGuestEnteredACPIMode(out var entered);
                    return (result, "IConsole.GetGuestEnteredACPIMode", entered);
                }),
            value => MachineRuntimeOperations.ConsoleQuery(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_0_6.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IConsole>(pointer),
                console =>
                {
                    var result = console.GetPowerButtonHandled(out var handled);
                    return (result, "IConsole.GetPowerButtonHandled", handled);
                }),
            value => { HResult.ThrowIfFailed(value.SessionState(out var state), "IMachine.SessionState"); return state.ToString(); },
            value => { HResult.ThrowIfFailed(value.SessionPID(out var processId), "IMachine.SessionPID"); return processId; },
            value => ReadCurrentSnapshot(
                value,
                (VirtualBox.Interop.V7_0_6.IMachine item, out IntPtr result) => item.CurrentSnapshot(out result),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ISnapshot>(pointer),
                (VirtualBox.Interop.V7_0_6.ISnapshot item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V7_0_6.ISnapshot item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_0_6.ISnapshot item, out IntPtr result) => item.Description(out result),
                (VirtualBox.Interop.V7_0_6.ISnapshot item, out long result) => item.TimeStamp(out result),
                (VirtualBox.Interop.V7_0_6.ISnapshot item, out uint result) => item.ChildrenCount(out result),
                (VirtualBox.Interop.V7_0_6.ISnapshot item, out int result) => item.Online(out result),
                (VirtualBox.Interop.V7_0_6.ISnapshot item, out IntPtr result) => item.Children(out result)),
            (value, nameOrId) => ReadSnapshotByNameOrId(
                value,
                nameOrId,
                (VirtualBox.Interop.V7_0_6.IMachine item, IntPtr id, out IntPtr result) => item.FindSnapshot(id, out result),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ISnapshot>(pointer),
                (VirtualBox.Interop.V7_0_6.ISnapshot item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V7_0_6.ISnapshot item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_0_6.ISnapshot item, out IntPtr result) => item.Description(out result),
                (VirtualBox.Interop.V7_0_6.ISnapshot item, out long result) => item.TimeStamp(out result),
                (VirtualBox.Interop.V7_0_6.ISnapshot item, out uint result) => item.ChildrenCount(out result),
                (VirtualBox.Interop.V7_0_6.ISnapshot item, out int result) => item.Online(out result),
                (VirtualBox.Interop.V7_0_6.ISnapshot item, out IntPtr result) => item.Children(out result)),
            (value, snapshotId) => MachineRuntimeOperations.RestoreSnapshot(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_0_6.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IMachine>(pointer),
                snapshotId,
                (item, id) => { var resultCode = item.FindSnapshot(id, out var pointer); return (resultCode, pointer); },
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ISnapshot>(pointer),
                (item, snapshot) =>
                {
                    var snapshotPointer = ComObjectMarshaller.GetInterfacePointer<VirtualBox.Interop.V7_0_6.ISnapshot>(snapshot);
                    try
                    {
                        var resultCode = item.RestoreSnapshot(snapshotPointer, out var pointer);
                        return (resultCode, pointer);
                    }
                    finally
                    {
                        Marshal.Release(snapshotPointer);
                    }
                }),
            (value, name) => ReadGuestProperty(
                value,
                name,
                (VirtualBox.Interop.V7_0_6.IMachine item, IntPtr key) =>
                {
                    var resultCode = item.GetGuestProperty(key, out var propertyValue, out var timeStamp, out var flags);
                    return (resultCode, propertyValue, timeStamp, flags);
                }),
            (value, patterns) => ReadGuestProperties(
                value,
                patterns,
                (VirtualBox.Interop.V7_0_6.IMachine item, IntPtr pattern) =>
                {
                    var resultCode = item.EnumerateGuestProperties(pattern, out var names, out var values, out var timestamps, out var flags);
                    return (resultCode, names, values, timestamps, flags);
                }),
            (value, name, propertyValue, flags) => WriteGuestProperty(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_0_6.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IMachine>(pointer),
                name,
                propertyValue,
                flags,
                (VirtualBox.Interop.V7_0_6.IMachine item, IntPtr key, IntPtr property) => item.SetGuestPropertyValue(key, property),
                (VirtualBox.Interop.V7_0_6.IMachine item, IntPtr key, IntPtr property, IntPtr propertyFlags) => item.SetGuestProperty(key, property, propertyFlags),
                item => item.SaveSettings()),
            (value, name) => RemoveGuestProperty(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_0_6.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IMachine>(pointer),
                name,
                (VirtualBox.Interop.V7_0_6.IMachine item, IntPtr key) => item.DeleteGuestProperty(key),
                item => item.SaveSettings()),
            value => ReadSharedFolders(
                value,
                item => { var resultCode = item.SharedFolders(out var pointer); return (resultCode, pointer); },
                (VirtualBox.Interop.V7_0_6.ISharedFolder item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_0_6.ISharedFolder item, out IntPtr result) => item.HostPath(out result),
                (VirtualBox.Interop.V7_0_6.ISharedFolder item, out int result) => item.Accessible(out result),
                (VirtualBox.Interop.V7_0_6.ISharedFolder item, out int result) => item.Writable(out result),
                (VirtualBox.Interop.V7_0_6.ISharedFolder item, out int result) => item.AutoMount(out result),
                (VirtualBox.Interop.V7_0_6.ISharedFolder item, out IntPtr result) => item.AutoMountPoint(out result),
                (VirtualBox.Interop.V7_0_6.ISharedFolder item, out IntPtr result) => item.LastAccessError(out result),
                (VirtualBox.Interop.V7_0_6.ISharedFolder item) => null),
            value => ReadUsbControllers(
                value,
                (VirtualBox.Interop.V7_0_6.IMachine item, out IntPtr result) => item.USBControllers(out result),
                (VirtualBox.Interop.V7_0_6.IUSBController item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_0_6.IUSBController item, out VirtualBox.Interop.V7_0_6.USBControllerType result) => item.Type(out result),
                (VirtualBox.Interop.V7_0_6.IUSBController item, out ushort result) => item.USBStandard(out result)),
            (value, slot) => ReadNetworkAdapter(
                value,
                slot,
                (VirtualBox.Interop.V7_0_6.IMachine item, uint adapterSlot) => { var resultCode = item.GetNetworkAdapter(adapterSlot, out var pointer); return (resultCode, pointer); },
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INetworkAdapter>(pointer),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out VirtualBox.Interop.V7_0_6.NetworkAdapterType result) => item.AdapterType(out result),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out uint result) => item.Slot(out result),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out int result) => item.Enabled(out result),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out IntPtr result) => item.MACAddress(out result),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out VirtualBox.Interop.V7_0_6.NetworkAttachmentType result) => item.AttachmentType(out result),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out IntPtr result) => item.BridgedInterface(out result),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out IntPtr result) => item.HostOnlyInterface(out result),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out IntPtr result) => item.InternalNetwork(out result),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out IntPtr result) => item.NATNetwork(out result),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out IntPtr result) => item.GenericDriver(out result),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out int result) => item.CableConnected(out result),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out VirtualBox.Interop.V7_0_6.NetworkAdapterPromiscModePolicy result) => item.PromiscModePolicy(out result),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out int result) => item.TraceEnabled(out result),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out IntPtr result) => item.TraceFile(out result),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out uint result) => item.BootPriority(out result),
                (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out IntPtr result) => item.BandwidthGroup(out result)),
            value => ReadMachineUsbDeviceFilters(
                value,
                item => { var result = item.USBDeviceFilters(out var pointer); return (result, pointer); },
                pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_0_6.IUSBDeviceFilters>(pointer),
                (VirtualBox.Interop.V7_0_6.IUSBDeviceFilters filters, out IntPtr result) => filters.DeviceFilters(out result),
                (VirtualBox.Interop.V7_0_6.IUSBDeviceFilter item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_0_6.IUSBDeviceFilter item, out int result) => item.Active(out result),
                (VirtualBox.Interop.V7_0_6.IUSBDeviceFilter item, out IntPtr result) => item.VendorId(out result),
                (VirtualBox.Interop.V7_0_6.IUSBDeviceFilter item, out IntPtr result) => item.ProductId(out result),
                (VirtualBox.Interop.V7_0_6.IUSBDeviceFilter item, out IntPtr result) => item.Revision(out result),
                (VirtualBox.Interop.V7_0_6.IUSBDeviceFilter item, out IntPtr result) => item.Manufacturer(out result),
                (VirtualBox.Interop.V7_0_6.IUSBDeviceFilter item, out IntPtr result) => item.Product(out result),
                (VirtualBox.Interop.V7_0_6.IUSBDeviceFilter item, out IntPtr result) => item.SerialNumber(out result),
                (VirtualBox.Interop.V7_0_6.IUSBDeviceFilter item, out IntPtr result) => item.Port(out result),
                (VirtualBox.Interop.V7_0_6.IUSBDeviceFilter item, out IntPtr result) => item.Remote(out result),
                (VirtualBox.Interop.V7_0_6.IUSBDeviceFilter item, out uint result) => item.MaskedInterfaces(out result)),
            (value, cleanupMode) => MachineRuntimeOperations.UnregisterAndDeleteConfig(
                value,
                cleanupMode,
                5,
                "7.0",
                (VirtualBox.Interop.V7_0_6.IMachine item, VirtualBoxMachineCleanupMode mode, out IntPtr media) => item.Unregister((VirtualBox.Interop.V7_0_6.CleanupMode)(int)mode, out media),
                (VirtualBox.Interop.V7_0_6.IMachine item, IntPtr media, out IntPtr progress) => item.DeleteConfig(media, out progress)),
            new VirtualBoxMachineSettingsAdapter<VirtualBox.Interop.V7_0_6.IMachine>(
                (item, value) => MachineRuntimeOperations.SetBstrProperty(value, pointer => item.Name(pointer), "IMachine.Name (7.0)"),
                (item, value) => MachineRuntimeOperations.SetBstrProperty(value, pointer => item.Description(pointer), "IMachine.Description (7.0)"),
                (item, value) => MachineRuntimeOperations.SetBstrProperty(value, pointer => item.OSTypeId(pointer), "IMachine.OSTypeId (7.0)"),
                (item, value) => MachineRuntimeOperations.SetBstrArrayProperty(value, pointer => item.Groups(pointer), "IMachine.Groups (7.0)"),
                (item, value) => MachineRuntimeOperations.SetUIntProperty(value, count => item.CPUCount(count), "IMachine.CPUCount (7.0)"),
                (item, value) => MachineRuntimeOperations.SetUIntProperty(value, size => item.MemorySize(size), "IMachine.MemorySize (7.0)")));


    }

    private static IVirtualBoxMachineAdapter CreateMachineV71(VirtualBox.Interop.V7_1_8.IMachine machine)
    {
        Func<ISession> createSession = CreateSessionV71;
        return new VirtualBoxMachineRuntimeAdapter<VirtualBox.Interop.V7_1_8.IMachine>(
            machine,
            value => ReadBstr(value.Name, "IMachine.Name"),
            value => ReadBstr(value.Id, "IMachine.Id"),
            value => ReadBstr(value.Description, "IMachine.Description"),
            value => ReadBstr(value.OSTypeId, "IMachine.OSTypeId"),
            value => { HResult.ThrowIfFailed(value.State(out var state), "IMachine.State"); return MapState(state); },
            value => { HResult.ThrowIfFailed(value.CPUCount(out var count), "IMachine.CPUCount"); return count; },
            value => { HResult.ThrowIfFailed(value.MemorySize(out var size), "IMachine.MemorySize"); return size; },
            value => ReadBstr(value.SettingsFilePath, "IMachine.SettingsFilePath"),
            value => ReadBstr(value.SnapshotFolder, "IMachine.SnapshotFolder"),
            value => { HResult.ThrowIfFailed(value.CPUExecutionCap(out var cap), "IMachine.CPUExecutionCap"); return cap; },
            value => new VirtualBoxMachineConfiguration(
                ReadBstr(value.HardwareVersion, "IMachine.HardwareVersion"),
                ReadBstr(value.HardwareUUID, "IMachine.HardwareUUID"),
                ReadUInt(value, (VirtualBox.Interop.V7_1_8.IMachine item, out uint result) => item.MemoryBalloonSize(out result), "IMachine.MemoryBalloonSize"),
                ReadBoolean(value, (VirtualBox.Interop.V7_1_8.IMachine item, out int result) => item.CPUHotPlugEnabled(out result), "IMachine.CPUHotPlugEnabled"),
                ReadBoolean(value, (VirtualBox.Interop.V7_1_8.IMachine item, out int result) => item.PageFusionEnabled(out result), "IMachine.PageFusionEnabled"),
                ReadUInt(value, (VirtualBox.Interop.V7_1_8.IMachine item, out uint result) => item.CPUIDPortabilityLevel(out result), "IMachine.CPUIDPortabilityLevel"),
                ReadUInt(value, (VirtualBox.Interop.V7_1_8.IMachine item, out uint result) => item.SnapshotCount(out result), "IMachine.SnapshotCount"),
                ReadLong(value, (VirtualBox.Interop.V7_1_8.IMachine item, out long result) => item.LastStateChange(out result), "IMachine.LastStateChange"),
                ReadBstr(value.StateFilePath, "IMachine.StateFilePath"),
                ReadBstr(value.LogFolder, "IMachine.LogFolder")),
            (value, key) =>
            {
                using var keyHandle = BStrHandle.Allocate(key);
                var resultCode = value.GetExtraData(keyHandle.DangerousGetHandle(), out var result);
                using var resultHandle = BStrHandle.FromOwned(result);
                HResult.ThrowIfFailed(resultCode, "IMachine.GetExtraData");
                return resultHandle.ToManagedString();
            },
            value =>
            {
                var resultCode = value.GetExtraDataKeys(out var pointer);
                using var array = ComSafeArrayHandle.FromOwned(pointer);
                HResult.ThrowIfFailed(resultCode, "IMachine.GetExtraDataKeys");
                return ComSafeArrayMarshaller.ReadBstrArray(array);
            },
            value =>
            {
                var resultCode = value.Groups(out var pointer);
                using var array = ComSafeArrayHandle.FromOwned(pointer);
                HResult.ThrowIfFailed(resultCode, "IMachine.Groups");
                return ComSafeArrayMarshaller.ReadBstrArray(array);
            },
            value => ReadStorageControllers(
                value,
                (VirtualBox.Interop.V7_1_8.IMachine item, out IntPtr result) => item.StorageControllers(out result),
                (VirtualBox.Interop.V7_1_8.IStorageController item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_1_8.IStorageController item, out VirtualBox.Interop.V7_1_8.StorageBus result) => item.Bus(out result),
                (VirtualBox.Interop.V7_1_8.IStorageController item, out VirtualBox.Interop.V7_1_8.StorageControllerType result) => item.ControllerType(out result),
                (VirtualBox.Interop.V7_1_8.IStorageController item, out uint result) => item.PortCount(out result),
                (VirtualBox.Interop.V7_1_8.IStorageController item, out uint result) => item.MaxPortCount(out result),
                (VirtualBox.Interop.V7_1_8.IStorageController item, out uint result) => item.Instance(out result),
                (VirtualBox.Interop.V7_1_8.IStorageController item, out int result) => item.UseHostIOCache(out result),
                (VirtualBox.Interop.V7_1_8.IStorageController item, out int result) => item.Bootable(out result)),
            value => ReadMediumAttachments(
                value,
                (VirtualBox.Interop.V7_1_8.IMachine item, out IntPtr result) => item.MediumAttachments(out result),
                (VirtualBox.Interop.V7_1_8.IMediumAttachment item, out IntPtr result) => item.Controller(out result),
                (VirtualBox.Interop.V7_1_8.IMediumAttachment item, out int result) => item.Port(out result),
                (VirtualBox.Interop.V7_1_8.IMediumAttachment item, out int result) => item.Device(out result),
                (VirtualBox.Interop.V7_1_8.IMediumAttachment item, out VirtualBox.Interop.V7_1_8.DeviceType result) => item.Type(out result),
                (VirtualBox.Interop.V7_1_8.IMediumAttachment item, out int result) => item.Passthrough(out result),
                (VirtualBox.Interop.V7_1_8.IMediumAttachment item, out IntPtr result) => item.Medium(out result),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IMedium>(pointer),
                (VirtualBox.Interop.V7_1_8.IMedium item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V7_1_8.IMedium item, out IntPtr result) => item.Location(out result),
                (VirtualBox.Interop.V7_1_8.IMedium item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_1_8.IMedium item, out IntPtr result) => item.Format(out result),
                (VirtualBox.Interop.V7_1_8.IMedium item, out VirtualBox.Interop.V7_1_8.MediumState result) => item.State(out result),
                (VirtualBox.Interop.V7_1_8.IMedium item, out VirtualBox.Interop.V7_1_8.MediumType result) => item.Type(out result)),
            value => MachineRuntimeOperations.SaveSettings(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_1_8.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IMachine>(pointer),
                mutable => HResult.ThrowIfFailed(mutable.SaveSettings(), "IMachine.SaveSettings")),
            (value, frontend, environment) => MachineRuntimeOperations.Launch(value, createSession,
                (item, session, name, changes) =>
                {
                    HResult.ThrowIfFailed(item.LaunchVMProcess(session, name, changes, out var progress), "IMachine.LaunchVMProcess");
                    return progress;
                }, frontend, environment),
            value => MachineRuntimeOperations.SaveState(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_1_8.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IMachine>(pointer),
                item =>
                {
                    HResult.ThrowIfFailed(item.SaveState(out var progress), "IMachine.SaveState");
                    return progress;
                }),
            value => MachineRuntimeOperations.PowerDown(value, createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_1_8.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IConsole>(pointer),
                console =>
                {
                    HResult.ThrowIfFailed(console.PowerDown(out var progress), "IConsole.PowerDown");
                    return progress;
                }),
            (value, name, description, pause) => MachineRuntimeOperations.TakeSnapshot(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_1_8.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IMachine>(pointer),
                name,
                description,
                pause,
                (item, snapshotName, snapshotDescription, pauseValue) =>
                {
                    HResult.ThrowIfFailed(item.TakeSnapshot(snapshotName, snapshotDescription, pauseValue, out var id, out var progress), "IMachine.TakeSnapshot");
                    return (id, progress);
                }),
            (value, id) => MachineRuntimeOperations.DeleteSnapshot(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_1_8.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IMachine>(pointer),
                id,
                DeleteSnapshotV71),
            (value, command) => MachineRuntimeOperations.ConsoleCommand(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_1_8.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IConsole>(pointer),
                console => MachineRuntimeOperations.DispatchConsoleCommand(
                    console,
                    command,
                    item => item.Pause(),
                    item => item.Resume(),
                    item => item.Reset(),
                    item => item.PowerButton(),
                    item => item.SleepButton())),
            value => MachineRuntimeOperations.ConsoleQuery(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_1_8.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IConsole>(pointer),
                console =>
                {
                    var result = console.GetGuestEnteredACPIMode(out var entered);
                    return (result, "IConsole.GetGuestEnteredACPIMode", entered);
                }),
            value => MachineRuntimeOperations.ConsoleQuery(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_1_8.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IConsole>(pointer),
                console =>
                {
                    var result = console.GetPowerButtonHandled(out var handled);
                    return (result, "IConsole.GetPowerButtonHandled", handled);
                }),
            value => { HResult.ThrowIfFailed(value.SessionState(out var state), "IMachine.SessionState"); return state.ToString(); },
            value => { HResult.ThrowIfFailed(value.SessionPID(out var processId), "IMachine.SessionPID"); return processId; },
            value => ReadCurrentSnapshot(
                value,
                (VirtualBox.Interop.V7_1_8.IMachine item, out IntPtr result) => item.CurrentSnapshot(out result),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ISnapshot>(pointer),
                (VirtualBox.Interop.V7_1_8.ISnapshot item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V7_1_8.ISnapshot item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_1_8.ISnapshot item, out IntPtr result) => item.Description(out result),
                (VirtualBox.Interop.V7_1_8.ISnapshot item, out long result) => item.TimeStamp(out result),
                (VirtualBox.Interop.V7_1_8.ISnapshot item, out uint result) => item.ChildrenCount(out result),
                (VirtualBox.Interop.V7_1_8.ISnapshot item, out int result) => item.Online(out result),
                (VirtualBox.Interop.V7_1_8.ISnapshot item, out IntPtr result) => item.Children(out result)),
            (value, nameOrId) => ReadSnapshotByNameOrId(
                value,
                nameOrId,
                (VirtualBox.Interop.V7_1_8.IMachine item, IntPtr id, out IntPtr result) => item.FindSnapshot(id, out result),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ISnapshot>(pointer),
                (VirtualBox.Interop.V7_1_8.ISnapshot item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V7_1_8.ISnapshot item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_1_8.ISnapshot item, out IntPtr result) => item.Description(out result),
                (VirtualBox.Interop.V7_1_8.ISnapshot item, out long result) => item.TimeStamp(out result),
                (VirtualBox.Interop.V7_1_8.ISnapshot item, out uint result) => item.ChildrenCount(out result),
                (VirtualBox.Interop.V7_1_8.ISnapshot item, out int result) => item.Online(out result),
                (VirtualBox.Interop.V7_1_8.ISnapshot item, out IntPtr result) => item.Children(out result)),
            (value, snapshotId) => MachineRuntimeOperations.RestoreSnapshot(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_1_8.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IMachine>(pointer),
                snapshotId,
                (item, id) => { var resultCode = item.FindSnapshot(id, out var pointer); return (resultCode, pointer); },
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ISnapshot>(pointer),
                (item, snapshot) =>
                {
                    var snapshotPointer = ComObjectMarshaller.GetInterfacePointer<VirtualBox.Interop.V7_1_8.ISnapshot>(snapshot);
                    try
                    {
                        var resultCode = item.RestoreSnapshot(snapshotPointer, out var pointer);
                        return (resultCode, pointer);
                    }
                    finally
                    {
                        Marshal.Release(snapshotPointer);
                    }
                }),
            (value, name) => ReadGuestProperty(
                value,
                name,
                (VirtualBox.Interop.V7_1_8.IMachine item, IntPtr key) =>
                {
                    var resultCode = item.GetGuestProperty(key, out var propertyValue, out var timeStamp, out var flags);
                    return (resultCode, propertyValue, timeStamp, flags);
                }),
            (value, patterns) => ReadGuestProperties(
                value,
                patterns,
                (VirtualBox.Interop.V7_1_8.IMachine item, IntPtr pattern) =>
                {
                    var resultCode = item.EnumerateGuestProperties(pattern, out var names, out var values, out var timestamps, out var flags);
                    return (resultCode, names, values, timestamps, flags);
                }),
            (value, name, propertyValue, flags) => WriteGuestProperty(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_1_8.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IMachine>(pointer),
                name,
                propertyValue,
                flags,
                (VirtualBox.Interop.V7_1_8.IMachine item, IntPtr key, IntPtr property) => item.SetGuestPropertyValue(key, property),
                (VirtualBox.Interop.V7_1_8.IMachine item, IntPtr key, IntPtr property, IntPtr propertyFlags) => item.SetGuestProperty(key, property, propertyFlags),
                item => item.SaveSettings()),
            (value, name) => RemoveGuestProperty(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_1_8.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IMachine>(pointer),
                name,
                (VirtualBox.Interop.V7_1_8.IMachine item, IntPtr key) => item.DeleteGuestProperty(key),
                item => item.SaveSettings()),
            value => ReadSharedFolders(
                value,
                item => { var resultCode = item.SharedFolders(out var pointer); return (resultCode, pointer); },
                (VirtualBox.Interop.V7_1_8.ISharedFolder item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_1_8.ISharedFolder item, out IntPtr result) => item.HostPath(out result),
                (VirtualBox.Interop.V7_1_8.ISharedFolder item, out int result) => item.Accessible(out result),
                (VirtualBox.Interop.V7_1_8.ISharedFolder item, out int result) => item.Writable(out result),
                (VirtualBox.Interop.V7_1_8.ISharedFolder item, out int result) => item.AutoMount(out result),
                (VirtualBox.Interop.V7_1_8.ISharedFolder item, out IntPtr result) => item.AutoMountPoint(out result),
                (VirtualBox.Interop.V7_1_8.ISharedFolder item, out IntPtr result) => item.LastAccessError(out result),
                (VirtualBox.Interop.V7_1_8.ISharedFolder item) =>
                {
                    HResult.ThrowIfFailed(item.SymlinkPolicy(out var policy), "ISharedFolder.SymlinkPolicy");
                    return policy.ToString();
                }),
            value => ReadUsbControllers(
                value,
                (VirtualBox.Interop.V7_1_8.IMachine item, out IntPtr result) => item.USBControllers(out result),
                (VirtualBox.Interop.V7_1_8.IUSBController item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_1_8.IUSBController item, out VirtualBox.Interop.V7_1_8.USBControllerType result) => item.Type(out result),
                (VirtualBox.Interop.V7_1_8.IUSBController item, out ushort result) => item.USBStandard(out result)),
            (value, slot) => ReadNetworkAdapter(
                value,
                slot,
                (VirtualBox.Interop.V7_1_8.IMachine item, uint adapterSlot) => { var resultCode = item.GetNetworkAdapter(adapterSlot, out var pointer); return (resultCode, pointer); },
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INetworkAdapter>(pointer),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out VirtualBox.Interop.V7_1_8.NetworkAdapterType result) => item.AdapterType(out result),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out uint result) => item.Slot(out result),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out int result) => item.Enabled(out result),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out IntPtr result) => item.MACAddress(out result),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out VirtualBox.Interop.V7_1_8.NetworkAttachmentType result) => item.AttachmentType(out result),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out IntPtr result) => item.BridgedInterface(out result),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out IntPtr result) => item.HostOnlyInterface(out result),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out IntPtr result) => item.InternalNetwork(out result),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out IntPtr result) => item.NATNetwork(out result),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out IntPtr result) => item.GenericDriver(out result),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out int result) => item.CableConnected(out result),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out VirtualBox.Interop.V7_1_8.NetworkAdapterPromiscModePolicy result) => item.PromiscModePolicy(out result),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out int result) => item.TraceEnabled(out result),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out IntPtr result) => item.TraceFile(out result),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out uint result) => item.BootPriority(out result),
                (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out IntPtr result) => item.BandwidthGroup(out result)),
            value => ReadMachineUsbDeviceFilters(
                value,
                item => { var result = item.USBDeviceFilters(out var pointer); return (result, pointer); },
                pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_1_8.IUSBDeviceFilters>(pointer),
                (VirtualBox.Interop.V7_1_8.IUSBDeviceFilters filters, out IntPtr result) => filters.DeviceFilters(out result),
                (VirtualBox.Interop.V7_1_8.IUSBDeviceFilter item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_1_8.IUSBDeviceFilter item, out int result) => item.Active(out result),
                (VirtualBox.Interop.V7_1_8.IUSBDeviceFilter item, out IntPtr result) => item.VendorId(out result),
                (VirtualBox.Interop.V7_1_8.IUSBDeviceFilter item, out IntPtr result) => item.ProductId(out result),
                (VirtualBox.Interop.V7_1_8.IUSBDeviceFilter item, out IntPtr result) => item.Revision(out result),
                (VirtualBox.Interop.V7_1_8.IUSBDeviceFilter item, out IntPtr result) => item.Manufacturer(out result),
                (VirtualBox.Interop.V7_1_8.IUSBDeviceFilter item, out IntPtr result) => item.Product(out result),
                (VirtualBox.Interop.V7_1_8.IUSBDeviceFilter item, out IntPtr result) => item.SerialNumber(out result),
                (VirtualBox.Interop.V7_1_8.IUSBDeviceFilter item, out IntPtr result) => item.Port(out result),
                (VirtualBox.Interop.V7_1_8.IUSBDeviceFilter item, out IntPtr result) => item.Remote(out result),
                (VirtualBox.Interop.V7_1_8.IUSBDeviceFilter item, out uint result) => item.MaskedInterfaces(out result)),
            (value, cleanupMode) => MachineRuntimeOperations.UnregisterAndDeleteConfig(
                value,
                cleanupMode,
                5,
                "7.1",
                (VirtualBox.Interop.V7_1_8.IMachine item, VirtualBoxMachineCleanupMode mode, out IntPtr media) => item.Unregister((VirtualBox.Interop.V7_1_8.CleanupMode)(int)mode, out media),
                (VirtualBox.Interop.V7_1_8.IMachine item, IntPtr media, out IntPtr progress) => item.DeleteConfig(media, out progress)),
            new VirtualBoxMachineSettingsAdapter<VirtualBox.Interop.V7_1_8.IMachine>(
                (item, value) => MachineRuntimeOperations.SetBstrProperty(value, pointer => item.Name(pointer), "IMachine.Name (7.1)"),
                (item, value) => MachineRuntimeOperations.SetBstrProperty(value, pointer => item.Description(pointer), "IMachine.Description (7.1)"),
                (item, value) => MachineRuntimeOperations.SetBstrProperty(value, pointer => item.OSTypeId(pointer), "IMachine.OSTypeId (7.1)"),
                (item, value) => MachineRuntimeOperations.SetBstrArrayProperty(value, pointer => item.Groups(pointer), "IMachine.Groups (7.1)"),
                (item, value) => MachineRuntimeOperations.SetUIntProperty(value, count => item.CPUCount(count), "IMachine.CPUCount (7.1)"),
                (item, value) => MachineRuntimeOperations.SetUIntProperty(value, size => item.MemorySize(size), "IMachine.MemorySize (7.1)")));


    }

    private static IVirtualBoxMachineAdapter CreateMachineV72(VirtualBox.Interop.V7_2_24.IMachine machine)
    {
        Func<ISession> createSession = CreateSessionV72;
        return new VirtualBoxMachineRuntimeAdapter<VirtualBox.Interop.V7_2_24.IMachine>(
            machine,
            value => ReadBstr(value.Name, "IMachine.Name"),
            value => ReadBstr(value.Id, "IMachine.Id"),
            value => ReadBstr(value.Description, "IMachine.Description"),
            value => ReadBstr(value.OSTypeId, "IMachine.OSTypeId"),
            value => { HResult.ThrowIfFailed(value.State(out var state), "IMachine.State"); return MapState(state); },
            value => { HResult.ThrowIfFailed(value.CPUCount(out var count), "IMachine.CPUCount"); return count; },
            value => { HResult.ThrowIfFailed(value.MemorySize(out var size), "IMachine.MemorySize"); return size; },
            value => ReadBstr(value.SettingsFilePath, "IMachine.SettingsFilePath"),
            value => ReadBstr(value.SnapshotFolder, "IMachine.SnapshotFolder"),
            value => { HResult.ThrowIfFailed(value.CPUExecutionCap(out var cap), "IMachine.CPUExecutionCap"); return cap; },
            value => new VirtualBoxMachineConfiguration(
                ReadBstr(value.HardwareVersion, "IMachine.HardwareVersion"),
                ReadBstr(value.HardwareUUID, "IMachine.HardwareUUID"),
                ReadUInt(value, (VirtualBox.Interop.V7_2_24.IMachine item, out uint result) => item.MemoryBalloonSize(out result), "IMachine.MemoryBalloonSize"),
                ReadBoolean(value, (VirtualBox.Interop.V7_2_24.IMachine item, out int result) => item.CPUHotPlugEnabled(out result), "IMachine.CPUHotPlugEnabled"),
                ReadBoolean(value, (VirtualBox.Interop.V7_2_24.IMachine item, out int result) => item.PageFusionEnabled(out result), "IMachine.PageFusionEnabled"),
                ReadUInt(value, (VirtualBox.Interop.V7_2_24.IMachine item, out uint result) => item.CPUIDPortabilityLevel(out result), "IMachine.CPUIDPortabilityLevel"),
                ReadUInt(value, (VirtualBox.Interop.V7_2_24.IMachine item, out uint result) => item.SnapshotCount(out result), "IMachine.SnapshotCount"),
                ReadLong(value, (VirtualBox.Interop.V7_2_24.IMachine item, out long result) => item.LastStateChange(out result), "IMachine.LastStateChange"),
                ReadBstr(value.StateFilePath, "IMachine.StateFilePath"),
                ReadBstr(value.LogFolder, "IMachine.LogFolder")),
            (value, key) =>
            {
                using var keyHandle = BStrHandle.Allocate(key);
                var resultCode = value.GetExtraData(keyHandle.DangerousGetHandle(), out var result);
                using var resultHandle = BStrHandle.FromOwned(result);
                HResult.ThrowIfFailed(resultCode, "IMachine.GetExtraData");
                return resultHandle.ToManagedString();
            },
            value =>
            {
                var resultCode = value.GetExtraDataKeys(out var pointer);
                using var array = ComSafeArrayHandle.FromOwned(pointer);
                HResult.ThrowIfFailed(resultCode, "IMachine.GetExtraDataKeys");
                return ComSafeArrayMarshaller.ReadBstrArray(array);
            },
            value =>
            {
                var resultCode = value.Groups(out var pointer);
                using var array = ComSafeArrayHandle.FromOwned(pointer);
                HResult.ThrowIfFailed(resultCode, "IMachine.Groups");
                return ComSafeArrayMarshaller.ReadBstrArray(array);
            },
            value => ReadStorageControllers(
                value,
                (VirtualBox.Interop.V7_2_24.IMachine item, out IntPtr result) => item.StorageControllers(out result),
                (VirtualBox.Interop.V7_2_24.IStorageController item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_2_24.IStorageController item, out VirtualBox.Interop.V7_2_24.StorageBus result) => item.Bus(out result),
                (VirtualBox.Interop.V7_2_24.IStorageController item, out VirtualBox.Interop.V7_2_24.StorageControllerType result) => item.ControllerType(out result),
                (VirtualBox.Interop.V7_2_24.IStorageController item, out uint result) => item.PortCount(out result),
                (VirtualBox.Interop.V7_2_24.IStorageController item, out uint result) => item.MaxPortCount(out result),
                (VirtualBox.Interop.V7_2_24.IStorageController item, out uint result) => item.Instance(out result),
                (VirtualBox.Interop.V7_2_24.IStorageController item, out int result) => item.UseHostIOCache(out result),
                (VirtualBox.Interop.V7_2_24.IStorageController item, out int result) => item.Bootable(out result)),
            value => ReadMediumAttachments(
                value,
                (VirtualBox.Interop.V7_2_24.IMachine item, out IntPtr result) => item.MediumAttachments(out result),
                (VirtualBox.Interop.V7_2_24.IMediumAttachment item, out IntPtr result) => item.Controller(out result),
                (VirtualBox.Interop.V7_2_24.IMediumAttachment item, out int result) => item.Port(out result),
                (VirtualBox.Interop.V7_2_24.IMediumAttachment item, out int result) => item.Device(out result),
                (VirtualBox.Interop.V7_2_24.IMediumAttachment item, out VirtualBox.Interop.V7_2_24.DeviceType result) => item.Type(out result),
                (VirtualBox.Interop.V7_2_24.IMediumAttachment item, out int result) => item.Passthrough(out result),
                (VirtualBox.Interop.V7_2_24.IMediumAttachment item, out IntPtr result) => item.Medium(out result),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IMedium>(pointer),
                (VirtualBox.Interop.V7_2_24.IMedium item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V7_2_24.IMedium item, out IntPtr result) => item.Location(out result),
                (VirtualBox.Interop.V7_2_24.IMedium item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_2_24.IMedium item, out IntPtr result) => item.Format(out result),
                (VirtualBox.Interop.V7_2_24.IMedium item, out VirtualBox.Interop.V7_2_24.MediumState result) => item.State(out result),
                (VirtualBox.Interop.V7_2_24.IMedium item, out VirtualBox.Interop.V7_2_24.MediumType result) => item.Type(out result)),
            value => MachineRuntimeOperations.SaveSettings(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_2_24.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IMachine>(pointer),
                mutable => HResult.ThrowIfFailed(mutable.SaveSettings(), "IMachine.SaveSettings")),
            (value, frontend, environment) => MachineRuntimeOperations.Launch(value, createSession,
                (item, session, name, changes) =>
                {
                    HResult.ThrowIfFailed(item.LaunchVMProcess(session, name, changes, out var progress), "IMachine.LaunchVMProcess");
                    return progress;
                }, frontend, environment),
            value => MachineRuntimeOperations.SaveState(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_2_24.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IMachine>(pointer),
                item =>
                {
                    HResult.ThrowIfFailed(item.SaveState(out var progress), "IMachine.SaveState");
                    return progress;
                }),
            value => MachineRuntimeOperations.PowerDown(value, createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_2_24.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IConsole>(pointer),
                console =>
                {
                    HResult.ThrowIfFailed(console.PowerDown(out var progress), "IConsole.PowerDown");
                    return progress;
                }),
            (value, name, description, pause) => MachineRuntimeOperations.TakeSnapshot(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_2_24.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IMachine>(pointer),
                name,
                description,
                pause,
                (item, snapshotName, snapshotDescription, pauseValue) =>
                {
                    HResult.ThrowIfFailed(item.TakeSnapshot(snapshotName, snapshotDescription, pauseValue, out var id, out var progress), "IMachine.TakeSnapshot");
                    return (id, progress);
                }),
            (value, id) => MachineRuntimeOperations.DeleteSnapshot(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_2_24.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IMachine>(pointer),
                id,
                DeleteSnapshotV72),
            (value, command) => MachineRuntimeOperations.ConsoleCommand(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_2_24.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IConsole>(pointer),
                console => MachineRuntimeOperations.DispatchConsoleCommand(
                    console,
                    command,
                    item => item.Pause(),
                    item => item.Resume(),
                    item => item.Reset(),
                    item => item.PowerButton(),
                    item => item.SleepButton())),
            value => MachineRuntimeOperations.ConsoleQuery(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_2_24.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IConsole>(pointer),
                console =>
                {
                    var result = console.GetGuestEnteredACPIMode(out var entered);
                    return (result, "IConsole.GetGuestEnteredACPIMode", entered);
                }),
            value => MachineRuntimeOperations.ConsoleQuery(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_2_24.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IConsole>(pointer),
                console =>
                {
                    var result = console.GetPowerButtonHandled(out var handled);
                    return (result, "IConsole.GetPowerButtonHandled", handled);
                }),
            value => { HResult.ThrowIfFailed(value.SessionState(out var state), "IMachine.SessionState"); return state.ToString(); },
            value => { HResult.ThrowIfFailed(value.SessionPID(out var processId), "IMachine.SessionPID"); return processId; },
            value => ReadCurrentSnapshot(
                value,
                (VirtualBox.Interop.V7_2_24.IMachine item, out IntPtr result) => item.CurrentSnapshot(out result),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ISnapshot>(pointer),
                (VirtualBox.Interop.V7_2_24.ISnapshot item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V7_2_24.ISnapshot item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_2_24.ISnapshot item, out IntPtr result) => item.Description(out result),
                (VirtualBox.Interop.V7_2_24.ISnapshot item, out long result) => item.TimeStamp(out result),
                (VirtualBox.Interop.V7_2_24.ISnapshot item, out uint result) => item.ChildrenCount(out result),
                (VirtualBox.Interop.V7_2_24.ISnapshot item, out int result) => item.Online(out result),
                (VirtualBox.Interop.V7_2_24.ISnapshot item, out IntPtr result) => item.Children(out result)),
            (value, nameOrId) => ReadSnapshotByNameOrId(
                value,
                nameOrId,
                (VirtualBox.Interop.V7_2_24.IMachine item, IntPtr id, out IntPtr result) => item.FindSnapshot(id, out result),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ISnapshot>(pointer),
                (VirtualBox.Interop.V7_2_24.ISnapshot item, out IntPtr result) => item.Id(out result),
                (VirtualBox.Interop.V7_2_24.ISnapshot item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_2_24.ISnapshot item, out IntPtr result) => item.Description(out result),
                (VirtualBox.Interop.V7_2_24.ISnapshot item, out long result) => item.TimeStamp(out result),
                (VirtualBox.Interop.V7_2_24.ISnapshot item, out uint result) => item.ChildrenCount(out result),
                (VirtualBox.Interop.V7_2_24.ISnapshot item, out int result) => item.Online(out result),
                (VirtualBox.Interop.V7_2_24.ISnapshot item, out IntPtr result) => item.Children(out result)),
            (value, snapshotId) => MachineRuntimeOperations.RestoreSnapshot(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_2_24.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IMachine>(pointer),
                snapshotId,
                (item, id) => { var resultCode = item.FindSnapshot(id, out var pointer); return (resultCode, pointer); },
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ISnapshot>(pointer),
                (item, snapshot) =>
                {
                    var snapshotPointer = ComObjectMarshaller.GetInterfacePointer<VirtualBox.Interop.V7_2_24.ISnapshot>(snapshot);
                    try
                    {
                        var resultCode = item.RestoreSnapshot(snapshotPointer, out var pointer);
                        return (resultCode, pointer);
                    }
                    finally
                    {
                        Marshal.Release(snapshotPointer);
                    }
                }),
            (value, name) => ReadGuestProperty(
                value,
                name,
                (VirtualBox.Interop.V7_2_24.IMachine item, IntPtr key) =>
                {
                    var resultCode = item.GetGuestProperty(key, out var propertyValue, out var timeStamp, out var flags);
                    return (resultCode, propertyValue, timeStamp, flags);
                }),
            (value, patterns) => ReadGuestProperties(
                value,
                patterns,
                (VirtualBox.Interop.V7_2_24.IMachine item, IntPtr pattern) =>
                {
                    var resultCode = item.EnumerateGuestProperties(pattern, out var names, out var values, out var timestamps, out var flags);
                    return (resultCode, names, values, timestamps, flags);
                }),
            (value, name, propertyValue, flags) => WriteGuestProperty(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_2_24.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IMachine>(pointer),
                name,
                propertyValue,
                flags,
                (VirtualBox.Interop.V7_2_24.IMachine item, IntPtr key, IntPtr property) => item.SetGuestPropertyValue(key, property),
                (VirtualBox.Interop.V7_2_24.IMachine item, IntPtr key, IntPtr property, IntPtr propertyFlags) => item.SetGuestProperty(key, property, propertyFlags),
                item => item.SaveSettings()),
            (value, name) => RemoveGuestProperty(
                value,
                createSession,
                (item, session) => item.LockMachine(session, VirtualBox.Interop.V7_2_24.LockType.Shared),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IMachine>(pointer),
                name,
                (VirtualBox.Interop.V7_2_24.IMachine item, IntPtr key) => item.DeleteGuestProperty(key),
                item => item.SaveSettings()),
            value => ReadSharedFolders(
                value,
                item => { var resultCode = item.SharedFolders(out var pointer); return (resultCode, pointer); },
                (VirtualBox.Interop.V7_2_24.ISharedFolder item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_2_24.ISharedFolder item, out IntPtr result) => item.HostPath(out result),
                (VirtualBox.Interop.V7_2_24.ISharedFolder item, out int result) => item.Accessible(out result),
                (VirtualBox.Interop.V7_2_24.ISharedFolder item, out int result) => item.Writable(out result),
                (VirtualBox.Interop.V7_2_24.ISharedFolder item, out int result) => item.AutoMount(out result),
                (VirtualBox.Interop.V7_2_24.ISharedFolder item, out IntPtr result) => item.AutoMountPoint(out result),
                (VirtualBox.Interop.V7_2_24.ISharedFolder item, out IntPtr result) => item.LastAccessError(out result),
                (VirtualBox.Interop.V7_2_24.ISharedFolder item) =>
                {
                    HResult.ThrowIfFailed(item.SymlinkPolicy(out var policy), "ISharedFolder.SymlinkPolicy");
                    return policy.ToString();
                }),
            value => ReadUsbControllers(
                value,
                (VirtualBox.Interop.V7_2_24.IMachine item, out IntPtr result) => item.USBControllers(out result),
                (VirtualBox.Interop.V7_2_24.IUSBController item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_2_24.IUSBController item, out VirtualBox.Interop.V7_2_24.USBControllerType result) => item.Type(out result),
                (VirtualBox.Interop.V7_2_24.IUSBController item, out ushort result) => item.USBStandard(out result)),
            (value, slot) => ReadNetworkAdapter(
                value,
                slot,
                (VirtualBox.Interop.V7_2_24.IMachine item, uint adapterSlot) => { var resultCode = item.GetNetworkAdapter(adapterSlot, out var pointer); return (resultCode, pointer); },
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INetworkAdapter>(pointer),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out VirtualBox.Interop.V7_2_24.NetworkAdapterType result) => item.AdapterType(out result),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out uint result) => item.Slot(out result),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out int result) => item.Enabled(out result),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out IntPtr result) => item.MACAddress(out result),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out VirtualBox.Interop.V7_2_24.NetworkAttachmentType result) => item.AttachmentType(out result),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out IntPtr result) => item.BridgedInterface(out result),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out IntPtr result) => item.HostOnlyInterface(out result),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out IntPtr result) => item.InternalNetwork(out result),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out IntPtr result) => item.NATNetwork(out result),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out IntPtr result) => item.GenericDriver(out result),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out int result) => item.CableConnected(out result),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out VirtualBox.Interop.V7_2_24.NetworkAdapterPromiscModePolicy result) => item.PromiscModePolicy(out result),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out int result) => item.TraceEnabled(out result),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out IntPtr result) => item.TraceFile(out result),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out uint result) => item.BootPriority(out result),
                (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out IntPtr result) => item.BandwidthGroup(out result)),
            value => ReadMachineUsbDeviceFilters(
                value,
                item => { var result = item.USBDeviceFilters(out var pointer); return (result, pointer); },
                pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_2_24.IUSBDeviceFilters>(pointer),
                (VirtualBox.Interop.V7_2_24.IUSBDeviceFilters filters, out IntPtr result) => filters.DeviceFilters(out result),
                (VirtualBox.Interop.V7_2_24.IUSBDeviceFilter item, out IntPtr result) => item.Name(out result),
                (VirtualBox.Interop.V7_2_24.IUSBDeviceFilter item, out int result) => item.Active(out result),
                (VirtualBox.Interop.V7_2_24.IUSBDeviceFilter item, out IntPtr result) => item.VendorId(out result),
                (VirtualBox.Interop.V7_2_24.IUSBDeviceFilter item, out IntPtr result) => item.ProductId(out result),
                (VirtualBox.Interop.V7_2_24.IUSBDeviceFilter item, out IntPtr result) => item.Revision(out result),
                (VirtualBox.Interop.V7_2_24.IUSBDeviceFilter item, out IntPtr result) => item.Manufacturer(out result),
                (VirtualBox.Interop.V7_2_24.IUSBDeviceFilter item, out IntPtr result) => item.Product(out result),
                (VirtualBox.Interop.V7_2_24.IUSBDeviceFilter item, out IntPtr result) => item.SerialNumber(out result),
                (VirtualBox.Interop.V7_2_24.IUSBDeviceFilter item, out IntPtr result) => item.Port(out result),
                (VirtualBox.Interop.V7_2_24.IUSBDeviceFilter item, out IntPtr result) => item.Remote(out result),
                (VirtualBox.Interop.V7_2_24.IUSBDeviceFilter item, out uint result) => item.MaskedInterfaces(out result)),
            (value, cleanupMode) => MachineRuntimeOperations.UnregisterAndDeleteConfig(
                value,
                cleanupMode,
                5,
                "7.2",
                (VirtualBox.Interop.V7_2_24.IMachine item, VirtualBoxMachineCleanupMode mode, out IntPtr media) => item.Unregister((VirtualBox.Interop.V7_2_24.CleanupMode)(int)mode, out media),
                (VirtualBox.Interop.V7_2_24.IMachine item, IntPtr media, out IntPtr progress) => item.DeleteConfig(media, out progress)),
            new VirtualBoxMachineSettingsAdapter<VirtualBox.Interop.V7_2_24.IMachine>(
                (item, value) => MachineRuntimeOperations.SetBstrProperty(value, pointer => item.Name(pointer), "IMachine.Name (7.2)"),
                (item, value) => MachineRuntimeOperations.SetBstrProperty(value, pointer => item.Description(pointer), "IMachine.Description (7.2)"),
                (item, value) => MachineRuntimeOperations.SetBstrProperty(value, pointer => item.OSTypeId(pointer), "IMachine.OSTypeId (7.2)"),
                (item, value) => MachineRuntimeOperations.SetBstrArrayProperty(value, pointer => item.Groups(pointer), "IMachine.Groups (7.2)"),
                (item, value) => MachineRuntimeOperations.SetUIntProperty(value, count => item.CPUCount(count), "IMachine.CPUCount (7.2)"),
                (item, value) => MachineRuntimeOperations.SetUIntProperty(value, size => item.MemorySize(size), "IMachine.MemorySize (7.2)")));


    }

    private static IntPtr DeleteSnapshotV61(VirtualBox.Interop.V6_1_4.IMachine machine, IntPtr snapshotId)
    {
        HResult.ThrowIfFailed(machine.DeleteSnapshot(snapshotId, out var progress), "IMachine.DeleteSnapshot");
        return progress;
    }

    private static IntPtr DeleteSnapshotV70(VirtualBox.Interop.V7_0_6.IMachine machine, IntPtr snapshotId)
    {
        HResult.ThrowIfFailed(machine.DeleteSnapshot(snapshotId, out var progress), "IMachine.DeleteSnapshot");
        return progress;
    }

    private static IntPtr DeleteSnapshotV71(VirtualBox.Interop.V7_1_8.IMachine machine, IntPtr snapshotId)
    {
        HResult.ThrowIfFailed(machine.DeleteSnapshot(snapshotId, out var progress), "IMachine.DeleteSnapshot");
        return progress;
    }

    private static IntPtr DeleteSnapshotV72(VirtualBox.Interop.V7_2_24.IMachine machine, IntPtr snapshotId)
    {
        HResult.ThrowIfFailed(machine.DeleteSnapshot(snapshotId, out var progress), "IMachine.DeleteSnapshot");
        return progress;
    }

    private static ISession CreateSessionV61() => (ISession)(object)VirtualBox.Interop.V6_1_4.VirtualBoxComFactory.CreateSession();
    private static ISession CreateSessionV70() => (ISession)(object)VirtualBox.Interop.V7_0_6.VirtualBoxComFactory.CreateSession();
    private static ISession CreateSessionV71() => (ISession)(object)VirtualBox.Interop.V7_1_8.VirtualBoxComFactory.CreateSession();
    private static ISession CreateSessionV72() => VirtualBox.Interop.V7_2_24.VirtualBoxComFactory.CreateSession();

    private static MachineState MapState<TState>(TState state) where TState : struct
    {
        var name = Enum.GetName(typeof(TState), state);
        if (name is null)
            throw new NotSupportedException($"VirtualBox returned an unknown machine state value '{state}'.");
        return MachineStateCompatibilityMapper.FromReleaseName(name);
    }

    private static void ExecuteMachineWrite<TMachine>(
        TMachine machine,
        Func<ISession> createSession,
        Func<TMachine, IntPtr, int> lockMachine,
        Func<IntPtr, TMachine> createMutableMachine,
        Action<TMachine> operation)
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
                HResult.ThrowIfFailed(lockMachine(machine, sessionPointer), "IMachine.LockMachine");
                locked = true;
            }
            finally
            {
                Marshal.Release(sessionPointer);
            }

            HResult.ThrowIfFailed(session.Machine(out var mutableMachinePointer), "ISession.Machine");
            mutableMachine = createMutableMachine(mutableMachinePointer);
            operation(mutableMachine);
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
                if (locked) MachineRuntimeOperations.UnlockSessionIfLocked(session);
            }
            catch when (operationException is not null)
            {
                // Preserve the original COM failure when cleanup also fails.
            }
            finally
            {
                ComObjectMarshaller.Release(mutableMachine);
                ComObjectMarshaller.Release(session);
            }
        }
    }

    private static void WriteGuestProperty<TMachine>(
        TMachine machine,
        Func<ISession> createSession,
        Func<TMachine, IntPtr, int> lockMachine,
        Func<IntPtr, TMachine> createMutableMachine,
        string name,
        string value,
        string flags,
        Func<TMachine, IntPtr, IntPtr, int> setGuestPropertyValue,
        Func<TMachine, IntPtr, IntPtr, IntPtr, int> setGuestProperty,
        Func<TMachine, int> saveSettings)
        where TMachine : class
    {
        ExecuteMachineWrite(machine, createSession, lockMachine, createMutableMachine, mutableMachine =>
        {
            using var nameHandle = BStrHandle.Allocate(name);
            using var valueHandle = BStrHandle.Allocate(value);
            if (string.IsNullOrEmpty(flags))
            {
                HResult.ThrowIfFailed(
                    setGuestPropertyValue(mutableMachine, nameHandle.DangerousGetHandle(), valueHandle.DangerousGetHandle()),
                    "IMachine.SetGuestPropertyValue");
            }
            else
            {
                using var flagsHandle = BStrHandle.Allocate(flags);
                HResult.ThrowIfFailed(
                    setGuestProperty(mutableMachine, nameHandle.DangerousGetHandle(), valueHandle.DangerousGetHandle(), flagsHandle.DangerousGetHandle()),
                    "IMachine.SetGuestProperty");
            }

            HResult.ThrowIfFailed(saveSettings(mutableMachine), "IMachine.SaveSettings");
        });
    }

    private static void RemoveGuestProperty<TMachine>(
        TMachine machine,
        Func<ISession> createSession,
        Func<TMachine, IntPtr, int> lockMachine,
        Func<IntPtr, TMachine> createMutableMachine,
        string name,
        Func<TMachine, IntPtr, int> deleteGuestProperty,
        Func<TMachine, int> saveSettings)
        where TMachine : class
    {
        ExecuteMachineWrite(machine, createSession, lockMachine, createMutableMachine, mutableMachine =>
        {
            using var nameHandle = BStrHandle.Allocate(name);
            HResult.ThrowIfFailed(deleteGuestProperty(mutableMachine, nameHandle.DangerousGetHandle()), "IMachine.DeleteGuestProperty");
            HResult.ThrowIfFailed(saveSettings(mutableMachine), "IMachine.SaveSettings");
        });
    }

    private static IReadOnlyList<VirtualBoxGuestProperty> ReadGuestProperties<TMachine>(
        TMachine machine,
        string patterns,
        Func<TMachine, IntPtr, (int Result, IntPtr Names, IntPtr Values, IntPtr Timestamps, IntPtr Flags)> enumerateGuestProperties)
    {
        using var patternsHandle = BStrHandle.Allocate(patterns);
        var result = enumerateGuestProperties(machine, patternsHandle.DangerousGetHandle());
        using var namesArray = ComSafeArrayHandle.FromOwned(result.Names);
        using var valuesArray = ComSafeArrayHandle.FromOwned(result.Values);
        using var timestampsArray = ComSafeArrayHandle.FromOwned(result.Timestamps);
        using var flagsArray = ComSafeArrayHandle.FromOwned(result.Flags);
        HResult.ThrowIfFailed(result.Result, "IMachine.EnumerateGuestProperties");

        var names = ComSafeArrayMarshaller.ReadBstrArray(namesArray);
        var values = ComSafeArrayMarshaller.ReadBstrArray(valuesArray);
        var timestamps = ComSafeArrayMarshaller.ReadInt64Array(timestampsArray);
        var flags = ComSafeArrayMarshaller.ReadBstrArray(flagsArray);
        if (names.Count != values.Count || names.Count != timestamps.Count || names.Count != flags.Count)
            throw new InvalidDataException("IMachine.EnumerateGuestProperties returned arrays with different element counts.");

        var properties = new List<VirtualBoxGuestProperty>(names.Count);
        for (var index = 0; index < names.Count; index++)
        {
            properties.Add(new VirtualBoxGuestProperty(names[index], values[index], timestamps[index], flags[index]));
        }

        return properties.AsReadOnly();
    }

    private static VirtualBoxNetworkAdapter ReadNetworkAdapter<TMachine, TAdapter, TAdapterType, TAttachmentType, TPromiscuousMode>(
        TMachine machine,
        uint slot,
        Func<TMachine, uint, (int Result, IntPtr Pointer)> getNetworkAdapter,
        Func<IntPtr, TAdapter> createNetworkAdapter,
        EnumGetter<TAdapter, TAdapterType> getAdapterType,
        UIntGetter<TAdapter> getSlot,
        IntGetter<TAdapter> getEnabled,
        BstrGetter<TAdapter> getMacAddress,
        EnumGetter<TAdapter, TAttachmentType> getAttachmentType,
        BstrGetter<TAdapter> getBridgedInterface,
        BstrGetter<TAdapter> getHostOnlyInterface,
        BstrGetter<TAdapter> getInternalNetwork,
        BstrGetter<TAdapter> getNatNetwork,
        BstrGetter<TAdapter> getGenericDriver,
        IntGetter<TAdapter> getCableConnected,
        EnumGetter<TAdapter, TPromiscuousMode> getPromiscuousMode,
        IntGetter<TAdapter> getTraceEnabled,
        BstrGetter<TAdapter> getTraceFile,
        UIntGetter<TAdapter> getBootPriority,
        BstrGetter<TAdapter> getBandwidthGroup)
        where TAdapter : class
        where TAdapterType : struct
        where TAttachmentType : struct
        where TPromiscuousMode : struct
    {
        var result = getNetworkAdapter(machine, slot);
        if (result.Pointer == IntPtr.Zero)
        {
            HResult.ThrowIfFailed(result.Result, "IMachine.GetNetworkAdapter");
            throw new InvalidOperationException($"IMachine.GetNetworkAdapter({slot}) succeeded without returning an INetworkAdapter interface.");
        }

        var adapter = createNetworkAdapter(result.Pointer);
        try
        {
            HResult.ThrowIfFailed(result.Result, "IMachine.GetNetworkAdapter");
            return new VirtualBoxNetworkAdapter(
                ReadEnum(adapter, getAdapterType, "INetworkAdapter.AdapterType").ToString()!,
                ReadUInt(adapter, getSlot, "INetworkAdapter.Slot"),
                ReadBoolean(adapter, getEnabled, "INetworkAdapter.Enabled"),
                ReadOwnedBstr(adapter, getMacAddress, "INetworkAdapter.MACAddress"),
                ReadEnum(adapter, getAttachmentType, "INetworkAdapter.AttachmentType").ToString()!,
                ReadOwnedBstr(adapter, getBridgedInterface, "INetworkAdapter.BridgedInterface"),
                ReadOwnedBstr(adapter, getHostOnlyInterface, "INetworkAdapter.HostOnlyInterface"),
                ReadOwnedBstr(adapter, getInternalNetwork, "INetworkAdapter.InternalNetwork"),
                ReadOwnedBstr(adapter, getNatNetwork, "INetworkAdapter.NATNetwork"),
                ReadOwnedBstr(adapter, getGenericDriver, "INetworkAdapter.GenericDriver"),
                ReadBoolean(adapter, getCableConnected, "INetworkAdapter.CableConnected"),
                ReadEnum(adapter, getPromiscuousMode, "INetworkAdapter.PromiscModePolicy").ToString()!,
                ReadBoolean(adapter, getTraceEnabled, "INetworkAdapter.TraceEnabled"),
                ReadOwnedBstr(adapter, getTraceFile, "INetworkAdapter.TraceFile"),
                ReadUInt(adapter, getBootPriority, "INetworkAdapter.BootPriority"),
                ReadOwnedBstr(adapter, getBandwidthGroup, "INetworkAdapter.BandwidthGroup"));
        }
        finally
        {
            ComObjectMarshaller.Release(adapter);
        }
    }

    private static IReadOnlyList<VirtualBoxUsbDeviceFilter> ReadMachineUsbDeviceFilters<TMachine, TFilters, TFilter>(
        TMachine machine,
        Func<TMachine, (int Result, IntPtr Pointer)> getCollection,
        Func<IntPtr, TFilters> createCollection,
        SafeArrayGetter<TFilters> getFilters,
        BstrGetter<TFilter> getName,
        IntGetter<TFilter> getActive,
        BstrGetter<TFilter> getVendorId,
        BstrGetter<TFilter> getProductId,
        BstrGetter<TFilter> getRevision,
        BstrGetter<TFilter> getManufacturer,
        BstrGetter<TFilter> getProduct,
        BstrGetter<TFilter> getSerialNumber,
        BstrGetter<TFilter> getPort,
        BstrGetter<TFilter> getRemote,
        UIntGetter<TFilter> getMaskedInterfaces)
        where TFilters : class
        where TFilter : class
    {
        var response = getCollection(machine);
        if (response.Pointer == IntPtr.Zero)
        {
            HResult.ThrowIfFailed(response.Result, "IMachine.USBDeviceFilters");
            throw new InvalidOperationException("IMachine.USBDeviceFilters succeeded without returning an IUSBDeviceFilters interface.");
        }

        var collection = createCollection(response.Pointer);

        try
        {
            HResult.ThrowIfFailed(response.Result, "IMachine.USBDeviceFilters");
            return ReadUsbDeviceFilters(collection, getFilters, getName, getActive, getVendorId, getProductId, getRevision, getManufacturer, getProduct, getSerialNumber, getPort, getRemote, getMaskedInterfaces);
        }
        finally
        {
            ComObjectMarshaller.Release(collection);
        }
    }

    private static IReadOnlyList<VirtualBoxUsbDeviceFilter> ReadUsbDeviceFilters<TContainer, TFilter>(
        TContainer container,
        SafeArrayGetter<TContainer> getFilters,
        BstrGetter<TFilter> getName,
        IntGetter<TFilter> getActive,
        BstrGetter<TFilter> getVendorId,
        BstrGetter<TFilter> getProductId,
        BstrGetter<TFilter> getRevision,
        BstrGetter<TFilter> getManufacturer,
        BstrGetter<TFilter> getProduct,
        BstrGetter<TFilter> getSerialNumber,
        BstrGetter<TFilter> getPort,
        BstrGetter<TFilter> getRemote,
        UIntGetter<TFilter> getMaskedInterfaces,
        Func<TFilter, VirtualBoxUsbDeviceFilterAction?>? getAction = null)
        where TFilter : class
    {
        var result = getFilters(container, out var pointer);
        using var array = ComSafeArrayHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(result, "USBDeviceFilters");
        var filters = ComSafeArrayMarshaller.ReadInterfaceArray<TFilter>(array);
        try
        {
            var snapshots = new List<VirtualBoxUsbDeviceFilter>(filters.Count);
            foreach (var filter in filters)
            {
                snapshots.Add(new VirtualBoxUsbDeviceFilter(
                    ReadOwnedBstr(filter, getName, "IUSBDeviceFilter.Name"),
                    ReadBoolean(filter, getActive, "IUSBDeviceFilter.Active"),
                    ReadOwnedBstr(filter, getVendorId, "IUSBDeviceFilter.VendorId"),
                    ReadOwnedBstr(filter, getProductId, "IUSBDeviceFilter.ProductId"),
                    ReadOwnedBstr(filter, getRevision, "IUSBDeviceFilter.Revision"),
                    ReadOwnedBstr(filter, getManufacturer, "IUSBDeviceFilter.Manufacturer"),
                    ReadOwnedBstr(filter, getProduct, "IUSBDeviceFilter.Product"),
                    ReadOwnedBstr(filter, getSerialNumber, "IUSBDeviceFilter.SerialNumber"),
                    ReadOwnedBstr(filter, getPort, "IUSBDeviceFilter.Port"),
                    ReadOwnedBstr(filter, getRemote, "IUSBDeviceFilter.Remote"),
                    ReadUInt(filter, getMaskedInterfaces, "IUSBDeviceFilter.MaskedInterfaces"),
                    getAction?.Invoke(filter)));
            }

            return snapshots.AsReadOnly();
        }
        finally
        {
            foreach (var filter in filters)
                ComObjectMarshaller.Release(filter);
        }
    }

    private static IReadOnlyList<VirtualBoxUsbDeviceFilter> ReadHostUsbDeviceFilters<TVirtualBox, THost, TFilter>(
        TVirtualBox virtualBox,
        Func<TVirtualBox, (int Result, IntPtr Host)> getHost,
        Func<IntPtr, THost> createHost,
        SafeArrayGetter<THost> getFilters,
        BstrGetter<TFilter> getName,
        IntGetter<TFilter> getActive,
        BstrGetter<TFilter> getVendorId,
        BstrGetter<TFilter> getProductId,
        BstrGetter<TFilter> getRevision,
        BstrGetter<TFilter> getManufacturer,
        BstrGetter<TFilter> getProduct,
        BstrGetter<TFilter> getSerialNumber,
        BstrGetter<TFilter> getPort,
        BstrGetter<TFilter> getRemote,
        UIntGetter<TFilter> getMaskedInterfaces,
        Func<TFilter, VirtualBoxUsbDeviceFilterAction> getAction)
        where THost : class
        where TFilter : class
    {
        var hostResult = getHost(virtualBox);
        if (hostResult.Host == IntPtr.Zero)
        {
            HResult.ThrowIfFailed(hostResult.Result, "IVirtualBox.Host");
            throw new InvalidOperationException("IVirtualBox.Host succeeded without returning an IHost interface.");
        }

        var host = createHost(hostResult.Host);
        try
        {
            HResult.ThrowIfFailed(hostResult.Result, "IVirtualBox.Host");
            return ReadUsbDeviceFilters(host, getFilters, getName, getActive, getVendorId, getProductId, getRevision, getManufacturer, getProduct, getSerialNumber, getPort, getRemote, getMaskedInterfaces, filter => getAction(filter));
        }
        finally
        {
            ComObjectMarshaller.Release(host);
        }
    }

    private static IReadOnlyList<VirtualBoxUsbController> ReadUsbControllers<TMachine, TController, TControllerType>(
        TMachine machine,
        SafeArrayGetter<TMachine> getControllers,
        BstrGetter<TController> getName,
        EnumGetter<TController, TControllerType> getType,
        UShortGetter<TController> getStandard)
        where TController : class
    {
        var result = getControllers(machine, out var pointer);
        using var array = ComSafeArrayHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(result, "IMachine.USBControllers");
        var controllers = ComSafeArrayMarshaller.ReadInterfaceArray<TController>(array);
        try
        {
            var snapshots = new List<VirtualBoxUsbController>(controllers.Count);
            foreach (var controller in controllers)
            {
                snapshots.Add(new VirtualBoxUsbController(
                    ReadOwnedBstr(controller, getName, "IUSBController.Name"),
                    ReadEnum(controller, getType, "IUSBController.Type").ToString()!,
                    ReadUShort(controller, getStandard, "IUSBController.USBStandard")));
            }

            return snapshots.AsReadOnly();
        }
        finally
        {
            foreach (var controller in controllers)
                ComObjectMarshaller.Release(controller);
        }
    }

    private static IReadOnlyList<VirtualBoxSharedFolder> ReadSharedFolders<TMachine, TSharedFolder>(
        TMachine machine,
        Func<TMachine, (int Result, IntPtr Pointer)> getSharedFolders,
        BstrGetter<TSharedFolder> getName,
        BstrGetter<TSharedFolder> getHostPath,
        IntGetter<TSharedFolder> getAccessible,
        IntGetter<TSharedFolder> getWritable,
        IntGetter<TSharedFolder> getAutoMount,
        BstrGetter<TSharedFolder> getAutoMountPoint,
        BstrGetter<TSharedFolder> getLastAccessError,
        Func<TSharedFolder, string?> getSymlinkPolicy)
        where TMachine : class
        where TSharedFolder : class
    {
        var result = getSharedFolders(machine);
        using var array = ComSafeArrayHandle.FromOwned(result.Pointer);
        HResult.ThrowIfFailed(result.Result, "IMachine.SharedFolders");
        var sharedFolders = ComSafeArrayMarshaller.ReadInterfaceArray<TSharedFolder>(array);
        try
        {
            var snapshots = new List<VirtualBoxSharedFolder>(sharedFolders.Count);
            foreach (var sharedFolder in sharedFolders)
            {
                snapshots.Add(new VirtualBoxSharedFolder(
                    ReadOwnedBstr(sharedFolder, getName, "ISharedFolder.Name"),
                    ReadOwnedBstr(sharedFolder, getHostPath, "ISharedFolder.HostPath"),
                    ReadBoolean(sharedFolder, getAccessible, "ISharedFolder.Accessible"),
                    ReadBoolean(sharedFolder, getWritable, "ISharedFolder.Writable"),
                    ReadBoolean(sharedFolder, getAutoMount, "ISharedFolder.AutoMount"),
                    ReadOwnedBstr(sharedFolder, getAutoMountPoint, "ISharedFolder.AutoMountPoint"),
                    ReadOwnedBstr(sharedFolder, getLastAccessError, "ISharedFolder.LastAccessError"),
                    getSymlinkPolicy(sharedFolder)));
            }

            return snapshots.AsReadOnly();
        }
        finally
        {
            foreach (var sharedFolder in sharedFolders)
                ComObjectMarshaller.Release(sharedFolder);
        }
    }

    private static VirtualBoxGuestProperty ReadGuestProperty<TMachine>(
        TMachine machine,
        string name,
        Func<TMachine, IntPtr, (int Result, IntPtr Value, long TimeStamp, IntPtr Flags)> getGuestProperty)
    {
        using var nameHandle = BStrHandle.Allocate(name);
        var result = getGuestProperty(machine, nameHandle.DangerousGetHandle());
        using var value = BStrHandle.FromOwned(result.Value);
        using var flags = BStrHandle.FromOwned(result.Flags);
        HResult.ThrowIfFailed(result.Result, "IMachine.GetGuestProperty");
        return new VirtualBoxGuestProperty(name, value.ToManagedString(), result.TimeStamp, flags.ToManagedString());
    }

    private static IReadOnlyList<VirtualBoxHostUsbDevice> ReadHostUsbDevices<TVirtualBox, THost, TDevice, TSpeed, TState>(
        TVirtualBox virtualBox,
        Func<TVirtualBox, (int Result, IntPtr Host)> getHost,
        Func<IntPtr, THost> createHost,
        SafeArrayGetter<THost> getUsbDevices,
        BstrGetter<TDevice> getId,
        UShortGetter<TDevice> getVendorId,
        UShortGetter<TDevice> getProductId,
        UShortGetter<TDevice> getRevision,
        BstrGetter<TDevice> getManufacturer,
        BstrGetter<TDevice> getProduct,
        BstrGetter<TDevice> getSerialNumber,
        BstrGetter<TDevice> getAddress,
        UShortGetter<TDevice> getPort,
        BstrGetter<TDevice> getPortPath,
        UShortGetter<TDevice> getVersion,
        EnumGetter<TDevice, TSpeed> getSpeed,
        IntGetter<TDevice> getRemote,
        BstrGetter<TDevice> getDeviceInfo,
        BstrGetter<TDevice> getBackend,
        EnumGetter<TDevice, TState> getState)
        where THost : class
        where TDevice : class
        where TSpeed : struct
        where TState : struct
    {
        var hostResult = getHost(virtualBox);
        if (hostResult.Host == IntPtr.Zero)
        {
            HResult.ThrowIfFailed(hostResult.Result, "IVirtualBox.Host");
            throw new InvalidOperationException("IVirtualBox.Host succeeded without returning an IHost interface.");
        }

        var host = createHost(hostResult.Host);
        try
        {
            HResult.ThrowIfFailed(hostResult.Result, "IVirtualBox.Host");
            var arrayResult = getUsbDevices(host, out var arrayPointer);
            using var array = ComSafeArrayHandle.FromOwned(arrayPointer);
            HResult.ThrowIfFailed(arrayResult, "IHost.USBDevices");
            var devices = ComSafeArrayMarshaller.ReadInterfaceArray<TDevice>(array);
            try
            {
                var results = new List<VirtualBoxHostUsbDevice>(devices.Count);
                foreach (var device in devices)
                {
                    results.Add(new VirtualBoxHostUsbDevice(
                        ReadOwnedBstr(device, getId, "IUSBDevice.Id"),
                        ReadUShort(device, getVendorId, "IUSBDevice.VendorId"),
                        ReadUShort(device, getProductId, "IUSBDevice.ProductId"),
                        ReadUShort(device, getRevision, "IUSBDevice.Revision"),
                        ReadOwnedBstr(device, getManufacturer, "IUSBDevice.Manufacturer"),
                        ReadOwnedBstr(device, getProduct, "IUSBDevice.Product"),
                        ReadOwnedBstr(device, getSerialNumber, "IUSBDevice.SerialNumber"),
                        ReadOwnedBstr(device, getAddress, "IUSBDevice.Address"),
                        ReadUShort(device, getPort, "IUSBDevice.Port"),
                        ReadOwnedBstr(device, getPortPath, "IUSBDevice.PortPath"),
                        ReadUShort(device, getVersion, "IUSBDevice.Version"),
                        ReadEnum(device, getSpeed, "IUSBDevice.Speed").ToString()!,
                        ReadBoolean(device, getRemote, "IUSBDevice.Remote"),
                        ReadOwnedBstr(device, getDeviceInfo, "IUSBDevice.DeviceInfo"),
                        ReadOwnedBstr(device, getBackend, "IUSBDevice.Backend"),
                        ReadEnum(device, getState, "IHostUSBDevice.State").ToString()!));
                }

                return results.AsReadOnly();
            }
            finally
            {
                foreach (var device in devices)
                    ComObjectMarshaller.Release(device);
            }
        }
        finally
        {
            ComObjectMarshaller.Release(host);
        }
    }

    private static IReadOnlyList<VirtualBoxDhcpServer> ReadDhcpServers<TVirtualBox, TDhcpServer>(
        TVirtualBox virtualBox, SafeArrayGetter<TVirtualBox> getServers,
        BstrGetter<TDhcpServer> getNetworkName, IntGetter<TDhcpServer> getEnabled,
        BstrGetter<TDhcpServer> getIpAddress, BstrGetter<TDhcpServer> getNetworkMask,
        BstrGetter<TDhcpServer> getLowerIp, BstrGetter<TDhcpServer> getUpperIp)
        where TDhcpServer : class
    {
        var resultCode = getServers(virtualBox, out var arrayPointer);
        using var array = ComSafeArrayHandle.FromOwned(arrayPointer);
        HResult.ThrowIfFailed(resultCode, "IVirtualBox.DHCPServers");
        var servers = ComSafeArrayMarshaller.ReadInterfaceArray<TDhcpServer>(array);
        try
        {
            var results = new List<VirtualBoxDhcpServer>(servers.Count);
            foreach (var server in servers)
                results.Add(new VirtualBoxDhcpServer(
                    ReadOwnedBstr(server, getNetworkName, "IDHCPServer.NetworkName"),
                    ReadBoolean(server, getEnabled, "IDHCPServer.Enabled"),
                    ReadOwnedBstr(server, getIpAddress, "IDHCPServer.IPAddress"),
                    ReadOwnedBstr(server, getNetworkMask, "IDHCPServer.NetworkMask"),
                    ReadOwnedBstr(server, getLowerIp, "IDHCPServer.LowerIP"),
                    ReadOwnedBstr(server, getUpperIp, "IDHCPServer.UpperIP")));
            return results.AsReadOnly();
        }
        finally { foreach (var server in servers) ComObjectMarshaller.Release(server); }
    }

    private static IReadOnlyList<VirtualBoxHostNetworkInterface> ReadHostNetworkInterfaces<TVirtualBox, THost, TInterface, TMedium, TStatus, TInterfaceType>(
        TVirtualBox virtualBox,
        Func<TVirtualBox, (int Result, IntPtr Host)> getHost,
        Func<IntPtr, THost> createHost,
        SafeArrayGetter<THost> getNetworkInterfaces,
        BstrGetter<TInterface> getName,
        BstrGetter<TInterface> getShortName,
        BstrGetter<TInterface> getId,
        BstrGetter<TInterface> getNetworkName,
        IntGetter<TInterface> getDhcpEnabled,
        BstrGetter<TInterface> getIpAddress,
        BstrGetter<TInterface> getNetworkMask,
        IntGetter<TInterface> getIpv6Supported,
        BstrGetter<TInterface> getIpv6Address,
        UIntGetter<TInterface> getIpv6PrefixLength,
        BstrGetter<TInterface> getHardwareAddress,
        EnumGetter<TInterface, TMedium> getMediumType,
        EnumGetter<TInterface, TStatus> getStatus,
        EnumGetter<TInterface, TInterfaceType> getInterfaceType,
        IntGetter<TInterface> getWireless)
        where THost : class
        where TInterface : class
        where TMedium : struct
        where TStatus : struct
        where TInterfaceType : struct
    {
        var hostResult = getHost(virtualBox);
        if (hostResult.Host == IntPtr.Zero)
        {
            HResult.ThrowIfFailed(hostResult.Result, "IVirtualBox.Host");
            throw new InvalidOperationException("IVirtualBox.Host succeeded without returning an IHost interface.");
        }

        var host = createHost(hostResult.Host);
        try
        {
            HResult.ThrowIfFailed(hostResult.Result, "IVirtualBox.Host");
            var arrayResult = getNetworkInterfaces(host, out var arrayPointer);
            using var array = ComSafeArrayHandle.FromOwned(arrayPointer);
            HResult.ThrowIfFailed(arrayResult, "IHost.NetworkInterfaces");
            var interfaces = ComSafeArrayMarshaller.ReadInterfaceArray<TInterface>(array);
            try
            {
                var results = new List<VirtualBoxHostNetworkInterface>(interfaces.Count);
                foreach (var item in interfaces)
                {
                    results.Add(new VirtualBoxHostNetworkInterface(
                        ReadOwnedBstr(item, getName, "IHostNetworkInterface.Name"),
                        ReadOwnedBstr(item, getShortName, "IHostNetworkInterface.ShortName"),
                        ReadOwnedBstr(item, getId, "IHostNetworkInterface.Id"),
                        ReadOwnedBstr(item, getNetworkName, "IHostNetworkInterface.NetworkName"),
                        ReadBoolean(item, getDhcpEnabled, "IHostNetworkInterface.DHCPEnabled"),
                        ReadOwnedBstr(item, getIpAddress, "IHostNetworkInterface.IPAddress"),
                        ReadOwnedBstr(item, getNetworkMask, "IHostNetworkInterface.NetworkMask"),
                        ReadBoolean(item, getIpv6Supported, "IHostNetworkInterface.IPV6Supported"),
                        ReadOwnedBstr(item, getIpv6Address, "IHostNetworkInterface.IPV6Address"),
                        ReadUInt(item, getIpv6PrefixLength, "IHostNetworkInterface.IPV6NetworkMaskPrefixLength"),
                        ReadOwnedBstr(item, getHardwareAddress, "IHostNetworkInterface.HardwareAddress"),
                        (VirtualBoxHostNetworkInterfaceMediumType)ReadEnumValue(item, getMediumType, "IHostNetworkInterface.MediumType"),
                        (VirtualBoxHostNetworkInterfaceStatus)ReadEnumValue(item, getStatus, "IHostNetworkInterface.Status"),
                        (VirtualBoxHostNetworkInterfaceType)ReadEnumValue(item, getInterfaceType, "IHostNetworkInterface.InterfaceType"),
                        ReadBoolean(item, getWireless, "IHostNetworkInterface.Wireless")));
                }

                return results.AsReadOnly();
            }
            finally
            {
                foreach (var item in interfaces)
                    ComObjectMarshaller.Release(item);
            }
        }
        finally
        {
            ComObjectMarshaller.Release(host);
        }
    }

    private static int ReadEnumValue<T, TEnum>(T instance, EnumGetter<T, TEnum> getter, string operation)
        where TEnum : struct
    {
        HResult.ThrowIfFailed(getter(instance, out var value), operation);
        return Convert.ToInt32(value);
    }

    private static VirtualBoxHost ReadHost<THost>(
        InterfaceGetter getter,
        Func<IntPtr, THost> create,
        UIntGetter<THost> processorCount,
        UIntGetter<THost> processorOnlineCount,
        UIntGetter<THost> processorCoreCount,
        UIntGetter<THost> processorOnlineCoreCount,
        UIntGetter<THost> memorySize,
        UIntGetter<THost> memoryAvailable,
        BstrGetter<THost> operatingSystem,
        BstrGetter<THost> osVersion,
        LongGetter<THost> utcTime,
        SafeArrayGetter<THost>? hostDrives,
        Func<object, VirtualBoxHostPhysicalDrive>? hostDriveSnapshot,
        SafeArrayGetter<THost>? audioDevices,
        Func<object, VirtualBoxHostAudioDevice>? audioDeviceSnapshot,
        SafeArrayGetter<THost> videoInputDevices,
        Func<object, VirtualBoxHostVideoInputDevice> videoInputDeviceSnapshot,
        SafeArrayGetter<THost> dvdDrives,
        SafeArrayGetter<THost> floppyDrives,
        SafeArrayGetter<THost> nameServers,
        BstrGetter<THost> domainName,
        SafeArrayGetter<THost> searchStrings) where THost : class
    {
        HResult.ThrowIfFailed(getter(out var pointer), "IVirtualBox.Host");
        var host = create(pointer);
        try
        {
            return new VirtualBoxHost(
                ReadUInt(host, processorCount, "IHost.ProcessorCount"),
                ReadUInt(host, processorOnlineCount, "IHost.ProcessorOnlineCount"),
                ReadUInt(host, processorCoreCount, "IHost.ProcessorCoreCount"),
                ReadUInt(host, processorOnlineCoreCount, "IHost.ProcessorOnlineCoreCount"),
                ReadUInt(host, memorySize, "IHost.MemorySize"),
                ReadUInt(host, memoryAvailable, "IHost.MemoryAvailable"),
                ReadBstr(host, operatingSystem, "IHost.OperatingSystem"),
                ReadBstr(host, osVersion, "IHost.OSVersion"),
                ReadLong(host, utcTime, "IHost.UTCTime"),
                hostDrives is null
                    ? null
                    : ReadHostPhysicalDriveArray(host, hostDrives, hostDriveSnapshot ?? throw new InvalidOperationException("A host-drive snapshot reader is required when IHost.HostDrives is available."), "IHost.HostDrives"),
                audioDevices is null
                    ? null
                    : ReadHostAudioDeviceArray(host, audioDevices, audioDeviceSnapshot ?? throw new InvalidOperationException("An audio-device snapshot reader is required when IHost.AudioDevices is available."), "IHost.AudioDevices"),
                ReadHostVideoInputDeviceArray(host, videoInputDevices, videoInputDeviceSnapshot, "IHost.VideoInputDevices"),
                ReadHostDriveArray(host, dvdDrives, "IHost.DVDDrives", typeof(THost).Namespace!),
                ReadHostDriveArray(host, floppyDrives, "IHost.FloppyDrives", typeof(THost).Namespace!),
                ReadHostBstrArray(host, nameServers, "IHost.NameServers"),
                ReadBstr(host, domainName, "IHost.DomainName"),
                ReadHostBstrArray(host, searchStrings, "IHost.SearchStrings"));
        }
        finally { ComObjectMarshaller.Release(host); }
    }

    private static IReadOnlyList<VirtualBoxHostPhysicalDrive>? ReadHostPhysicalDriveArray<THost>(THost host,
        SafeArrayGetter<THost> getter, Func<object, VirtualBoxHostPhysicalDrive> snapshotFactory, string operation)
    {
        var result = getter(host, out var pointer);
        if (result == HResult.NotImplemented)
        {
            using var unavailableArray = ComSafeArrayHandle.FromOwned(pointer);
            return null;
        }

        using var array = ComSafeArrayHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(result, operation);
        var rawDrives = ComSafeArrayMarshaller.ReadInterfaceArray<object>(array);
        var pending = new List<object?>(rawDrives.Count);
        for (var index = 0; index < rawDrives.Count; index++) pending.Add(rawDrives[index]);

        var snapshots = new List<VirtualBoxHostPhysicalDrive>(pending.Count);
        try
        {
            for (var index = 0; index < pending.Count; index++)
            {
                var rawDrive = pending[index];
                if (rawDrive is null) continue;
                var snapshot = snapshotFactory(rawDrive);
                ComObjectMarshaller.Release(rawDrive);
                pending[index] = null;
                snapshots.Add(snapshot);
            }
            return snapshots.AsReadOnly();
        }
        finally
        {
            foreach (var rawDrive in pending)
                if (rawDrive is not null) ComObjectMarshaller.Release(rawDrive);
        }
    }

    private static IReadOnlyList<VirtualBoxHostDrivePartition> ReadHostDrivePartitionArray<TDrive>(TDrive drive,
        SafeArrayGetter<TDrive> getter, Func<object, VirtualBoxHostDrivePartition> snapshotFactory, string operation)
    {
        var result = getter(drive, out var pointer);
        using var array = ComSafeArrayHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(result, operation);
        var rawPartitions = ComSafeArrayMarshaller.ReadInterfaceArray<object>(array);
        var pending = new List<object?>(rawPartitions.Count);
        for (var index = 0; index < rawPartitions.Count; index++) pending.Add(rawPartitions[index]);

        var snapshots = new List<VirtualBoxHostDrivePartition>(pending.Count);
        try
        {
            for (var index = 0; index < pending.Count; index++)
            {
                var rawPartition = pending[index];
                if (rawPartition is null) continue;
                var snapshot = snapshotFactory(rawPartition);
                ComObjectMarshaller.Release(rawPartition);
                pending[index] = null;
                snapshots.Add(snapshot);
            }
            return snapshots.AsReadOnly();
        }
        finally
        {
            foreach (var rawPartition in pending)
                if (rawPartition is not null) ComObjectMarshaller.Release(rawPartition);
        }
    }

    private static VirtualBoxHostPhysicalDrive ReadHostPhysicalDrive<TDrive, TPartitioning>(
        TDrive drive, BstrGetter<TDrive> drivePath, EnumGetter<TDrive, TPartitioning> partitioningType,
        BstrGetter<TDrive> uuid, UIntGetter<TDrive> sectorSize, LongGetter<TDrive> size, BstrGetter<TDrive> model,
        SafeArrayGetter<TDrive> partitions, Func<object, VirtualBoxHostDrivePartition> partitionSnapshot)
        where TPartitioning : struct
    {
        return new VirtualBoxHostPhysicalDrive(
            ReadBstr(drive, drivePath, "IHostDrive.DrivePath"),
            (VirtualBoxHostDrivePartitioningType)ReadEnumValue(drive, partitioningType, "IHostDrive.PartitioningType"),
            ReadBstr(drive, uuid, "IHostDrive.Uuid"),
            ReadUInt(drive, sectorSize, "IHostDrive.SectorSize"),
            ReadLong(drive, size, "IHostDrive.Size"),
            ReadBstr(drive, model, "IHostDrive.Model"),
            ReadHostDrivePartitionArray(drive, partitions, partitionSnapshot, "IHostDrive.Partitions"));
    }

    private static VirtualBoxHostDrivePartition ReadHostDrivePartition<TPartition, TType>(
        TPartition partition, UIntGetter<TPartition> number, LongGetter<TPartition> size, LongGetter<TPartition> start,
        EnumGetter<TPartition, TType> type, IntGetter<TPartition> active, UIntGetter<TPartition> typeMbr,
        UIntGetter<TPartition> startCylinder, UIntGetter<TPartition> startHead, UIntGetter<TPartition> startSector,
        UIntGetter<TPartition> endCylinder, UIntGetter<TPartition> endHead, UIntGetter<TPartition> endSector,
        BstrGetter<TPartition> typeUuid, BstrGetter<TPartition> uuid, BstrGetter<TPartition> name)
        where TType : struct
    {
        return new VirtualBoxHostDrivePartition(
            ReadUInt(partition, number, "IHostDrivePartition.Number"),
            ReadLong(partition, size, "IHostDrivePartition.Size"),
            ReadLong(partition, start, "IHostDrivePartition.Start"),
            (VirtualBoxHostDrivePartitionType)ReadEnumValue(partition, type, "IHostDrivePartition.Type"),
            ReadBoolean(partition, active, "IHostDrivePartition.Active"),
            ReadUInt(partition, typeMbr, "IHostDrivePartition.TypeMBR"),
            ReadUInt(partition, startCylinder, "IHostDrivePartition.StartCylinder"),
            ReadUInt(partition, startHead, "IHostDrivePartition.StartHead"),
            ReadUInt(partition, startSector, "IHostDrivePartition.StartSector"),
            ReadUInt(partition, endCylinder, "IHostDrivePartition.EndCylinder"),
            ReadUInt(partition, endHead, "IHostDrivePartition.EndHead"),
            ReadUInt(partition, endSector, "IHostDrivePartition.EndSector"),
            ReadBstr(partition, typeUuid, "IHostDrivePartition.TypeUuid"),
            ReadBstr(partition, uuid, "IHostDrivePartition.Uuid"),
            ReadBstr(partition, name, "IHostDrivePartition.Name"));
    }

    private static VirtualBoxHostPhysicalDrive ReadHostPhysicalDrive(VirtualBox.Interop.V7_0_6.IHostDrive drive) =>
        ReadHostPhysicalDrive(drive,
            (VirtualBox.Interop.V7_0_6.IHostDrive value, out IntPtr result) => value.DrivePath(out result),
            (VirtualBox.Interop.V7_0_6.IHostDrive value, out VirtualBox.Interop.V7_0_6.PartitioningType result) => value.PartitioningType(out result),
            (VirtualBox.Interop.V7_0_6.IHostDrive value, out IntPtr result) => value.Uuid(out result),
            (VirtualBox.Interop.V7_0_6.IHostDrive value, out uint result) => value.SectorSize(out result),
            (VirtualBox.Interop.V7_0_6.IHostDrive value, out long result) => value.Size(out result),
            (VirtualBox.Interop.V7_0_6.IHostDrive value, out IntPtr result) => value.Model(out result),
            (VirtualBox.Interop.V7_0_6.IHostDrive value, out IntPtr result) => value.Partitions(out result),
            raw => ReadHostDrivePartition((VirtualBox.Interop.V7_0_6.IHostDrivePartition)raw));

    private static VirtualBoxHostPhysicalDrive ReadHostPhysicalDrive(VirtualBox.Interop.V7_1_8.IHostDrive drive) =>
        ReadHostPhysicalDrive(drive,
            (VirtualBox.Interop.V7_1_8.IHostDrive value, out IntPtr result) => value.DrivePath(out result),
            (VirtualBox.Interop.V7_1_8.IHostDrive value, out VirtualBox.Interop.V7_1_8.PartitioningType result) => value.PartitioningType(out result),
            (VirtualBox.Interop.V7_1_8.IHostDrive value, out IntPtr result) => value.Uuid(out result),
            (VirtualBox.Interop.V7_1_8.IHostDrive value, out uint result) => value.SectorSize(out result),
            (VirtualBox.Interop.V7_1_8.IHostDrive value, out long result) => value.Size(out result),
            (VirtualBox.Interop.V7_1_8.IHostDrive value, out IntPtr result) => value.Model(out result),
            (VirtualBox.Interop.V7_1_8.IHostDrive value, out IntPtr result) => value.Partitions(out result),
            raw => ReadHostDrivePartition((VirtualBox.Interop.V7_1_8.IHostDrivePartition)raw));

    private static VirtualBoxHostPhysicalDrive ReadHostPhysicalDrive(VirtualBox.Interop.V7_2_24.IHostDrive drive) =>
        ReadHostPhysicalDrive(drive,
            (VirtualBox.Interop.V7_2_24.IHostDrive value, out IntPtr result) => value.DrivePath(out result),
            (VirtualBox.Interop.V7_2_24.IHostDrive value, out VirtualBox.Interop.V7_2_24.PartitioningType result) => value.PartitioningType(out result),
            (VirtualBox.Interop.V7_2_24.IHostDrive value, out IntPtr result) => value.Uuid(out result),
            (VirtualBox.Interop.V7_2_24.IHostDrive value, out uint result) => value.SectorSize(out result),
            (VirtualBox.Interop.V7_2_24.IHostDrive value, out long result) => value.Size(out result),
            (VirtualBox.Interop.V7_2_24.IHostDrive value, out IntPtr result) => value.Model(out result),
            (VirtualBox.Interop.V7_2_24.IHostDrive value, out IntPtr result) => value.Partitions(out result),
            raw => ReadHostDrivePartition((VirtualBox.Interop.V7_2_24.IHostDrivePartition)raw));

    private static IReadOnlyList<VirtualBoxHostAudioDevice>? ReadHostAudioDeviceArray<THost>(THost host,
        SafeArrayGetter<THost> getter, Func<object, VirtualBoxHostAudioDevice> snapshotFactory, string operation)
    {
        var result = getter(host, out var pointer);
        if (result == HResult.NotImplemented)
        {
            using var unavailableArray = ComSafeArrayHandle.FromOwned(pointer);
            return null;
        }

        using var array = ComSafeArrayHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(result, operation);
        var rawDevices = ComSafeArrayMarshaller.ReadInterfaceArray<object>(array);
        var pending = new List<object?>(rawDevices.Count);
        for (var index = 0; index < rawDevices.Count; index++)
            pending.Add(rawDevices[index]);

        var snapshots = new List<VirtualBoxHostAudioDevice>(pending.Count);
        try
        {
            for (var index = 0; index < pending.Count; index++)
            {
                var rawDevice = pending[index];
                if (rawDevice is null)
                    continue;

                var snapshot = snapshotFactory(rawDevice);
                ComObjectMarshaller.Release(rawDevice);
                pending[index] = null;
                snapshots.Add(snapshot);
            }

            return snapshots.AsReadOnly();
        }
        finally
        {
            foreach (var rawDevice in pending)
            {
                if (rawDevice is not null)
                    ComObjectMarshaller.Release(rawDevice);
            }
        }
    }

    private static VirtualBoxHostDrivePartition ReadHostDrivePartition(VirtualBox.Interop.V7_0_6.IHostDrivePartition value) =>
        ReadHostDrivePartition(value,
            (VirtualBox.Interop.V7_0_6.IHostDrivePartition v, out uint r) => v.Number(out r),
            (VirtualBox.Interop.V7_0_6.IHostDrivePartition v, out long r) => v.Size(out r),
            (VirtualBox.Interop.V7_0_6.IHostDrivePartition v, out long r) => v.Start(out r),
            (VirtualBox.Interop.V7_0_6.IHostDrivePartition v, out VirtualBox.Interop.V7_0_6.PartitionType r) => v.Type(out r),
            (VirtualBox.Interop.V7_0_6.IHostDrivePartition v, out int r) => v.Active(out r),
            (VirtualBox.Interop.V7_0_6.IHostDrivePartition v, out uint r) => v.TypeMBR(out r),
            (VirtualBox.Interop.V7_0_6.IHostDrivePartition v, out uint r) => v.StartCylinder(out r),
            (VirtualBox.Interop.V7_0_6.IHostDrivePartition v, out uint r) => v.StartHead(out r),
            (VirtualBox.Interop.V7_0_6.IHostDrivePartition v, out uint r) => v.StartSector(out r),
            (VirtualBox.Interop.V7_0_6.IHostDrivePartition v, out uint r) => v.EndCylinder(out r),
            (VirtualBox.Interop.V7_0_6.IHostDrivePartition v, out uint r) => v.EndHead(out r),
            (VirtualBox.Interop.V7_0_6.IHostDrivePartition v, out uint r) => v.EndSector(out r),
            (VirtualBox.Interop.V7_0_6.IHostDrivePartition v, out IntPtr r) => v.TypeUuid(out r),
            (VirtualBox.Interop.V7_0_6.IHostDrivePartition v, out IntPtr r) => v.Uuid(out r),
            (VirtualBox.Interop.V7_0_6.IHostDrivePartition v, out IntPtr r) => v.Name(out r));

    private static VirtualBoxHostDrivePartition ReadHostDrivePartition(VirtualBox.Interop.V7_1_8.IHostDrivePartition value) =>
        ReadHostDrivePartition(value,
            (VirtualBox.Interop.V7_1_8.IHostDrivePartition v, out uint r) => v.Number(out r),
            (VirtualBox.Interop.V7_1_8.IHostDrivePartition v, out long r) => v.Size(out r),
            (VirtualBox.Interop.V7_1_8.IHostDrivePartition v, out long r) => v.Start(out r),
            (VirtualBox.Interop.V7_1_8.IHostDrivePartition v, out VirtualBox.Interop.V7_1_8.PartitionType r) => v.Type(out r),
            (VirtualBox.Interop.V7_1_8.IHostDrivePartition v, out int r) => v.Active(out r),
            (VirtualBox.Interop.V7_1_8.IHostDrivePartition v, out uint r) => v.TypeMBR(out r),
            (VirtualBox.Interop.V7_1_8.IHostDrivePartition v, out uint r) => v.StartCylinder(out r),
            (VirtualBox.Interop.V7_1_8.IHostDrivePartition v, out uint r) => v.StartHead(out r),
            (VirtualBox.Interop.V7_1_8.IHostDrivePartition v, out uint r) => v.StartSector(out r),
            (VirtualBox.Interop.V7_1_8.IHostDrivePartition v, out uint r) => v.EndCylinder(out r),
            (VirtualBox.Interop.V7_1_8.IHostDrivePartition v, out uint r) => v.EndHead(out r),
            (VirtualBox.Interop.V7_1_8.IHostDrivePartition v, out uint r) => v.EndSector(out r),
            (VirtualBox.Interop.V7_1_8.IHostDrivePartition v, out IntPtr r) => v.TypeUuid(out r),
            (VirtualBox.Interop.V7_1_8.IHostDrivePartition v, out IntPtr r) => v.Uuid(out r),
            (VirtualBox.Interop.V7_1_8.IHostDrivePartition v, out IntPtr r) => v.Name(out r));

    private static VirtualBoxHostDrivePartition ReadHostDrivePartition(VirtualBox.Interop.V7_2_24.IHostDrivePartition value) =>
        ReadHostDrivePartition(value,
            (VirtualBox.Interop.V7_2_24.IHostDrivePartition v, out uint r) => v.Number(out r),
            (VirtualBox.Interop.V7_2_24.IHostDrivePartition v, out long r) => v.Size(out r),
            (VirtualBox.Interop.V7_2_24.IHostDrivePartition v, out long r) => v.Start(out r),
            (VirtualBox.Interop.V7_2_24.IHostDrivePartition v, out VirtualBox.Interop.V7_2_24.PartitionType r) => v.Type(out r),
            (VirtualBox.Interop.V7_2_24.IHostDrivePartition v, out int r) => v.Active(out r),
            (VirtualBox.Interop.V7_2_24.IHostDrivePartition v, out uint r) => v.TypeMBR(out r),
            (VirtualBox.Interop.V7_2_24.IHostDrivePartition v, out uint r) => v.StartCylinder(out r),
            (VirtualBox.Interop.V7_2_24.IHostDrivePartition v, out uint r) => v.StartHead(out r),
            (VirtualBox.Interop.V7_2_24.IHostDrivePartition v, out uint r) => v.StartSector(out r),
            (VirtualBox.Interop.V7_2_24.IHostDrivePartition v, out uint r) => v.EndCylinder(out r),
            (VirtualBox.Interop.V7_2_24.IHostDrivePartition v, out uint r) => v.EndHead(out r),
            (VirtualBox.Interop.V7_2_24.IHostDrivePartition v, out uint r) => v.EndSector(out r),
            (VirtualBox.Interop.V7_2_24.IHostDrivePartition v, out IntPtr r) => v.TypeUuid(out r),
            (VirtualBox.Interop.V7_2_24.IHostDrivePartition v, out IntPtr r) => v.Uuid(out r),
            (VirtualBox.Interop.V7_2_24.IHostDrivePartition v, out IntPtr r) => v.Name(out r));

    private static VirtualBoxHostAudioDevice ReadHostAudioDevice<TDevice, TType, TDirection, TState>(
        TDevice device, BstrGetter<TDevice> id, BstrGetter<TDevice> name,
        EnumGetter<TDevice, TType> type, EnumGetter<TDevice, TDirection> usage,
        IntGetter<TDevice> defaultIn, IntGetter<TDevice> defaultOut, IntGetter<TDevice> isHotPlug,
        EnumGetter<TDevice, TState> state)
        where TType : struct
        where TDirection : struct
        where TState : struct
    {
        return new VirtualBoxHostAudioDevice(
            ReadBstr(device, id, "IHostAudioDevice.Id"),
            ReadBstr(device, name, "IHostAudioDevice.Name"),
            (VirtualBoxHostAudioDeviceType)ReadEnumValue(device, type, "IHostAudioDevice.Type"),
            (VirtualBoxHostAudioDirection)ReadEnumValue(device, usage, "IHostAudioDevice.Usage"),
            ReadBoolean(device, defaultIn, "IHostAudioDevice.DefaultIn"),
            ReadBoolean(device, defaultOut, "IHostAudioDevice.DefaultOut"),
            ReadBoolean(device, isHotPlug, "IHostAudioDevice.IsHotPlug"),
            (VirtualBoxHostAudioDeviceState)ReadEnumValue(device, state, "IHostAudioDevice.State"));
    }

    private static VirtualBoxHostAudioDevice ReadHostAudioDevice(VirtualBox.Interop.V7_0_6.IHostAudioDevice device) =>
        ReadHostAudioDevice(device,
            (VirtualBox.Interop.V7_0_6.IHostAudioDevice value, out IntPtr result) => value.Id(out result),
            (VirtualBox.Interop.V7_0_6.IHostAudioDevice value, out IntPtr result) => value.Name(out result),
            (VirtualBox.Interop.V7_0_6.IHostAudioDevice value, out VirtualBox.Interop.V7_0_6.AudioDeviceType result) => value.Type(out result),
            (VirtualBox.Interop.V7_0_6.IHostAudioDevice value, out VirtualBox.Interop.V7_0_6.AudioDirection result) => value.Usage(out result),
            (VirtualBox.Interop.V7_0_6.IHostAudioDevice value, out int result) => value.DefaultIn(out result),
            (VirtualBox.Interop.V7_0_6.IHostAudioDevice value, out int result) => value.DefaultOut(out result),
            (VirtualBox.Interop.V7_0_6.IHostAudioDevice value, out int result) => value.IsHotPlug(out result),
            (VirtualBox.Interop.V7_0_6.IHostAudioDevice value, out VirtualBox.Interop.V7_0_6.AudioDeviceState result) => value.State(out result));

    private static VirtualBoxHostAudioDevice ReadHostAudioDevice(VirtualBox.Interop.V7_1_8.IHostAudioDevice device) =>
        ReadHostAudioDevice(device,
            (VirtualBox.Interop.V7_1_8.IHostAudioDevice value, out IntPtr result) => value.Id(out result),
            (VirtualBox.Interop.V7_1_8.IHostAudioDevice value, out IntPtr result) => value.Name(out result),
            (VirtualBox.Interop.V7_1_8.IHostAudioDevice value, out VirtualBox.Interop.V7_1_8.AudioDeviceType result) => value.Type(out result),
            (VirtualBox.Interop.V7_1_8.IHostAudioDevice value, out VirtualBox.Interop.V7_1_8.AudioDirection result) => value.Usage(out result),
            (VirtualBox.Interop.V7_1_8.IHostAudioDevice value, out int result) => value.DefaultIn(out result),
            (VirtualBox.Interop.V7_1_8.IHostAudioDevice value, out int result) => value.DefaultOut(out result),
            (VirtualBox.Interop.V7_1_8.IHostAudioDevice value, out int result) => value.IsHotPlug(out result),
            (VirtualBox.Interop.V7_1_8.IHostAudioDevice value, out VirtualBox.Interop.V7_1_8.AudioDeviceState result) => value.State(out result));

    private static VirtualBoxHostAudioDevice ReadHostAudioDevice(VirtualBox.Interop.V7_2_24.IHostAudioDevice device) =>
        ReadHostAudioDevice(device,
            (VirtualBox.Interop.V7_2_24.IHostAudioDevice value, out IntPtr result) => value.Id(out result),
            (VirtualBox.Interop.V7_2_24.IHostAudioDevice value, out IntPtr result) => value.Name(out result),
            (VirtualBox.Interop.V7_2_24.IHostAudioDevice value, out VirtualBox.Interop.V7_2_24.AudioDeviceType result) => value.Type(out result),
            (VirtualBox.Interop.V7_2_24.IHostAudioDevice value, out VirtualBox.Interop.V7_2_24.AudioDirection result) => value.Usage(out result),
            (VirtualBox.Interop.V7_2_24.IHostAudioDevice value, out int result) => value.DefaultIn(out result),
            (VirtualBox.Interop.V7_2_24.IHostAudioDevice value, out int result) => value.DefaultOut(out result),
            (VirtualBox.Interop.V7_2_24.IHostAudioDevice value, out int result) => value.IsHotPlug(out result),
            (VirtualBox.Interop.V7_2_24.IHostAudioDevice value, out VirtualBox.Interop.V7_2_24.AudioDeviceState result) => value.State(out result));

    private static IReadOnlyList<VirtualBoxHostVideoInputDevice> ReadHostVideoInputDeviceArray<THost>(THost host,
        SafeArrayGetter<THost> getter, Func<object, VirtualBoxHostVideoInputDevice> snapshotFactory, string operation)
    {
        var result = getter(host, out var pointer);
        using var array = ComSafeArrayHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(result, operation);
        var rawDevices = ComSafeArrayMarshaller.ReadInterfaceArray<object>(array);
        var pending = new List<object?>(rawDevices.Count);
        for (var index = 0; index < rawDevices.Count; index++)
            pending.Add(rawDevices[index]);

        var snapshots = new List<VirtualBoxHostVideoInputDevice>(pending.Count);
        try
        {
            for (var index = 0; index < pending.Count; index++)
            {
                var rawDevice = pending[index];
                if (rawDevice is null)
                    continue;

                var snapshot = snapshotFactory(rawDevice);
                ComObjectMarshaller.Release(rawDevice);
                pending[index] = null;
                snapshots.Add(snapshot);
            }

            return snapshots.AsReadOnly();
        }
        finally
        {
            foreach (var rawDevice in pending)
            {
                if (rawDevice is not null)
                    ComObjectMarshaller.Release(rawDevice);
            }
        }
    }

    private static IReadOnlyList<VirtualBoxHostDrive> ReadHostDriveArray<THost>(THost host, SafeArrayGetter<THost> getter, string operation, string interopNamespace)
    {
        var result = getter(host, out var pointer);
        using var array = ComSafeArrayHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(result, operation);
        var rawMedia = ComSafeArrayMarshaller.ReadInterfaceArray<object>(array);
        var pending = new List<object?>(rawMedia.Count);
        for (var index = 0; index < rawMedia.Count; index++)
            pending.Add(rawMedia[index]);

        var snapshots = new List<VirtualBoxHostDrive>(pending.Count);
        try
        {
            for (var index = 0; index < pending.Count; index++)
            {
                var rawMedium = pending[index];
                if (rawMedium is null)
                    continue;

                var medium = new VirtualBoxMedium(rawMedium, interopNamespace, closeOnDispose: false);
                pending[index] = null;
                using (medium)
                {
                    snapshots.Add(new VirtualBoxHostDrive(
                        medium.Id,
                        medium.Location,
                        medium.Name,
                        medium.Format,
                        medium.DeviceType,
                        medium.Type,
                        medium.State,
                        medium.Size,
                        medium.LogicalSize,
                        medium.IsReadOnly));
                }
            }

            return snapshots.AsReadOnly();
        }
        finally
        {
            foreach (var rawMedium in pending)
            {
                if (rawMedium is not null)
                    ComObjectMarshaller.Release(rawMedium);
            }
        }
    }

    private static VirtualBoxHostVideoInputDevice ReadHostVideoInputDevice(VirtualBox.Interop.V6_1_4.IHostVideoInputDevice device) =>
        new VirtualBoxHostVideoInputDevice(
            ReadBstr(device, (VirtualBox.Interop.V6_1_4.IHostVideoInputDevice value, out IntPtr result) => value.Name(out result), "IHostVideoInputDevice.Name"),
            ReadBstr(device, (VirtualBox.Interop.V6_1_4.IHostVideoInputDevice value, out IntPtr result) => value.Path(out result), "IHostVideoInputDevice.Path"),
            ReadBstr(device, (VirtualBox.Interop.V6_1_4.IHostVideoInputDevice value, out IntPtr result) => value.Alias(out result), "IHostVideoInputDevice.Alias"));

    private static VirtualBoxHostVideoInputDevice ReadHostVideoInputDevice(VirtualBox.Interop.V7_0_6.IHostVideoInputDevice device) =>
        new VirtualBoxHostVideoInputDevice(
            ReadBstr(device, (VirtualBox.Interop.V7_0_6.IHostVideoInputDevice value, out IntPtr result) => value.Name(out result), "IHostVideoInputDevice.Name"),
            ReadBstr(device, (VirtualBox.Interop.V7_0_6.IHostVideoInputDevice value, out IntPtr result) => value.Path(out result), "IHostVideoInputDevice.Path"),
            ReadBstr(device, (VirtualBox.Interop.V7_0_6.IHostVideoInputDevice value, out IntPtr result) => value.Alias(out result), "IHostVideoInputDevice.Alias"));

    private static VirtualBoxHostVideoInputDevice ReadHostVideoInputDevice(VirtualBox.Interop.V7_1_8.IHostVideoInputDevice device) =>
        new VirtualBoxHostVideoInputDevice(
            ReadBstr(device, (VirtualBox.Interop.V7_1_8.IHostVideoInputDevice value, out IntPtr result) => value.Name(out result), "IHostVideoInputDevice.Name"),
            ReadBstr(device, (VirtualBox.Interop.V7_1_8.IHostVideoInputDevice value, out IntPtr result) => value.Path(out result), "IHostVideoInputDevice.Path"),
            ReadBstr(device, (VirtualBox.Interop.V7_1_8.IHostVideoInputDevice value, out IntPtr result) => value.Alias(out result), "IHostVideoInputDevice.Alias"));

    private static VirtualBoxHostVideoInputDevice ReadHostVideoInputDevice(VirtualBox.Interop.V7_2_24.IHostVideoInputDevice device) =>
        new VirtualBoxHostVideoInputDevice(
            ReadBstr(device, (VirtualBox.Interop.V7_2_24.IHostVideoInputDevice value, out IntPtr result) => value.Name(out result), "IHostVideoInputDevice.Name"),
            ReadBstr(device, (VirtualBox.Interop.V7_2_24.IHostVideoInputDevice value, out IntPtr result) => value.Path(out result), "IHostVideoInputDevice.Path"),
            ReadBstr(device, (VirtualBox.Interop.V7_2_24.IHostVideoInputDevice value, out IntPtr result) => value.Alias(out result), "IHostVideoInputDevice.Alias"));

    private static IReadOnlyList<string> ReadHostBstrArray<THost>(THost host, SafeArrayGetter<THost> getter, string operation)
    {
        var result = getter(host, out var pointer);
        using var array = ComSafeArrayHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(result, operation);
        return ComSafeArrayMarshaller.ReadBstrArray(array);
    }

    private static IReadOnlyList<VirtualBoxGuestOSType> ReadGuestOsTypes<TPlatform, TGuestOs>(
        TPlatform platform,
        SafeArrayGetter<TPlatform> getGuestOsTypes,
        Func<TGuestOs, VirtualBoxGuestOSType> readGuestOsType)
        where TPlatform : class
        where TGuestOs : class
    {
        var resultCode = getGuestOsTypes(platform, out var pointer);
        using var array = ComSafeArrayHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(resultCode, "IPlatformProperties.SupportedGuestOSTypes");
        var guestOsTypes = ComSafeArrayMarshaller.ReadInterfaceArray<TGuestOs>(array);
        try
        {
            var snapshots = new List<VirtualBoxGuestOSType>(guestOsTypes.Count);
            foreach (var guestOsType in guestOsTypes)
                snapshots.Add(readGuestOsType(guestOsType));
            return snapshots.AsReadOnly();
        }
        finally
        {
            foreach (var guestOsType in guestOsTypes)
                ComObjectMarshaller.Release(guestOsType);
        }
    }

    private static VirtualBoxGuestOSType ReadGuestOsType(VirtualBox.Interop.V7_1_8.IGuestOSType guestOsType) =>
        new VirtualBoxGuestOSType(
            ReadBstr(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out IntPtr result) => item.FamilyId(out result), "IGuestOSType.FamilyId"),
            ReadBstr(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out IntPtr result) => item.FamilyDescription(out result), "IGuestOSType.FamilyDescription"),
            ReadBstr(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out IntPtr result) => item.Id(out result), "IGuestOSType.Id"),
            ReadBstr(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out IntPtr result) => item.Subtype(out result), "IGuestOSType.Subtype"),
            ReadBstr(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out IntPtr result) => item.Description(out result), "IGuestOSType.Description"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.Is64Bit(out result), "IGuestOSType.Is64Bit"),
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out VirtualBox.Interop.V7_1_8.PlatformArchitecture result) => item.PlatformArchitecture(out result), "IGuestOSType.PlatformArchitecture").ToString()!,
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.RecommendedIOAPIC(out result), "IGuestOSType.RecommendedIOAPIC"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.RecommendedVirtEx(out result), "IGuestOSType.RecommendedVirtEx"),
            ReadUInt(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out uint result) => item.RecommendedRAM(out result), "IGuestOSType.RecommendedRAM"),
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out VirtualBox.Interop.V7_1_8.GraphicsControllerType result) => item.RecommendedGraphicsController(out result), "IGuestOSType.RecommendedGraphicsController").ToString()!,
            ReadUInt(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out uint result) => item.RecommendedVRAM(out result), "IGuestOSType.RecommendedVRAM"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.Recommended2DVideoAcceleration(out result), "IGuestOSType.Recommended2DVideoAcceleration"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.Recommended3DAcceleration(out result), "IGuestOSType.Recommended3DAcceleration"),
            ReadLong(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out long result) => item.RecommendedHDD(out result), "IGuestOSType.RecommendedHDD"),
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out VirtualBox.Interop.V7_1_8.NetworkAdapterType result) => item.AdapterType(out result), "IGuestOSType.AdapterType").ToString()!,
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.RecommendedPAE(out result), "IGuestOSType.RecommendedPAE"),
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out VirtualBox.Interop.V7_1_8.StorageControllerType result) => item.RecommendedDVDStorageController(out result), "IGuestOSType.RecommendedDVDStorageController").ToString()!,
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out VirtualBox.Interop.V7_1_8.StorageBus result) => item.RecommendedDVDStorageBus(out result), "IGuestOSType.RecommendedDVDStorageBus").ToString()!,
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out VirtualBox.Interop.V7_1_8.StorageControllerType result) => item.RecommendedHDStorageController(out result), "IGuestOSType.RecommendedHDStorageController").ToString()!,
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out VirtualBox.Interop.V7_1_8.StorageBus result) => item.RecommendedHDStorageBus(out result), "IGuestOSType.RecommendedHDStorageBus").ToString()!,
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out VirtualBox.Interop.V7_1_8.FirmwareType result) => item.RecommendedFirmware(out result), "IGuestOSType.RecommendedFirmware").ToString()!,
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.RecommendedUSBHID(out result), "IGuestOSType.RecommendedUSBHID"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.RecommendedHPET(out result), "IGuestOSType.RecommendedHPET"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.RecommendedUSBTablet(out result), "IGuestOSType.RecommendedUSBTablet"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.RecommendedRTCUseUTC(out result), "IGuestOSType.RecommendedRTCUseUTC"),
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out VirtualBox.Interop.V7_1_8.ChipsetType result) => item.RecommendedChipset(out result), "IGuestOSType.RecommendedChipset").ToString()!,
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out VirtualBox.Interop.V7_1_8.IommuType result) => item.RecommendedIommuType(out result), "IGuestOSType.RecommendedIommuType").ToString()!,
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out VirtualBox.Interop.V7_1_8.AudioControllerType result) => item.RecommendedAudioController(out result), "IGuestOSType.RecommendedAudioController").ToString()!,
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out VirtualBox.Interop.V7_1_8.AudioCodecType result) => item.RecommendedAudioCodec(out result), "IGuestOSType.RecommendedAudioCodec").ToString()!,
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.RecommendedFloppy(out result), "IGuestOSType.RecommendedFloppy"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.RecommendedUSB(out result), "IGuestOSType.RecommendedUSB"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.RecommendedUSB3(out result), "IGuestOSType.RecommendedUSB3"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.RecommendedTFReset(out result), "IGuestOSType.RecommendedTFReset"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.RecommendedX2APIC(out result), "IGuestOSType.RecommendedX2APIC"),
            ReadUInt(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out uint result) => item.RecommendedCPUCount(out result), "IGuestOSType.RecommendedCPUCount"),
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out VirtualBox.Interop.V7_1_8.TpmType result) => item.RecommendedTpmType(out result), "IGuestOSType.RecommendedTpmType").ToString()!,
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.RecommendedSecureBoot(out result), "IGuestOSType.RecommendedSecureBoot"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out int result) => item.RecommendedWDDMGraphics(out result), "IGuestOSType.RecommendedWDDMGraphics"),
            ReadBstr(guestOsType, (VirtualBox.Interop.V7_1_8.IGuestOSType item, out IntPtr result) => item.GuestAdditionsInstallPackageName(out result), "IGuestOSType.GuestAdditionsInstallPackageName")
        );

    private static VirtualBoxGuestOSType ReadGuestOsType(VirtualBox.Interop.V7_2_24.IGuestOSType guestOsType) =>
        new VirtualBoxGuestOSType(
            ReadBstr(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out IntPtr result) => item.FamilyId(out result), "IGuestOSType.FamilyId"),
            ReadBstr(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out IntPtr result) => item.FamilyDescription(out result), "IGuestOSType.FamilyDescription"),
            ReadBstr(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out IntPtr result) => item.Id(out result), "IGuestOSType.Id"),
            ReadBstr(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out IntPtr result) => item.Subtype(out result), "IGuestOSType.Subtype"),
            ReadBstr(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out IntPtr result) => item.Description(out result), "IGuestOSType.Description"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.Is64Bit(out result), "IGuestOSType.Is64Bit"),
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out VirtualBox.Interop.V7_2_24.PlatformArchitecture result) => item.PlatformArchitecture(out result), "IGuestOSType.PlatformArchitecture").ToString()!,
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.RecommendedIOAPIC(out result), "IGuestOSType.RecommendedIOAPIC"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.RecommendedVirtEx(out result), "IGuestOSType.RecommendedVirtEx"),
            ReadUInt(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out uint result) => item.RecommendedRAM(out result), "IGuestOSType.RecommendedRAM"),
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out VirtualBox.Interop.V7_2_24.GraphicsControllerType result) => item.RecommendedGraphicsController(out result), "IGuestOSType.RecommendedGraphicsController").ToString()!,
            ReadUInt(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out uint result) => item.RecommendedVRAM(out result), "IGuestOSType.RecommendedVRAM"),
            null,
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.Recommended3DAcceleration(out result), "IGuestOSType.Recommended3DAcceleration"),
            ReadLong(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out long result) => item.RecommendedHDD(out result), "IGuestOSType.RecommendedHDD"),
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out VirtualBox.Interop.V7_2_24.NetworkAdapterType result) => item.AdapterType(out result), "IGuestOSType.AdapterType").ToString()!,
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.RecommendedPAE(out result), "IGuestOSType.RecommendedPAE"),
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out VirtualBox.Interop.V7_2_24.StorageControllerType result) => item.RecommendedDVDStorageController(out result), "IGuestOSType.RecommendedDVDStorageController").ToString()!,
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out VirtualBox.Interop.V7_2_24.StorageBus result) => item.RecommendedDVDStorageBus(out result), "IGuestOSType.RecommendedDVDStorageBus").ToString()!,
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out VirtualBox.Interop.V7_2_24.StorageControllerType result) => item.RecommendedHDStorageController(out result), "IGuestOSType.RecommendedHDStorageController").ToString()!,
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out VirtualBox.Interop.V7_2_24.StorageBus result) => item.RecommendedHDStorageBus(out result), "IGuestOSType.RecommendedHDStorageBus").ToString()!,
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out VirtualBox.Interop.V7_2_24.FirmwareType result) => item.RecommendedFirmware(out result), "IGuestOSType.RecommendedFirmware").ToString()!,
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.RecommendedUSBHID(out result), "IGuestOSType.RecommendedUSBHID"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.RecommendedHPET(out result), "IGuestOSType.RecommendedHPET"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.RecommendedUSBTablet(out result), "IGuestOSType.RecommendedUSBTablet"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.RecommendedRTCUseUTC(out result), "IGuestOSType.RecommendedRTCUseUTC"),
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out VirtualBox.Interop.V7_2_24.ChipsetType result) => item.RecommendedChipset(out result), "IGuestOSType.RecommendedChipset").ToString()!,
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out VirtualBox.Interop.V7_2_24.IommuType result) => item.RecommendedIommuType(out result), "IGuestOSType.RecommendedIommuType").ToString()!,
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out VirtualBox.Interop.V7_2_24.AudioControllerType result) => item.RecommendedAudioController(out result), "IGuestOSType.RecommendedAudioController").ToString()!,
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out VirtualBox.Interop.V7_2_24.AudioCodecType result) => item.RecommendedAudioCodec(out result), "IGuestOSType.RecommendedAudioCodec").ToString()!,
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.RecommendedFloppy(out result), "IGuestOSType.RecommendedFloppy"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.RecommendedUSB(out result), "IGuestOSType.RecommendedUSB"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.RecommendedUSB3(out result), "IGuestOSType.RecommendedUSB3"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.RecommendedTFReset(out result), "IGuestOSType.RecommendedTFReset"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.RecommendedX2APIC(out result), "IGuestOSType.RecommendedX2APIC"),
            ReadUInt(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out uint result) => item.RecommendedCPUCount(out result), "IGuestOSType.RecommendedCPUCount"),
            ReadEnum(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out VirtualBox.Interop.V7_2_24.TpmType result) => item.RecommendedTpmType(out result), "IGuestOSType.RecommendedTpmType").ToString()!,
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.RecommendedSecureBoot(out result), "IGuestOSType.RecommendedSecureBoot"),
            ReadBoolean(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out int result) => item.RecommendedWDDMGraphics(out result), "IGuestOSType.RecommendedWDDMGraphics"),
            ReadBstr(guestOsType, (VirtualBox.Interop.V7_2_24.IGuestOSType item, out IntPtr result) => item.GuestAdditionsInstallPackageName(out result), "IGuestOSType.GuestAdditionsInstallPackageName")
        );

    private static VirtualBoxPlatformProperties ReadPlatformProperties<TSystem, TPlatform>(
        TSystem system,
        InterfaceGetter<TSystem> platformGetter,
        Func<IntPtr, TPlatform> createPlatform,
        IntGetter<TPlatform> rawModeSupported,
        IntGetter<TPlatform> exclusiveHwVirt,
        UIntGetter<TPlatform> serialPortCount,
        UIntGetter<TPlatform> parallelPortCount,
        UIntGetter<TPlatform> maxBootPosition,
        SafeArrayGetter<TPlatform> supportedParavirtProviders,
        Type supportedParavirtProvidersType,
        SafeArrayGetter<TPlatform> supportedFirmwareTypes,
        Type supportedFirmwareTypesType,
        SafeArrayGetter<TPlatform> supportedGfxControllerTypes,
        Type supportedGfxControllerTypesType,
        SafeArrayGetter<TPlatform> supportedNetAdpPromiscModePols,
        Type supportedNetAdpPromiscModePolsType,
        SafeArrayGetter<TPlatform> supportedNetworkAdapterTypes,
        Type supportedNetworkAdapterTypesType,
        SafeArrayGetter<TPlatform> supportedUartTypes,
        Type supportedUartTypesType,
        SafeArrayGetter<TPlatform> supportedUsbControllerTypes,
        Type supportedUsbControllerTypesType,
        SafeArrayGetter<TPlatform> supportedAudioControllerTypes,
        Type supportedAudioControllerTypesType,
        SafeArrayGetter<TPlatform> supportedBootDevices,
        Type supportedBootDevicesType,
        SafeArrayGetter<TPlatform> supportedStorageBuses,
        Type supportedStorageBusesType,
        SafeArrayGetter<TPlatform> supportedStorageControllerTypes,
        Type supportedStorageControllerTypesType,
        SafeArrayGetter<TPlatform> supportedChipsetTypes,
        Type supportedChipsetTypesType,
        SafeArrayGetter<TPlatform> supportedIommuTypes,
        Type supportedIommuTypesType,
        SafeArrayGetter<TPlatform> supportedTpmTypes,
        Type supportedTpmTypesType,
        Func<TPlatform, IReadOnlyList<VirtualBoxGuestOSType>> guestOsTypesReader
    ) where TSystem : class where TPlatform : class
    {
        var resultCode = platformGetter(system, out var pointer);
        try
        {
            HResult.ThrowIfFailed(resultCode, "ISystemProperties.Platform");
            var ownedPointer = pointer;
            pointer = IntPtr.Zero;
            var platform = createPlatform(ownedPointer);
            try
            {
                return new VirtualBoxPlatformProperties(
                    ReadBoolean(platform, rawModeSupported, "IPlatformProperties.RawModeSupported"),
                    ReadBoolean(platform, exclusiveHwVirt, "IPlatformProperties.ExclusiveHwVirt"),
                    ReadUInt(platform, serialPortCount, "IPlatformProperties.SerialPortCount"),
                    ReadUInt(platform, parallelPortCount, "IPlatformProperties.ParallelPortCount"),
                    ReadUInt(platform, maxBootPosition, "IPlatformProperties.MaxBootPosition"),
                    ReadEnumArray(platform, supportedParavirtProviders, supportedParavirtProvidersType, "IPlatformProperties.SupportedParavirtProviders"),
                    ReadEnumArray(platform, supportedFirmwareTypes, supportedFirmwareTypesType, "IPlatformProperties.SupportedFirmwareTypes"),
                    ReadEnumArray(platform, supportedGfxControllerTypes, supportedGfxControllerTypesType, "IPlatformProperties.SupportedGfxControllerTypes"),
                    ReadEnumArray(platform, supportedNetAdpPromiscModePols, supportedNetAdpPromiscModePolsType, "IPlatformProperties.SupportedNetAdpPromiscModePols"),
                    ReadEnumArray(platform, supportedNetworkAdapterTypes, supportedNetworkAdapterTypesType, "IPlatformProperties.SupportedNetworkAdapterTypes"),
                    ReadEnumArray(platform, supportedUartTypes, supportedUartTypesType, "IPlatformProperties.SupportedUartTypes"),
                    ReadEnumArray(platform, supportedUsbControllerTypes, supportedUsbControllerTypesType, "IPlatformProperties.SupportedUSBControllerTypes"),
                    ReadEnumArray(platform, supportedAudioControllerTypes, supportedAudioControllerTypesType, "IPlatformProperties.SupportedAudioControllerTypes"),
                    ReadEnumArray(platform, supportedBootDevices, supportedBootDevicesType, "IPlatformProperties.SupportedBootDevices"),
                    ReadEnumArray(platform, supportedStorageBuses, supportedStorageBusesType, "IPlatformProperties.SupportedStorageBuses"),
                    ReadEnumArray(platform, supportedStorageControllerTypes, supportedStorageControllerTypesType, "IPlatformProperties.SupportedStorageControllerTypes"),
                    ReadEnumArray(platform, supportedChipsetTypes, supportedChipsetTypesType, "IPlatformProperties.SupportedChipsetTypes"),
                    ReadEnumArray(platform, supportedIommuTypes, supportedIommuTypesType, "IPlatformProperties.SupportedIommuTypes"),
                    ReadEnumArray(platform, supportedTpmTypes, supportedTpmTypesType, "IPlatformProperties.SupportedTpmTypes"),
                    guestOsTypesReader(platform)
                );
            }
            finally
            {
                ComObjectMarshaller.Release(platform);
            }
        }
        finally
        {
            if (pointer != IntPtr.Zero)
                Marshal.Release(pointer);
        }
    }

    private static VirtualBoxSystemPropertiesLegacySnapshot ReadLegacySystemProperties<TProperties>(
        TProperties properties,
        IntGetter<TProperties> rawModeSupported,
        IntGetter<TProperties> exclusiveHwVirt,
        UIntGetter<TProperties> serialPortCount,
        UIntGetter<TProperties> parallelPortCount,
        UIntGetter<TProperties> maxBootPosition,
        SafeArrayGetter<TProperties> supportedFirmwareTypes,
        Type firmwareType,
        SafeArrayGetter<TProperties> supportedUartTypes,
        Type uartType,
        SafeArrayGetter<TProperties> supportedUsbControllerTypes,
        Type usbControllerType,
        SafeArrayGetter<TProperties> supportedAudioControllerTypes,
        Type audioControllerType,
        SafeArrayGetter<TProperties> supportedStorageBuses,
        Type storageBusType,
        SafeArrayGetter<TProperties> supportedStorageControllerTypes,
        Type storageControllerType,
        SafeArrayGetter<TProperties> supportedChipsetTypes,
        Type chipsetType,
        SafeArrayGetter<TProperties>? supportedIommuTypes,
        Type? iommuType,
        SafeArrayGetter<TProperties>? supportedTpmTypes,
        Type? tpmType)
        where TProperties : class
    {
        return new VirtualBoxSystemPropertiesLegacySnapshot(
            ReadBoolean(properties, rawModeSupported, "ISystemProperties.RawModeSupported"),
            ReadBoolean(properties, exclusiveHwVirt, "ISystemProperties.ExclusiveHwVirt"),
            ReadUInt(properties, serialPortCount, "ISystemProperties.SerialPortCount"),
            ReadUInt(properties, parallelPortCount, "ISystemProperties.ParallelPortCount"),
            ReadUInt(properties, maxBootPosition, "ISystemProperties.MaxBootPosition"),
            ReadEnumArray(properties, supportedFirmwareTypes, firmwareType, "ISystemProperties.SupportedFirmwareTypes"),
            ReadEnumArray(properties, supportedUartTypes, uartType, "ISystemProperties.SupportedUartTypes"),
            ReadEnumArray(properties, supportedUsbControllerTypes, usbControllerType, "ISystemProperties.SupportedUSBControllerTypes"),
            ReadEnumArray(properties, supportedAudioControllerTypes, audioControllerType, "ISystemProperties.SupportedAudioControllerTypes"),
            ReadEnumArray(properties, supportedStorageBuses, storageBusType, "ISystemProperties.SupportedStorageBuses"),
            ReadEnumArray(properties, supportedStorageControllerTypes, storageControllerType, "ISystemProperties.SupportedStorageControllerTypes"),
            ReadEnumArray(properties, supportedChipsetTypes, chipsetType, "ISystemProperties.SupportedChipsetTypes"),
            supportedIommuTypes is null || iommuType is null ? null : ReadEnumArray(properties, supportedIommuTypes, iommuType, "ISystemProperties.SupportedIommuTypes"),
            supportedTpmTypes is null || tpmType is null ? null : ReadEnumArray(properties, supportedTpmTypes, tpmType, "ISystemProperties.SupportedTpmTypes"));
    }

    private static IReadOnlyList<VirtualBoxMediumFormat> ReadMediumFormats<TProperties, TMediumFormat>(
        TProperties properties,
        InterfaceGetter<TProperties> mediumFormats,
        Func<TMediumFormat, VirtualBoxMediumFormat> readMediumFormat)
        where TProperties : class
        where TMediumFormat : class
    {
        var resultCode = mediumFormats(properties, out var pointer);
        using var array = ComSafeArrayHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(resultCode, "ISystemProperties.MediumFormats");
        var formats = ComSafeArrayMarshaller.ReadInterfaceArray<TMediumFormat>(array);
        try
        {
            var snapshots = new List<VirtualBoxMediumFormat>(formats.Count);
            foreach (var format in formats)
                snapshots.Add(readMediumFormat(format));
            return snapshots.AsReadOnly();
        }
        finally
        {
            foreach (var format in formats)
                ComObjectMarshaller.Release(format);
        }
    }

    private static VirtualBoxMediumFormat ReadMediumFormat(VirtualBox.Interop.V6_1_4.IMediumFormat format) =>
        ReadMediumFormat(format,
            (VirtualBox.Interop.V6_1_4.IMediumFormat item, out IntPtr result) => item.Id(out result),
            (VirtualBox.Interop.V6_1_4.IMediumFormat item, out IntPtr result) => item.Name(out result),
            (VirtualBox.Interop.V6_1_4.IMediumFormat item, out IntPtr result) => item.Capabilities(out result),
            typeof(VirtualBox.Interop.V6_1_4.MediumFormatCapabilities));

    private static VirtualBoxMediumFormat ReadMediumFormat(VirtualBox.Interop.V7_0_6.IMediumFormat format) =>
        ReadMediumFormat(format,
            (VirtualBox.Interop.V7_0_6.IMediumFormat item, out IntPtr result) => item.Id(out result),
            (VirtualBox.Interop.V7_0_6.IMediumFormat item, out IntPtr result) => item.Name(out result),
            (VirtualBox.Interop.V7_0_6.IMediumFormat item, out IntPtr result) => item.Capabilities(out result),
            typeof(VirtualBox.Interop.V7_0_6.MediumFormatCapabilities));

    private static VirtualBoxMediumFormat ReadMediumFormat(VirtualBox.Interop.V7_1_8.IMediumFormat format) =>
        ReadMediumFormat(format,
            (VirtualBox.Interop.V7_1_8.IMediumFormat item, out IntPtr result) => item.Id(out result),
            (VirtualBox.Interop.V7_1_8.IMediumFormat item, out IntPtr result) => item.Name(out result),
            (VirtualBox.Interop.V7_1_8.IMediumFormat item, out IntPtr result) => item.Capabilities(out result),
            typeof(VirtualBox.Interop.V7_1_8.MediumFormatCapabilities));

    private static VirtualBoxMediumFormat ReadMediumFormat(VirtualBox.Interop.V7_2_24.IMediumFormat format) =>
        ReadMediumFormat(format,
            (VirtualBox.Interop.V7_2_24.IMediumFormat item, out IntPtr result) => item.Id(out result),
            (VirtualBox.Interop.V7_2_24.IMediumFormat item, out IntPtr result) => item.Name(out result),
            (VirtualBox.Interop.V7_2_24.IMediumFormat item, out IntPtr result) => item.Capabilities(out result),
            typeof(VirtualBox.Interop.V7_2_24.MediumFormatCapabilities));

    private static VirtualBoxMediumFormat ReadMediumFormat<TMediumFormat>(
        TMediumFormat format,
        BstrGetter<TMediumFormat> id,
        BstrGetter<TMediumFormat> name,
        SafeArrayGetter<TMediumFormat> capabilities,
        Type capabilitiesType)
        where TMediumFormat : class =>
        new VirtualBoxMediumFormat(
            ReadBstr(format, id, "IMediumFormat.Id"),
            ReadBstr(format, name, "IMediumFormat.Name"),
            ReadEnumArray(format, capabilities, capabilitiesType, "IMediumFormat.Capabilities"));

    private static VirtualBoxSystemPropertiesAdditionalLists ReadAdditionalSystemProperties<TProperties, TMediumFormat>(
        TProperties properties,
        SafeArrayGetter<TProperties> screenShotFormats,
        Type bitmapFormatType,
        SafeArrayGetter<TProperties> supportedRecordingVideoScalingModes,
        Type recordingVideoScalingType,
        SafeArrayGetter<TProperties> supportedRecordingVideoRateControlModes,
        Type recordingVideoRateControlType,
        SafeArrayGetter<TProperties>? supportedRecordingAudioRateControlModes,
        Type? recordingAudioRateControlType,
        SafeArrayGetter<TProperties>? supportedGraphicsControllerTypes,
        Type? graphicsControllerType,
        SafeArrayGetter<TProperties> supportedCloneOptions,
        Type cloneOptionsType,
        SafeArrayGetter<TProperties> supportedAutostopTypes,
        Type autostopType,
        SafeArrayGetter<TProperties> supportedVMProcPriorities,
        Type vmProcPriorityType,
        SafeArrayGetter<TProperties> supportedPortModes,
        Type portModeType,
        SafeArrayGetter<TProperties> supportedAudioDriverTypes,
        Type audioDriverType,
        InterfaceGetter<TProperties> mediumFormats,
        Func<TMediumFormat, VirtualBoxMediumFormat> readMediumFormat)
        where TProperties : class
        where TMediumFormat : class
    {
        return new VirtualBoxSystemPropertiesAdditionalLists(
            ReadEnumArray(properties, screenShotFormats, bitmapFormatType, "ISystemProperties.ScreenShotFormats"),
            ReadEnumArray(properties, supportedRecordingVideoScalingModes, recordingVideoScalingType, "ISystemProperties.SupportedRecordingVideoScalingModes"),
            ReadEnumArray(properties, supportedRecordingVideoRateControlModes, recordingVideoRateControlType, "ISystemProperties.SupportedRecordingVideoRateControlModes"),
            supportedRecordingAudioRateControlModes is null || recordingAudioRateControlType is null ? null : ReadEnumArray(properties, supportedRecordingAudioRateControlModes, recordingAudioRateControlType, "ISystemProperties.SupportedRecordingAudioRateControlModes"),
            supportedGraphicsControllerTypes is null || graphicsControllerType is null ? null : ReadEnumArray(properties, supportedGraphicsControllerTypes, graphicsControllerType, "ISystemProperties.SupportedGraphicsControllerTypes"),
            ReadEnumArray(properties, supportedCloneOptions, cloneOptionsType, "ISystemProperties.SupportedCloneOptions"),
            ReadEnumArray(properties, supportedAutostopTypes, autostopType, "ISystemProperties.SupportedAutostopTypes"),
            ReadEnumArray(properties, supportedVMProcPriorities, vmProcPriorityType, "ISystemProperties.SupportedVMProcPriorities"),
            ReadEnumArray(properties, supportedPortModes, portModeType, "ISystemProperties.SupportedPortModes"),
            ReadEnumArray(properties, supportedAudioDriverTypes, audioDriverType, "ISystemProperties.SupportedAudioDriverTypes"),
            ReadMediumFormats(properties, mediumFormats, readMediumFormat));
    }

    private static VirtualBoxSystemProperties ReadSystemProperties<TProperties, TAudioDriver, TProxyMode>(
        InterfaceGetter getter,
        Func<IntPtr, TProperties> create,
        UIntGetter<TProperties> minGuestRam,
        UIntGetter<TProperties> maxGuestRam,
        UIntGetter<TProperties> minGuestVram,
        UIntGetter<TProperties> maxGuestVram,
        LongGetter<TProperties> infoVDSize,
        LongGetter<TProperties> freeDiskSpaceWarning,
        UIntGetter<TProperties> freeDiskSpacePercentWarning,
        LongGetter<TProperties> freeDiskSpaceError,
        UIntGetter<TProperties> freeDiskSpacePercentError,
        UIntGetter<TProperties> logHistoryCount,
        UIntGetter<TProperties> minGuestCpuCount,
        UIntGetter<TProperties> maxGuestCpuCount,
        UIntGetter<TProperties> maxGuestMonitors,
        BstrGetter<TProperties> defaultMachineFolder,
        BstrGetter<TProperties> defaultHardDiskFormat,
        BstrGetter<TProperties> loggingLevel,
        BstrGetter<TProperties> vrdeAuthLibrary,
        BstrGetter<TProperties> webServiceAuthLibrary,
        BstrGetter<TProperties> defaultVrdeExtPack,
        BstrGetter<TProperties> autostartDatabasePath,
        BstrGetter<TProperties> defaultAdditionsIso,
        BstrGetter<TProperties> defaultFrontend,
        BstrGetter<TProperties> proxyUrl,
        EnumGetter<TProperties, TAudioDriver> defaultAudioDriver,
        EnumGetter<TProperties, TProxyMode> proxyMode,
        BstrGetter<TProperties>? defaultCryptoExtPack,
        BstrGetter<TProperties>? languageId,
        SafeArrayGetter<TProperties> supportedClipboardModes,
        SafeArrayGetter<TProperties> supportedDnDModes,
        Type clipboardModeType,
        Type dndModeType,
        SafeArrayGetter<TProperties>? supportedPlatformArchitectures,
        Type? platformArchitectureType,
        SafeArrayGetter<TProperties> supportedPointingHidTypes,
        Type pointingHidType,
        SafeArrayGetter<TProperties> supportedKeyboardHidTypes,
        Type keyboardHidType,
        SafeArrayGetter<TProperties> supportedVfsTypes,
        Type vfsType,
        SafeArrayGetter<TProperties> supportedImportOptions,
        Type importOptionsType,
        SafeArrayGetter<TProperties> supportedExportOptions,
        Type exportOptionsType,
        SafeArrayGetter<TProperties> supportedRecordingAudioCodecs,
        Type recordingAudioCodecType,
        SafeArrayGetter<TProperties> supportedRecordingVideoCodecs,
        Type recordingVideoCodecType,
        SafeArrayGetter<TProperties>? supportedRecordingFeatures,
        Type? recordingFeatureType,
        SafeArrayGetter<TProperties>? supportedGraphicsFeatures,
        Type? graphicsFeatureType,
        SafeArrayGetter<TProperties>? supportedParavirtProviders,
        Type? paravirtProviderType,
        SafeArrayGetter<TProperties>? supportedNetworkAdapterTypes,
        Type? networkAdapterType,
        SafeArrayGetter<TProperties> supportedNetworkAttachmentTypes,
        Type networkAttachmentType,
        Func<TProperties, VirtualBoxPlatformProperties?>? platformPropertiesReader,
        Func<TProperties, VirtualBoxSystemPropertiesLegacySnapshot?>? legacyPropertiesReader,
        Func<TProperties, VirtualBoxSystemPropertiesAdditionalLists?>? additionalListsReader) where TProperties : class
    {
        HResult.ThrowIfFailed(getter(out var pointer), "IVirtualBox.SystemProperties");
        var properties = create(pointer);
        try
        {
            return new VirtualBoxSystemProperties(
                ReadUInt(properties, minGuestRam, "ISystemProperties.MinGuestRAM"),
                ReadUInt(properties, maxGuestRam, "ISystemProperties.MaxGuestRAM"),
                ReadUInt(properties, minGuestVram, "ISystemProperties.MinGuestVRAM"),
                ReadUInt(properties, maxGuestVram, "ISystemProperties.MaxGuestVRAM"),
                ReadLong(properties, infoVDSize, "ISystemProperties.InfoVDSize"),
                MachineRuntimeOperations.ReadOptionalInt64(() => { var result = freeDiskSpaceWarning(properties, out var value); return (result, value); }, "ISystemProperties.FreeDiskSpaceWarning"),
                MachineRuntimeOperations.ReadOptionalUInt32(() => { var result = freeDiskSpacePercentWarning(properties, out var value); return (result, value); }, "ISystemProperties.FreeDiskSpacePercentWarning"),
                MachineRuntimeOperations.ReadOptionalInt64(() => { var result = freeDiskSpaceError(properties, out var value); return (result, value); }, "ISystemProperties.FreeDiskSpaceError"),
                MachineRuntimeOperations.ReadOptionalUInt32(() => { var result = freeDiskSpacePercentError(properties, out var value); return (result, value); }, "ISystemProperties.FreeDiskSpacePercentError"),
                ReadUInt(properties, logHistoryCount, "ISystemProperties.LogHistoryCount"),
                ReadUInt(properties, minGuestCpuCount, "ISystemProperties.MinGuestCPUCount"),
                ReadUInt(properties, maxGuestCpuCount, "ISystemProperties.MaxGuestCPUCount"),
                ReadUInt(properties, maxGuestMonitors, "ISystemProperties.MaxGuestMonitors"),
                ReadBstr(properties, defaultMachineFolder, "ISystemProperties.DefaultMachineFolder"),
                ReadBstr(properties, defaultHardDiskFormat, "ISystemProperties.DefaultHardDiskFormat"),
                ReadBstr(properties, loggingLevel, "ISystemProperties.LoggingLevel"),
                ReadBstr(properties, vrdeAuthLibrary, "ISystemProperties.VRDEAuthLibrary"),
                ReadBstr(properties, webServiceAuthLibrary, "ISystemProperties.WebServiceAuthLibrary"),
                ReadBstr(properties, defaultVrdeExtPack, "ISystemProperties.DefaultVRDEExtPack"),
                ReadBstr(properties, autostartDatabasePath, "ISystemProperties.AutostartDatabasePath"),
                ReadBstr(properties, defaultAdditionsIso, "ISystemProperties.DefaultAdditionsISO"),
                ReadBstr(properties, defaultFrontend, "ISystemProperties.DefaultFrontend"),
                ReadBstr(properties, proxyUrl, "ISystemProperties.ProxyURL"),
                ReadEnum(properties, defaultAudioDriver, "ISystemProperties.DefaultAudioDriver").ToString()!,
                ReadEnum(properties, proxyMode, "ISystemProperties.ProxyMode").ToString()!,
                defaultCryptoExtPack is null ? null : ReadBstr(properties, defaultCryptoExtPack, "ISystemProperties.DefaultCryptoExtPack"),
                languageId is null ? null : ReadBstr(properties, languageId, "ISystemProperties.LanguageId"),
                ReadEnumArray(properties, supportedClipboardModes, clipboardModeType, "ISystemProperties.SupportedClipboardModes"),
                ReadEnumArray(properties, supportedDnDModes, dndModeType, "ISystemProperties.SupportedDnDModes"),
                supportedPlatformArchitectures is null || platformArchitectureType is null ? null :
                    ReadEnumArray(properties, supportedPlatformArchitectures, platformArchitectureType, "ISystemProperties.SupportedPlatformArchitectures"),
                ReadEnumArray(properties, supportedPointingHidTypes, pointingHidType, "ISystemProperties.SupportedPointingHIDTypes"),
                ReadEnumArray(properties, supportedKeyboardHidTypes, keyboardHidType, "ISystemProperties.SupportedKeyboardHIDTypes"),
                ReadEnumArray(properties, supportedVfsTypes, vfsType, "ISystemProperties.SupportedVFSTypes"),
                ReadEnumArray(properties, supportedImportOptions, importOptionsType, "ISystemProperties.SupportedImportOptions"),
                ReadEnumArray(properties, supportedExportOptions, exportOptionsType, "ISystemProperties.SupportedExportOptions"),
                ReadEnumArray(properties, supportedRecordingAudioCodecs, recordingAudioCodecType, "ISystemProperties.SupportedRecordingAudioCodecs"),
                ReadEnumArray(properties, supportedRecordingVideoCodecs, recordingVideoCodecType, "ISystemProperties.SupportedRecordingVideoCodecs"),
                supportedRecordingFeatures is null || recordingFeatureType is null ? null :
                    ReadEnumArray(properties, supportedRecordingFeatures, recordingFeatureType, "ISystemProperties.SupportedRecordingFeatures"),
                supportedGraphicsFeatures is null || graphicsFeatureType is null ? null :
                    ReadEnumArray(properties, supportedGraphicsFeatures, graphicsFeatureType, "ISystemProperties.SupportedGraphicsFeatures"),
                supportedParavirtProviders is null || paravirtProviderType is null ? null :
                    ReadEnumArray(properties, supportedParavirtProviders, paravirtProviderType, "ISystemProperties.SupportedParavirtProviders"),
                supportedNetworkAdapterTypes is null || networkAdapterType is null ? null :
                    ReadEnumArray(properties, supportedNetworkAdapterTypes, networkAdapterType, "ISystemProperties.SupportedNetworkAdapterTypes"),
                ReadEnumArray(properties, supportedNetworkAttachmentTypes, networkAttachmentType, "ISystemProperties.SupportedNetworkAttachmentTypes"),
                platformPropertiesReader is null ? null : platformPropertiesReader(properties),
                legacyPropertiesReader is null ? null : legacyPropertiesReader(properties),
                additionalListsReader is null ? null : additionalListsReader(properties));
        }
        finally { ComObjectMarshaller.Release(properties); }
    }

    private static IReadOnlyList<string> ReadEnumArray<T>(T instance, SafeArrayGetter<T> getter, Type enumType, string operation)
    {
        if (enumType is null) throw new ArgumentNullException(nameof(enumType));
        if (!enumType.IsEnum) throw new ArgumentException("The SAFEARRAY element type must be an enum.", nameof(enumType));
        var resultCode = getter(instance, out var pointer);
        using var array = ComSafeArrayHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(resultCode, operation);
        var values = ComSafeArrayMarshaller.ReadInt32Array(array);
        var result = new List<string>(values.Count);
        foreach (var value in values)
            result.Add(Enum.ToObject(enumType, value).ToString()!);
        return result.AsReadOnly();
    }

    private static uint ReadUInt<T>(T instance, UIntGetter<T> getter, string operation)
    {
        HResult.ThrowIfFailed(getter(instance, out var value), operation);
        return value;
    }

    private static ushort ReadUShort<T>(T instance, UShortGetter<T> getter, string operation)
    {
        HResult.ThrowIfFailed(getter(instance, out var value), operation);
        return value;
    }

    private static long ReadLong<T>(T instance, LongGetter<T> getter, string operation)
    {
        HResult.ThrowIfFailed(getter(instance, out var value), operation);
        return value;
    }

    private static int ReadInt<T>(T instance, IntGetter<T> getter, string operation)
    {
        HResult.ThrowIfFailed(getter(instance, out var value), operation);
        return value;
    }

    private static bool ReadBoolean<T>(T instance, IntGetter<T> getter, string operation) =>
        ReadInt(instance, getter, operation) != 0;

    private static TEnum ReadEnum<T, TEnum>(T instance, EnumGetter<T, TEnum> getter, string operation)
    {
        HResult.ThrowIfFailed(getter(instance, out var value), operation);
        return value;
    }

    private static IReadOnlyList<VirtualBoxStorageController> ReadStorageControllers<TMachine, TController, TBus, TControllerType>(
        TMachine machine,
        SafeArrayGetter<TMachine> getControllers,
        BstrGetter<TController> name,
        EnumGetter<TController, TBus> bus,
        EnumGetter<TController, TControllerType> controllerType,
        UIntGetter<TController> portCount,
        UIntGetter<TController> maxPortCount,
        UIntGetter<TController> instance,
        IntGetter<TController> useHostIOCache,
        IntGetter<TController> bootable)
        where TController : class
    {
        HResult.ThrowIfFailed(getControllers(machine, out var pointer), "IMachine.StorageControllers");
        using var array = ComSafeArrayHandle.FromOwned(pointer);
        var controllers = ComSafeArrayMarshaller.ReadInterfaceArray<TController>(array);
        try
        {
            var snapshots = new List<VirtualBoxStorageController>(controllers.Count);
            foreach (var controller in controllers)
            {
                snapshots.Add(new VirtualBoxStorageController(
                    ReadBstr(controller, name, "IStorageController.Name"),
                    ReadEnum(controller, bus, "IStorageController.Bus").ToString()!,
                    ReadEnum(controller, controllerType, "IStorageController.ControllerType").ToString()!,
                    ReadUInt(controller, portCount, "IStorageController.PortCount"),
                    ReadUInt(controller, maxPortCount, "IStorageController.MaxPortCount"),
                    ReadUInt(controller, instance, "IStorageController.Instance"),
                    ReadBoolean(controller, useHostIOCache, "IStorageController.UseHostIOCache"),
                    ReadBoolean(controller, bootable, "IStorageController.Bootable")));
            }

            return snapshots.ToArray();
        }
        finally
        {
            foreach (var controller in controllers)
                ComObjectMarshaller.Release(controller);
        }
    }

    private static IReadOnlyList<VirtualBoxMediumAttachment> ReadMediumAttachments<TMachine, TAttachment, TMedium, TDeviceType, TMediumState, TMediumType>(
        TMachine machine,
        SafeArrayGetter<TMachine> getAttachments,
        BstrGetter<TAttachment> controller,
        IntGetter<TAttachment> port,
        IntGetter<TAttachment> device,
        EnumGetter<TAttachment, TDeviceType> deviceType,
        IntGetter<TAttachment> passthrough,
        InterfaceGetter<TAttachment> medium,
        Func<IntPtr, TMedium> createMedium,
        BstrGetter<TMedium> mediumId,
        BstrGetter<TMedium> mediumLocation,
        BstrGetter<TMedium> mediumName,
        BstrGetter<TMedium> mediumFormat,
        EnumGetter<TMedium, TMediumState> mediumState,
        EnumGetter<TMedium, TMediumType> mediumType)
        where TAttachment : class
        where TMedium : class
    {
        HResult.ThrowIfFailed(getAttachments(machine, out var pointer), "IMachine.MediumAttachments");
        using var array = ComSafeArrayHandle.FromOwned(pointer);
        var attachments = ComSafeArrayMarshaller.ReadInterfaceArray<TAttachment>(array);
        try
        {
            var snapshots = new List<VirtualBoxMediumAttachment>(attachments.Count);
            foreach (var attachment in attachments)
            {
                HResult.ThrowIfFailed(medium(attachment, out var mediumPointer), "IMediumAttachment.Medium");
                TMedium? mediumObject = mediumPointer == IntPtr.Zero ? null : createMedium(mediumPointer);
                try
                {
                    snapshots.Add(new VirtualBoxMediumAttachment(
                        ReadBstr(attachment, controller, "IMediumAttachment.Controller"),
                        ReadInt(attachment, port, "IMediumAttachment.Port"),
                        ReadInt(attachment, device, "IMediumAttachment.Device"),
                        ReadEnum(attachment, deviceType, "IMediumAttachment.Type").ToString()!,
                        ReadBoolean(attachment, passthrough, "IMediumAttachment.Passthrough"),
                        mediumObject is null ? null : ReadBstr(mediumObject, mediumId, "IMedium.Id"),
                        mediumObject is null ? null : ReadBstr(mediumObject, mediumLocation, "IMedium.Location"),
                        mediumObject is null ? null : ReadBstr(mediumObject, mediumName, "IMedium.Name"),
                        mediumObject is null ? null : ReadBstr(mediumObject, mediumFormat, "IMedium.Format"),
                        mediumObject is null ? null : ReadEnum(mediumObject, mediumState, "IMedium.State").ToString(),
                        mediumObject is null ? null : ReadEnum(mediumObject, mediumType, "IMedium.Type").ToString()));
                }
                finally
                {
                    if (mediumObject is not null)
                        ComObjectMarshaller.Release(mediumObject);
                }
            }

            return snapshots.ToArray();
        }
        finally
        {
            foreach (var attachment in attachments)
                ComObjectMarshaller.Release(attachment);
        }
    }

    private static VirtualBoxSnapshot? ReadCurrentSnapshot<TMachine, TSnapshot>(
        TMachine machine,
        InterfaceGetter<TMachine> getCurrentSnapshot,
        Func<IntPtr, TSnapshot> createSnapshot,
        BstrGetter<TSnapshot> getId,
        BstrGetter<TSnapshot> getName,
        BstrGetter<TSnapshot> getDescription,
        LongGetter<TSnapshot> getTimeStamp,
        UIntGetter<TSnapshot> getChildrenCount,
        IntGetter<TSnapshot> getOnline,
        SafeArrayGetter<TSnapshot> getChildren)
        where TSnapshot : class
    {
        var resultCode = getCurrentSnapshot(machine, out var pointer);
        if (pointer == IntPtr.Zero)
        {
            HResult.ThrowIfFailed(resultCode, "IMachine.CurrentSnapshot");
            return null;
        }

        var snapshot = createSnapshot(pointer);
        try
        {
            HResult.ThrowIfFailed(resultCode, "IMachine.CurrentSnapshot");
            return ReadSnapshotMetadata(snapshot, getId, getName, getDescription, getTimeStamp, getChildrenCount, getOnline, getChildren);
        }
        finally
        {
            ComObjectMarshaller.Release(snapshot);
        }
    }

    private static VirtualBoxSnapshot ReadSnapshotByNameOrId<TMachine, TSnapshot>(
        TMachine machine,
        string? nameOrId,
        SnapshotFinder<TMachine> findSnapshot,
        Func<IntPtr, TSnapshot> createSnapshot,
        BstrGetter<TSnapshot> getId,
        BstrGetter<TSnapshot> getName,
        BstrGetter<TSnapshot> getDescription,
        LongGetter<TSnapshot> getTimeStamp,
        UIntGetter<TSnapshot> getChildrenCount,
        IntGetter<TSnapshot> getOnline,
        SafeArrayGetter<TSnapshot> getChildren)
        where TSnapshot : class
    {
        using var nameOrIdHandle = BStrHandle.Allocate(nameOrId ?? string.Empty);
        var resultCode = findSnapshot(machine, nameOrIdHandle.DangerousGetHandle(), out var pointer);
        if (pointer == IntPtr.Zero)
        {
            HResult.ThrowIfFailed(resultCode, "IMachine.FindSnapshot");
            throw new InvalidOperationException("IMachine.FindSnapshot succeeded without returning an ISnapshot interface.");
        }

        var snapshot = createSnapshot(pointer);
        try
        {
            HResult.ThrowIfFailed(resultCode, "IMachine.FindSnapshot");
            return ReadSnapshotMetadata(snapshot, getId, getName, getDescription, getTimeStamp, getChildrenCount, getOnline, getChildren);
        }
        finally
        {
            ComObjectMarshaller.Release(snapshot);
        }
    }

    private static VirtualBoxSnapshot ReadSnapshotMetadata<TSnapshot>(
        TSnapshot snapshot,
        BstrGetter<TSnapshot> getId,
        BstrGetter<TSnapshot> getName,
        BstrGetter<TSnapshot> getDescription,
        LongGetter<TSnapshot> getTimeStamp,
        UIntGetter<TSnapshot> getChildrenCount,
        IntGetter<TSnapshot> getOnline,
        SafeArrayGetter<TSnapshot> getChildren)
        where TSnapshot : class
    {
        var childResult = getChildren(snapshot, out var childPointer);
        using var childArray = ComSafeArrayHandle.FromOwned(childPointer);
        HResult.ThrowIfFailed(childResult, "ISnapshot.Children");
        var childInterfaces = ComSafeArrayMarshaller.ReadInterfaceArray<TSnapshot>(childArray);
        try
        {
            var children = new List<VirtualBoxSnapshotInfo>(childInterfaces.Count);
            foreach (var child in childInterfaces)
            {
                children.Add(new VirtualBoxSnapshotInfo(
                    ReadOwnedBstr(child, getId, "ISnapshot.Id"),
                    ReadOwnedBstr(child, getName, "ISnapshot.Name"),
                    ReadOwnedBstr(child, getDescription, "ISnapshot.Description"),
                    ReadLong(child, getTimeStamp, "ISnapshot.TimeStamp"),
                    ReadUInt(child, getChildrenCount, "ISnapshot.ChildrenCount"),
                    ReadBoolean(child, getOnline, "ISnapshot.Online")));
            }

            return new VirtualBoxSnapshot(
                ReadOwnedBstr(snapshot, getId, "ISnapshot.Id"),
                ReadOwnedBstr(snapshot, getName, "ISnapshot.Name"),
                ReadOwnedBstr(snapshot, getDescription, "ISnapshot.Description"),
                ReadLong(snapshot, getTimeStamp, "ISnapshot.TimeStamp"),
                ReadUInt(snapshot, getChildrenCount, "ISnapshot.ChildrenCount"),
                ReadBoolean(snapshot, getOnline, "ISnapshot.Online"),
                children);
        }
        finally
        {
            foreach (var child in childInterfaces)
                ComObjectMarshaller.Release(child);
        }
    }

    private static string ReadOwnedBstr<T>(T instance, BstrGetter<T> getter, string operation)
    {
        var resultCode = getter(instance, out var pointer);
        using var value = BStrHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(resultCode, operation);
        return value.ToManagedString();
    }

    private static string ReadBstr<T>(T instance, BstrGetter<T> getter, string operation)
    {
        HResult.ThrowIfFailed(getter(instance, out var pointer), operation);
        using var value = BStrHandle.FromOwned(pointer);
        return value.ToManagedString();
    }

    private static string ReadBstr(BstrGetter getter, string operation)
    {
        HResult.ThrowIfFailed(getter(out var pointer), operation);
        using var value = BStrHandle.FromOwned(pointer);
        return value.ToManagedString();
    }

    private static object GetInterface(InterfaceGetter getter, string operation, Func<IntPtr, object> create)
    {
        HResult.ThrowIfFailed(getter(out var pointer), operation);
        return create(pointer);
    }

    private delegate int BstrGetter(out IntPtr value);
    private delegate int InterfaceGetter(out IntPtr value);
    private delegate int SafeArrayGetter<T>(T instance, out IntPtr value);
    private delegate int InterfaceGetter<T>(T instance, out IntPtr value);
    private delegate int SnapshotFinder<T>(T instance, IntPtr nameOrId, out IntPtr snapshot);
    private delegate int IntGetter<T>(T instance, out int value);
    private delegate int EnumGetter<T, TEnum>(T instance, out TEnum value);
    private delegate int UIntGetter<T>(T instance, out uint value);
    private delegate int UShortGetter<T>(T instance, out ushort value);
    private delegate int LongGetter<T>(T instance, out long value);
    private delegate int BstrGetter<T>(T instance, out IntPtr value);
}
