using System;
using System.Collections.Generic;
using System.Linq;

namespace VirtualBox.Runtime;

/// <summary>Owns an authenticated IGuestSession COM reference and closes it exactly once.</summary>
public sealed class VirtualBoxGuestSession : IDisposable
{
    private readonly object _sync = new object();
    private readonly List<VirtualBoxGuestProcess> _processes = new List<VirtualBoxGuestProcess>();
    private readonly List<VirtualBoxGuestFile> _files = new List<VirtualBoxGuestFile>();
    private readonly List<VirtualBoxGuestDirectory> _directories = new List<VirtualBoxGuestDirectory>();
    private readonly List<VirtualBoxGuestSessionEventSubscription> _eventSubscriptions = new List<VirtualBoxGuestSessionEventSubscription>();
    private IDisposable? _lease;
    private readonly Action _close;
    private readonly Func<VirtualBoxGuestSessionInformation> _getInformation;
    private readonly Func<string, bool>? _fileExists;
    private readonly Func<string, bool>? _directoryExists;
    private readonly Func<string, long>? _getFileSize;
    private readonly Func<string, long>? _getFreeSpace;
    private readonly Func<string, VirtualBoxGuestFileSystemInformation>? _getFileSystemInformation;
    private readonly Func<string, string[], string?, uint, VirtualBoxGuestProcess>? _startProcess;
    private readonly Func<string, string[], string?, uint, VirtualBoxGuestProcessOutputOptions, string[], VirtualBoxGuestProcessCreationOptions, VirtualBoxGuestProcess>? _startProcessWithOptions;
    private readonly Func<string, string[], string?, uint, VirtualBoxGuestProcessOutputOptions, string[], VirtualBoxGuestProcessCreationOptions, long[], VirtualBoxGuestProcess>? _startProcessEx;
    private readonly Action<string[], string[], string[], string>? _copyFromGuest;
    private readonly Action<string[], string[], string[], string>? _copyToGuest;
    private readonly Action<string, string>? _copyFileFromGuest;
    private readonly Action<string, string>? _copyFileToGuest;
    private readonly Action<string, uint, bool>? _createDirectory;
    private readonly Action<string>? _removeDirectory;
    private readonly Action<string>? _removeDirectoryRecursive;
    private readonly Action<string>? _removeFileSystemObject;
    private readonly Action<string[]>? _removeFileSystemObjects;
    private readonly Action<string[], string, VirtualBoxGuestFileSystemObjectMoveOptions>? _moveFileSystemObjects;
    private readonly Action<string[], string, VirtualBoxGuestFileCopyOptions>? _copyFileSystemObjects;
    private readonly Action<string, bool, string, uint>? _setFileSystemObjectAcl;
    private readonly Func<IReadOnlyList<uint>>? _getProcessIds;
    private readonly Func<IReadOnlyList<VirtualBoxGuestFileHandleInformation>>? _getFileHandles;
    private readonly Func<IReadOnlyList<string>>? _getDirectoryNames;
    private readonly Func<IReadOnlyCollection<VirtualBoxGuestSessionEventType>, VirtualBoxGuestSessionEventSubscription>? _subscribeEvents;
    private readonly Func<string, bool, VirtualBoxGuestFileInformation>? _getFileInformation;
    private readonly Func<string, string, IReadOnlyList<VirtualBoxGuestDirectoryEntry>>? _getDirectoryContents;
    private readonly Action<string, string, VirtualBoxGuestSymbolicLinkType>? _createSymbolicLink;
    private readonly Func<string, bool>? _symbolicLinkExists;
    private readonly Func<string, string>? _readSymbolicLink;
    private readonly Action<string, string, bool>? _renameFileSystemObject;
    private readonly Action<string, string, VirtualBoxGuestFileSystemObjectMoveOptions>? _moveFileSystemObject;
    private readonly Action<string, string, VirtualBoxGuestFileCopyOptions>? _copyFile;
    private readonly Action<string, string, VirtualBoxGuestDirectoryCopyOptions>? _copyDirectory;
    private readonly Action<string, string, VirtualBoxGuestDirectoryCopyOptions>? _copyDirectoryFromGuest;
    private readonly Action<string, string, VirtualBoxGuestDirectoryCopyOptions>? _copyDirectoryToGuest;
    private readonly Func<string>? _getCurrentDirectory;
    private readonly Action<string>? _setCurrentDirectory;
    private readonly Func<string>? _getUserHome;
    private readonly Func<string>? _getUserDocuments;
    private readonly Func<IReadOnlyList<string>>? _getMountPoints;
    private readonly Func<VirtualBoxGuestPathStyle>? _getPathStyle;
    private readonly Func<IReadOnlyList<string>>? _getEnvironmentBase;
    private readonly Func<IReadOnlyList<string>>? _getEnvironmentChanges;
    private readonly Action<IReadOnlyList<string>>? _setEnvironmentChanges;
    private readonly Func<uint, VirtualBoxGuestProcess>? _getProcess;
    private readonly Func<IReadOnlyList<VirtualBoxGuestSessionWaitForFlag>, uint, VirtualBoxGuestSessionWaitResult>? _waitForAny;
    private readonly Func<uint>? _getId;
    private readonly Func<uint>? _getProtocolVersion;
    private readonly Func<string, uint, uint, byte[]>? _readFile;
    private readonly Func<string, byte[], uint, uint, uint, long>? _writeFile;
    private readonly Action<string, long>? _setFileSize;
    private readonly Func<string, long, uint, uint, byte[]>? _readFileAt;
    private readonly Func<string, long, byte[], uint, long>? _writeFileAt;
    private readonly Func<string, VirtualBoxGuestFileAccessMode, VirtualBoxGuestFileOpenAction, int, uint, VirtualBoxGuestFile>? _openFile;
    private readonly Func<string, string, VirtualBoxGuestDirectory>? _openDirectory;
    private readonly Func<string, uint, string, bool, string>? _createTemporaryFile;
    private readonly Func<string, bool, bool>? _fileSystemObjectExists;
    private readonly Func<string, uint, string, bool, string>? _createTemporaryDirectory;
    private readonly Action<string, string>? _scheduleEnvironmentVariable;
    private readonly Action<string>? _unscheduleEnvironmentVariable;
    private readonly Func<string, string>? _getBaseEnvironmentVariable;
    private readonly Func<string, bool>? _baseEnvironmentVariableExists;
    private Action? _onDisposed;

    internal VirtualBoxGuestSession(IDisposable lease, Action close,
        Func<VirtualBoxGuestSessionInformation> getInformation,
        Func<string, bool>? fileExists = null, Func<string, bool>? directoryExists = null, Func<string, long>? getFileSize = null, Func<string, long>? getFreeSpace = null,
        Func<string, string[], string?, uint, VirtualBoxGuestProcess>? startProcess = null,
        Action<string, string>? copyFileFromGuest = null, Action<string, string>? copyFileToGuest = null,
        Action<string, uint, bool>? createDirectory = null, Action<string>? removeDirectory = null,
        Action<string>? removeDirectoryRecursive = null, Action<string>? removeFileSystemObject = null,
        Func<string, bool, VirtualBoxGuestFileInformation>? getFileInformation = null,
        Func<string, string, IReadOnlyList<VirtualBoxGuestDirectoryEntry>>? getDirectoryContents = null,
        Action<string, string, VirtualBoxGuestSymbolicLinkType>? createSymbolicLink = null,
        Func<string, bool>? symbolicLinkExists = null,
        Func<string, string>? readSymbolicLink = null,
        Action<string, string, bool>? renameFileSystemObject = null,
        Func<string, uint, uint, byte[]>? readFile = null,
        Func<string, byte[], uint, uint, uint, long>? writeFile = null,
        Func<string, bool, bool>? fileSystemObjectExists = null,
        Func<string, uint, string, bool, string>? createTemporaryDirectory = null,
        Action<string, string>? scheduleEnvironmentVariable = null,
        Action<string>? unscheduleEnvironmentVariable = null,
        Func<string, string>? getBaseEnvironmentVariable = null,
        Func<string, bool>? baseEnvironmentVariableExists = null,
        Action<string, long>? setFileSize = null,
        Func<string, long, uint, uint, byte[]>? readFileAt = null,
        Func<string, long, byte[], uint, long>? writeFileAt = null,
        Func<string, VirtualBoxGuestFileAccessMode, VirtualBoxGuestFileOpenAction, int, uint, VirtualBoxGuestFile>? openFile = null,
        Func<string, string, VirtualBoxGuestDirectory>? openDirectory = null,
        Action<string, string, VirtualBoxGuestFileSystemObjectMoveOptions>? moveFileSystemObject = null,
        Func<string>? getCurrentDirectory = null, Action<string>? setCurrentDirectory = null,
        Func<string>? getUserHome = null, Func<string>? getUserDocuments = null,
        Func<IReadOnlyList<string>>? getMountPoints = null, Func<VirtualBoxGuestPathStyle>? getPathStyle = null,
        Func<string, string[], string?, uint, VirtualBoxGuestProcessOutputOptions, string[], VirtualBoxGuestProcessCreationOptions, VirtualBoxGuestProcess>? startProcessWithOptions = null,
        Func<IReadOnlyList<string>>? getEnvironmentBase = null,
        Func<IReadOnlyList<string>>? getEnvironmentChanges = null,
        Action<IReadOnlyList<string>>? setEnvironmentChanges = null,
        Func<uint, VirtualBoxGuestProcess>? getProcess = null,
        Func<IReadOnlyList<VirtualBoxGuestSessionWaitForFlag>, uint, VirtualBoxGuestSessionWaitResult>? waitForAny = null,
        Func<uint>? getId = null, Func<uint>? getProtocolVersion = null,
        Action<string, string, VirtualBoxGuestFileCopyOptions>? copyFile = null,
        Action<string, string, VirtualBoxGuestDirectoryCopyOptions>? copyDirectory = null,
         Action<string, string, VirtualBoxGuestDirectoryCopyOptions>? copyDirectoryFromGuest = null,
         Action<string, string, VirtualBoxGuestDirectoryCopyOptions>? copyDirectoryToGuest = null,
         Func<string, uint, string, bool, string>? createTemporaryFile = null,
         Func<string, string[], string?, uint, VirtualBoxGuestProcessOutputOptions, string[], VirtualBoxGuestProcessCreationOptions, long[], VirtualBoxGuestProcess>? startProcessEx = null,
         Action<string[], string[], string[], string>? copyFromGuest = null,
         Action<string[], string[], string[], string>? copyToGuest = null,
         Func<string, VirtualBoxGuestFileSystemInformation>? getFileSystemInformation = null,
         Action<string[]>? removeFileSystemObjects = null,
         Action<string[], string, VirtualBoxGuestFileSystemObjectMoveOptions>? moveFileSystemObjects = null,
         Action<string[], string, VirtualBoxGuestFileCopyOptions>? copyFileSystemObjects = null,
         Action<string, bool, string, uint>? setFileSystemObjectAcl = null,
         Func<IReadOnlyList<uint>>? getProcessIds = null,
         Func<IReadOnlyList<VirtualBoxGuestFileHandleInformation>>? getFileHandles = null,
         Func<IReadOnlyList<string>>? getDirectoryNames = null,
         Func<IReadOnlyCollection<VirtualBoxGuestSessionEventType>, VirtualBoxGuestSessionEventSubscription>? subscribeEvents = null)
    {
        _lease = lease ?? throw new ArgumentNullException(nameof(lease));
        _close = close ?? throw new ArgumentNullException(nameof(close));
        _getInformation = getInformation ?? throw new ArgumentNullException(nameof(getInformation));
        _fileExists = fileExists;
        _directoryExists = directoryExists;
        _getFileSize = getFileSize;
        _getFreeSpace = getFreeSpace;
        _startProcess = startProcess;
        _startProcessWithOptions = startProcessWithOptions;
        _startProcessEx = startProcessEx;
        _copyFromGuest = copyFromGuest;
        _copyToGuest = copyToGuest;
        _copyFileFromGuest = copyFileFromGuest;
        _copyFileToGuest = copyFileToGuest;
        _createDirectory = createDirectory;
        _removeDirectory = removeDirectory;
        _removeDirectoryRecursive = removeDirectoryRecursive;
        _removeFileSystemObject = removeFileSystemObject;
        _getFileInformation = getFileInformation;
        _getDirectoryContents = getDirectoryContents;
        _createSymbolicLink = createSymbolicLink;
        _symbolicLinkExists = symbolicLinkExists;
        _readSymbolicLink = readSymbolicLink;
        _renameFileSystemObject = renameFileSystemObject;
        _moveFileSystemObject = moveFileSystemObject;
        _copyFile = copyFile;
        _copyDirectory = copyDirectory;
        _copyDirectoryFromGuest = copyDirectoryFromGuest;
        _copyDirectoryToGuest = copyDirectoryToGuest;
        _getCurrentDirectory = getCurrentDirectory;
        _setCurrentDirectory = setCurrentDirectory;
        _getUserHome = getUserHome;
        _getUserDocuments = getUserDocuments;
        _getMountPoints = getMountPoints;
        _getPathStyle = getPathStyle;
        _getEnvironmentBase = getEnvironmentBase;
        _getEnvironmentChanges = getEnvironmentChanges;
        _setEnvironmentChanges = setEnvironmentChanges;
        _getProcess = getProcess;
        _waitForAny = waitForAny;
        _getId = getId;
        _getProtocolVersion = getProtocolVersion;
        _readFile = readFile;
        _writeFile = writeFile;
        _fileSystemObjectExists = fileSystemObjectExists;
        _createTemporaryDirectory = createTemporaryDirectory;
        _scheduleEnvironmentVariable = scheduleEnvironmentVariable;
        _unscheduleEnvironmentVariable = unscheduleEnvironmentVariable;
        _getBaseEnvironmentVariable = getBaseEnvironmentVariable;
        _baseEnvironmentVariableExists = baseEnvironmentVariableExists;
        _setFileSize = setFileSize;
        _readFileAt = readFileAt;
        _writeFileAt = writeFileAt;
        _openFile = openFile;
        _openDirectory = openDirectory;
        _createTemporaryFile = createTemporaryFile;
        _getFileSystemInformation = getFileSystemInformation;
        _removeFileSystemObjects = removeFileSystemObjects;
        _moveFileSystemObjects = moveFileSystemObjects;
        _copyFileSystemObjects = copyFileSystemObjects;
        _setFileSystemObjectAcl = setFileSystemObjectAcl;
        _getProcessIds = getProcessIds;
        _getFileHandles = getFileHandles;
        _getDirectoryNames = getDirectoryNames;
        _subscribeEvents = subscribeEvents;
    }

    /// <summary>Gets the guest session's base environment as raw entries.</summary>
    public IReadOnlyList<string> EnvironmentBase
    { get { lock (_sync) { ThrowIfDisposed(); return Array.AsReadOnly((_getEnvironmentBase ?? throw new NotSupportedException("Guest base-environment snapshots are unavailable."))().ToArray()); } } }

    /// <summary>Gets or replaces the environment changes scheduled for this guest session.</summary>
    public IReadOnlyList<string> EnvironmentChanges
    {
        get { lock (_sync) { ThrowIfDisposed(); return Array.AsReadOnly((_getEnvironmentChanges ?? throw new NotSupportedException("Guest environment-change snapshots are unavailable."))().ToArray()); } }
        set
        {
            if (value is null) throw new ArgumentNullException(nameof(value));
            if (value.Any(item => item is null)) throw new ArgumentException("Environment change entries cannot be null.", nameof(value));
            var snapshot = value.ToArray();
            lock (_sync) { ThrowIfDisposed(); (_setEnvironmentChanges ?? throw new NotSupportedException("Guest environment changes cannot be replaced for this session."))(snapshot); }
        }
    }

    /// <summary>Gets or sets the current working directory used by guest-session filesystem operations.</summary>
    /// <summary>Gets a snapshot of guest-file handles currently owned by this managed session.</summary>
    public IReadOnlyList<VirtualBoxGuestFile> Files
    {
        get { lock (_sync) { ThrowIfDisposed(); return _files.ToArray(); } }
    }

    /// <summary>Gets a snapshot of guest-directory handles currently owned by this managed session.</summary>
    public IReadOnlyList<VirtualBoxGuestDirectory> Directories
    {
        get { lock (_sync) { ThrowIfDisposed(); return _directories.ToArray(); } }
    }

    /// <summary>Gets a snapshot of guest-process handles currently owned by this managed session.</summary>
    public IReadOnlyList<VirtualBoxGuestProcess> Processes
    {
        get { lock (_sync) { ThrowIfDisposed(); return _processes.ToArray(); } }
    }

    public string CurrentDirectory
    {
        get { lock (_sync) { ThrowIfDisposed(); return (_getCurrentDirectory ?? throw new NotSupportedException("Guest current-directory queries are unavailable for this session."))(); } }
        set
        {
            if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("A guest current directory is required.", nameof(value));
            lock (_sync) { ThrowIfDisposed(); (_setCurrentDirectory ?? throw new NotSupportedException("Guest current-directory updates are unavailable for this session."))(value); }
        }
    }

    /// <summary>Gets the authenticated guest user's home directory.</summary>
    public string UserHome
    { get { lock (_sync) { ThrowIfDisposed(); return (_getUserHome ?? throw new NotSupportedException("Guest user-home queries are unavailable for this session."))(); } } }

    /// <summary>Gets the authenticated guest user's documents directory.</summary>
    public string UserDocuments
    { get { lock (_sync) { ThrowIfDisposed(); return (_getUserDocuments ?? throw new NotSupportedException("Guest user-documents queries are unavailable for this session."))(); } } }

    /// <summary>Gets guest mount points (VirtualBox 7.1 and later).</summary>
    public IReadOnlyList<string> MountPoints
    { get { lock (_sync) { ThrowIfDisposed(); return Array.AsReadOnly((_getMountPoints ?? throw new NotSupportedException("Guest mount-point queries require VirtualBox 7.1 or later."))().ToArray()); } } }

    /// <summary>Gets the guest operating system path style.</summary>
    public VirtualBoxGuestPathStyle PathStyle
    { get { lock (_sync) { ThrowIfDisposed(); return (_getPathStyle ?? throw new NotSupportedException("Guest path-style queries are unavailable for this session."))(); } } }

    /// <summary>Gets the VirtualBox identifier of this authenticated guest session.</summary>
    public uint Id
    { get { lock (_sync) { ThrowIfDisposed(); return (_getId ?? throw new NotSupportedException("Guest-session identifiers are unavailable for this session."))(); } } }

    /// <summary>Gets the guest additions protocol version negotiated by this session.</summary>
    public uint ProtocolVersion
    { get { lock (_sync) { ThrowIfDisposed(); return (_getProtocolVersion ?? throw new NotSupportedException("Guest-session protocol versions are unavailable for this session."))(); } } }

    /// <summary>Reads the authenticated guest-session identity and status.</summary>
    public VirtualBoxGuestSessionInformation GetInformation()
    { lock (_sync) { ThrowIfDisposed(); return _getInformation(); } }

    /// <summary>Checks whether a file exists in the guest filesystem, following symbolic links.</summary>
    public bool FileExists(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest file path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); return (_fileExists ?? throw new NotSupportedException("Guest file queries are unavailable for this session."))(path); }
    }

    /// <summary>Checks whether a directory exists in the guest filesystem, following symbolic links.</summary>
    public bool DirectoryExists(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest directory path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); return (_directoryExists ?? throw new NotSupportedException("Guest directory queries are unavailable for this session."))(path); }
    }

    /// <summary>Gets the size of a file in the guest filesystem, following symbolic links.</summary>
    public long GetFileSize(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest file path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); return (_getFileSize ?? throw new NotSupportedException("Guest file-size queries are unavailable for this session."))(path); }
    }

    /// <summary>Gets free bytes on the guest filesystem containing the specified path (VirtualBox 7.0+).</summary>
    public long GetFreeSpace(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest filesystem path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); return (_getFreeSpace ?? throw new NotSupportedException("Guest filesystem free-space queries require VirtualBox 7.0 or later."))(path); }
    }

    /// <summary>Gets metadata for the guest filesystem containing the specified path (VirtualBox 7.0+).</summary>
    public VirtualBoxGuestFileSystemInformation GetFileSystemInformation(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest filesystem path is required.", nameof(path));
        lock (_sync)
        {
            ThrowIfDisposed();
            return (_getFileSystemInformation ?? throw new NotSupportedException("Guest filesystem metadata queries require VirtualBox 7.0 or later."))(path);
        }
    }

    /// <summary>Removes multiple guest filesystem objects using the COM array operation.</summary>
    /// <remarks>The upstream Guest Control implementation currently reports E_NOTIMPL for this COM member.</remarks>
    public void RemoveFileSystemObjects(IEnumerable<string> paths)
    {
        var values = ValidateFileSystemObjectPaths(paths, nameof(paths));
        lock (_sync)
        {
            ThrowIfDisposed();
            (_removeFileSystemObjects ?? throw new NotSupportedException("Bulk guest filesystem removal is unavailable for this session."))(values);
        }
    }

    /// <summary>Moves multiple guest filesystem objects to a destination path.</summary>
    /// <remarks>The upstream Guest Control implementation currently reports E_NOTIMPL for this COM member.</remarks>
    public void MoveFileSystemObjects(IEnumerable<string> sourcePaths, string destinationPath,
        VirtualBoxGuestFileSystemObjectMoveOptions options = VirtualBoxGuestFileSystemObjectMoveOptions.None)
    {
        var sources = ValidateFileSystemObjectPaths(sourcePaths, nameof(sourcePaths));
        if (string.IsNullOrWhiteSpace(destinationPath)) throw new ArgumentException("A guest destination path is required.", nameof(destinationPath));
        const VirtualBoxGuestFileSystemObjectMoveOptions all = VirtualBoxGuestFileSystemObjectMoveOptions.Replace |
            VirtualBoxGuestFileSystemObjectMoveOptions.FollowLinks | VirtualBoxGuestFileSystemObjectMoveOptions.AllowDirectoryMoves;
        if ((options & ~all) != 0) throw new ArgumentOutOfRangeException(nameof(options));
        lock (_sync)
        {
            ThrowIfDisposed();
            (_moveFileSystemObjects ?? throw new NotSupportedException("Bulk guest filesystem moves are unavailable for this session."))(sources, destinationPath, options);
        }
    }

    /// <summary>Copies multiple guest filesystem objects to a destination path.</summary>
    /// <remarks>The upstream Guest Control implementation currently reports E_NOTIMPL for this COM member.</remarks>
    public void CopyFileSystemObjects(IEnumerable<string> sourcePaths, string destinationPath,
        VirtualBoxGuestFileCopyOptions options = VirtualBoxGuestFileCopyOptions.None)
    {
        var sources = ValidateFileSystemObjectPaths(sourcePaths, nameof(sourcePaths));
        if (string.IsNullOrWhiteSpace(destinationPath)) throw new ArgumentException("A guest destination path is required.", nameof(destinationPath));
        const VirtualBoxGuestFileCopyOptions all = VirtualBoxGuestFileCopyOptions.NoReplace |
            VirtualBoxGuestFileCopyOptions.FollowLinks | VirtualBoxGuestFileCopyOptions.Update;
        if ((options & ~all) != 0) throw new ArgumentOutOfRangeException(nameof(options));
        lock (_sync)
        {
            ThrowIfDisposed();
            (_copyFileSystemObjects ?? throw new NotSupportedException("Bulk guest filesystem copies are unavailable for this session."))(sources, destinationPath, options);
        }
    }

    /// <summary>Sets the ACL for a guest filesystem object.</summary>
    /// <remarks>The ACL format is currently undefined by VirtualBox; an empty ACL selects the mode mask. The upstream Guest Control implementation currently reports E_NOTIMPL.</remarks>
    public void SetFileSystemObjectAcl(string path, bool followSymlinks, string acl, uint mode)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest filesystem path is required.", nameof(path));
        if (acl is null) throw new ArgumentNullException(nameof(acl));
        lock (_sync)
        {
            ThrowIfDisposed();
            (_setFileSystemObjectAcl ?? throw new NotSupportedException("Guest filesystem-object ACL updates are unavailable for this session."))(path, followSymlinks, acl, mode);
        }
    }

    private static string[] ValidateFileSystemObjectPaths(IEnumerable<string> paths, string parameterName)
    {
        if (paths is null) throw new ArgumentNullException(parameterName);
        var values = paths.ToArray();
        if (values.Length == 0) throw new ArgumentException("At least one guest filesystem path is required.", parameterName);
        if (values.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("Guest filesystem paths cannot be null, empty or whitespace.", parameterName);
        return values;
    }

    /// <summary>Starts a process in the guest operating system and returns an owned process handle.</summary>
    public VirtualBoxGuestProcess StartProcess(string executablePath, IEnumerable<string>? arguments = null,
        string? workingDirectory = null, uint timeoutMilliseconds = 30000,
        VirtualBoxGuestProcessOutputOptions outputOptions = VirtualBoxGuestProcessOutputOptions.None,
        IEnumerable<string>? environment = null,
        VirtualBoxGuestProcessCreationOptions creationOptions = VirtualBoxGuestProcessCreationOptions.None)
    {
        if (string.IsNullOrWhiteSpace(executablePath)) throw new ArgumentException("A guest executable path is required.", nameof(executablePath));
        if (workingDirectory is not null && string.IsNullOrWhiteSpace(workingDirectory))
            throw new ArgumentException("A working directory must be null or a non-empty guest path.", nameof(workingDirectory));
        var argumentArray = arguments?.ToArray() ?? Array.Empty<string>();
        if (argumentArray.Any(argument => argument is null)) throw new ArgumentException("Guest process arguments cannot contain null values.", nameof(arguments));
        var environmentArray = environment?.ToArray() ?? Array.Empty<string>();
        for (var index = 0; index < environmentArray.Length; index++)
        {
            var entry = environmentArray[index];
            if (entry is null || entry.IndexOf('\0') >= 0 || entry.IndexOf('=') <= 0)
                throw new ArgumentException("Each guest process environment entry must use NAME=value format and contain no null characters.", nameof(environment));
        }
        lock (_sync)
        {
            ThrowIfDisposed();
            const VirtualBoxGuestProcessOutputOptions validOutputOptions = VirtualBoxGuestProcessOutputOptions.CaptureStandardOutput | VirtualBoxGuestProcessOutputOptions.CaptureStandardError;
            if ((outputOptions & ~validOutputOptions) != 0) throw new ArgumentOutOfRangeException(nameof(outputOptions));
            const VirtualBoxGuestProcessCreationOptions validCreationOptions = (VirtualBoxGuestProcessCreationOptions)255;
            if ((creationOptions & ~validCreationOptions) != 0) throw new ArgumentOutOfRangeException(nameof(creationOptions));
            var process = _startProcessWithOptions is not null
                ? _startProcessWithOptions(executablePath, argumentArray, workingDirectory, timeoutMilliseconds, outputOptions, environmentArray, creationOptions)
                : outputOptions == VirtualBoxGuestProcessOutputOptions.None && environmentArray.Length == 0 && creationOptions == VirtualBoxGuestProcessCreationOptions.None
                    ? (_startProcess ?? throw new NotSupportedException("Guest process creation is unavailable for this session."))(executablePath, argumentArray, workingDirectory, timeoutMilliseconds)
                    : throw new NotSupportedException("Guest process creation with environment overrides, output capture or creation options is unavailable for this session.");
            _processes.Add(process);
            return process;
        }
    }

    /// <summary>Starts a guest process using ProcessCreateEx, optionally constraining it to guest CPU numbers.</summary>
    /// <remarks>Process priority is the SDK-defined Default value. Guest Additions or the guest OS may ignore CPU affinity. Working-directory selection is unavailable on VirtualBox 6.1.4 and 7.0.6 for this extended operation.</remarks>
    public VirtualBoxGuestProcess StartProcessEx(string executablePath, IEnumerable<string>? arguments = null,
        string? workingDirectory = null, uint timeoutMilliseconds = 30000,
        VirtualBoxGuestProcessOutputOptions outputOptions = VirtualBoxGuestProcessOutputOptions.None,
        IEnumerable<string>? environment = null,
        VirtualBoxGuestProcessCreationOptions creationOptions = VirtualBoxGuestProcessCreationOptions.None,
        IEnumerable<long>? cpuAffinity = null)
    {
        if (string.IsNullOrWhiteSpace(executablePath)) throw new ArgumentException("A guest executable path is required.", nameof(executablePath));
        if (workingDirectory is not null && string.IsNullOrWhiteSpace(workingDirectory))
            throw new ArgumentException("A working directory must be null or a non-empty guest path.", nameof(workingDirectory));
        var argumentArray = arguments?.ToArray() ?? Array.Empty<string>();
        if (argumentArray.Any(argument => argument is null)) throw new ArgumentException("Guest process arguments cannot contain null values.", nameof(arguments));
        var environmentArray = environment?.ToArray() ?? Array.Empty<string>();
        for (var index = 0; index < environmentArray.Length; index++)
        {
            var entry = environmentArray[index];
            if (entry is null || entry.IndexOf('\0') >= 0 || entry.IndexOf('=') <= 0)
                throw new ArgumentException("Each guest process environment entry must use NAME=value format and contain no null characters.", nameof(environment));
        }
        var affinityArray = cpuAffinity?.ToArray() ?? Array.Empty<long>();
        var affinitySet = new HashSet<long>();
        foreach (var cpu in affinityArray)
        {
            if (cpu < 0) throw new ArgumentOutOfRangeException(nameof(cpuAffinity), "Guest CPU affinity identifiers cannot be negative.");
            if (!affinitySet.Add(cpu)) throw new ArgumentException("Guest CPU affinity identifiers must be unique.", nameof(cpuAffinity));
        }
        lock (_sync)
        {
            ThrowIfDisposed();
            const VirtualBoxGuestProcessOutputOptions validOutputOptions = VirtualBoxGuestProcessOutputOptions.CaptureStandardOutput | VirtualBoxGuestProcessOutputOptions.CaptureStandardError;
            if ((outputOptions & ~validOutputOptions) != 0) throw new ArgumentOutOfRangeException(nameof(outputOptions));
            const VirtualBoxGuestProcessCreationOptions validCreationOptions = (VirtualBoxGuestProcessCreationOptions)255;
            if ((creationOptions & ~validCreationOptions) != 0) throw new ArgumentOutOfRangeException(nameof(creationOptions));
            var process = (_startProcessEx ?? throw new NotSupportedException("Extended guest process creation (ProcessCreateEx) is unavailable for this session."))(
                executablePath, argumentArray, workingDirectory, timeoutMilliseconds, outputOptions, environmentArray, creationOptions, affinityArray);
            if (process is null) throw new InvalidOperationException("The extended guest process factory returned null.");
            _processes.Add(process);
            return process;
        }
    }

    /// <summary>Waits for any one of the requested guest-session events using IGuestSession.WaitForArray.</summary>
    public VirtualBoxGuestSessionWaitResult WaitForAny(IEnumerable<VirtualBoxGuestSessionWaitForFlag> waitForFlags, uint timeoutMilliseconds = 30000)
    {
        if (waitForFlags is null) throw new ArgumentNullException(nameof(waitForFlags));
        var flags = new List<VirtualBoxGuestSessionWaitForFlag>();
        var seen = new HashSet<VirtualBoxGuestSessionWaitForFlag>();
        foreach (var flag in waitForFlags)
        {
            if (flag == VirtualBoxGuestSessionWaitForFlag.None || !Enum.IsDefined(typeof(VirtualBoxGuestSessionWaitForFlag), flag))
                throw new ArgumentOutOfRangeException(nameof(waitForFlags), "Wait flags must be defined, non-zero values.");
            if (seen.Add(flag)) flags.Add(flag);
        }
        if (flags.Count == 0) throw new ArgumentException("At least one guest-session wait flag is required.", nameof(waitForFlags));
        var snapshot = new VirtualBoxGuestSessionWaitForFlag[flags.Count];
        flags.CopyTo(snapshot);
        lock (_sync) { ThrowIfDisposed(); return (_waitForAny ?? throw new NotSupportedException("Guest-session wait-array operations are unavailable."))(Array.AsReadOnly(snapshot), timeoutMilliseconds); }
    }

    /// <summary>Gets a point-in-time snapshot of process identifiers currently associated with this guest session.</summary>
    /// <remarks>The identifiers are obtained from the VirtualBox IGuestSession.Processes SAFEARRAY. Processes can exit immediately after the snapshot; use <see cref="GetProcess"/> to acquire a live handle.</remarks>
    /// <summary>Registers a listener for guest-session and guest-process lifecycle notifications.</summary>
    public VirtualBoxGuestSessionEventSubscription SubscribeEvents(IEnumerable<VirtualBoxGuestSessionEventType>? eventTypes = null)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            var selected = new List<VirtualBoxGuestSessionEventType>();
            if (eventTypes is null)
            {
                selected.Add(VirtualBoxGuestSessionEventType.OnGuestSessionStateChanged);
                selected.Add(VirtualBoxGuestSessionEventType.OnGuestProcessRegistered);
                selected.Add(VirtualBoxGuestSessionEventType.OnGuestProcessStateChanged);
                selected.Add(VirtualBoxGuestSessionEventType.OnGuestProcessInputNotify);
                selected.Add(VirtualBoxGuestSessionEventType.OnGuestProcessOutput);
            }
            else
            {
                foreach (var eventType in eventTypes)
                {
                    if (!Enum.IsDefined(typeof(VirtualBoxGuestSessionEventType), eventType))
                        throw new ArgumentOutOfRangeException(nameof(eventTypes), eventType, "The event type is not a supported guest-session notification.");
                    if (selected.Contains(eventType))
                        throw new ArgumentException("Guest-session event types cannot contain duplicates.", nameof(eventTypes));
                    selected.Add(eventType);
                }
                if (selected.Count == 0) throw new ArgumentException("At least one guest-session event type is required.", nameof(eventTypes));
            }

            var subscribe = _subscribeEvents ?? throw new NotSupportedException("Guest-session event subscriptions are unavailable for this session.");
            var subscription = subscribe(selected.AsReadOnly());
            _eventSubscriptions.Add(subscription);
            return subscription;
        }
    }

    public IReadOnlyList<uint> GetProcessIds()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            var processIds = (_getProcessIds ?? throw new NotSupportedException("Guest process enumeration is unavailable for this session."))();
            if (processIds is null) throw new InvalidOperationException("The guest process enumeration adapter returned null.");
            var snapshot = processIds.ToArray();
            if (snapshot.Any(processId => processId == 0)) throw new InvalidOperationException("VirtualBox returned a zero guest process identifier.");
            if (snapshot.Distinct().Count() != snapshot.Length) throw new InvalidOperationException("VirtualBox returned duplicate guest process identifiers.");
            return Array.AsReadOnly(snapshot);
        }
    }

    /// <summary>Gets an immutable snapshot of file handles currently reported by the remote guest session.</summary>
    /// <remarks>This is the remote COM collection, not the locally owned <see cref="Files"/> collection.</remarks>
    public IReadOnlyList<VirtualBoxGuestFileHandleInformation> GetFileHandles()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            var handles = (_getFileHandles ?? throw new NotSupportedException("Remote guest file-handle enumeration is unavailable for this session."))();
            if (handles is null) throw new InvalidOperationException("The guest file-handle adapter returned null.");
            var snapshot = handles.ToArray();
            if (snapshot.Any(item => item is null)) throw new InvalidOperationException("The guest file-handle adapter returned a null entry.");
            if (snapshot.Any(item => item.Id == 0)) throw new InvalidOperationException("VirtualBox returned a zero guest file identifier.");
            if (snapshot.Select(item => item.Id).Distinct().Count() != snapshot.Length) throw new InvalidOperationException("VirtualBox returned duplicate guest file identifiers.");
            return Array.AsReadOnly(snapshot);
        }
    }

    /// <summary>Gets an immutable snapshot of directory names currently reported by the remote guest session.</summary>
    /// <remarks>This is the remote COM collection, not the locally owned <see cref="Directories"/> collection.</remarks>
    public IReadOnlyList<string> GetDirectoryNames()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            var names = (_getDirectoryNames ?? throw new NotSupportedException("Remote guest directory enumeration is unavailable for this session."))();
            if (names is null) throw new InvalidOperationException("The guest directory adapter returned null.");
            var snapshot = names.ToArray();
            if (snapshot.Any(string.IsNullOrWhiteSpace)) throw new InvalidOperationException("VirtualBox returned an empty guest directory name.");
            if (snapshot.Distinct(StringComparer.Ordinal).Count() != snapshot.Length) throw new InvalidOperationException("VirtualBox returned duplicate guest directory names.");
            return Array.AsReadOnly(snapshot);
        }
    }

    /// <summary>Gets an owned process handle for a process already associated with this guest session.</summary>
    public VirtualBoxGuestProcess GetProcess(uint processId)
    {
        if (processId == 0) throw new ArgumentOutOfRangeException(nameof(processId), "A guest process identifier must be greater than zero.");
        lock (_sync)
        {
            ThrowIfDisposed();
            var process = (_getProcess ?? throw new NotSupportedException("Retrieving an existing guest process by PID is unavailable for this session."))(processId);
            if (process is null) throw new InvalidOperationException("The guest process factory returned null.");
            _processes.Add(process);
            return process;
        }
    }

    /// <summary>Copies a file from the guest filesystem to a host filesystem path and waits for completion.</summary>
    public void CopyFileFromGuest(string guestPath, string hostPath)
    {
        if (string.IsNullOrWhiteSpace(guestPath)) throw new ArgumentException("A guest source path is required.", nameof(guestPath));
        if (string.IsNullOrWhiteSpace(hostPath)) throw new ArgumentException("A host destination path is required.", nameof(hostPath));
        lock (_sync) { ThrowIfDisposed(); (_copyFileFromGuest ?? throw new NotSupportedException("Guest-to-host file copy is unavailable for this session."))(guestPath, hostPath); }
    }

    /// <summary>Copies a file from a host filesystem path to the guest filesystem and waits for completion.</summary>
    public void CopyFileToGuest(string hostPath, string guestPath)
    {
        if (string.IsNullOrWhiteSpace(hostPath)) throw new ArgumentException("A host source path is required.", nameof(hostPath));
        if (string.IsNullOrWhiteSpace(guestPath)) throw new ArgumentException("A guest destination path is required.", nameof(guestPath));
        lock (_sync) { ThrowIfDisposed(); (_copyFileToGuest ?? throw new NotSupportedException("Host-to-guest file copy is unavailable for this session."))(hostPath, guestPath); }
    }

    /// <summary>Copies a guest directory tree to a host filesystem path and waits for completion.</summary>
    /// <remarks>Recursive and follow-link flags require VirtualBox 7.0 or later.</remarks>
    public void CopyDirectoryFromGuest(string guestPath, string hostPath,
        VirtualBoxGuestDirectoryCopyOptions options = VirtualBoxGuestDirectoryCopyOptions.None)
    {
        if (string.IsNullOrWhiteSpace(guestPath)) throw new ArgumentException("A guest source directory is required.", nameof(guestPath));
        if (string.IsNullOrWhiteSpace(hostPath)) throw new ArgumentException("A host destination directory is required.", nameof(hostPath));
        const VirtualBoxGuestDirectoryCopyOptions all = VirtualBoxGuestDirectoryCopyOptions.CopyIntoExisting |
            VirtualBoxGuestDirectoryCopyOptions.Recursive | VirtualBoxGuestDirectoryCopyOptions.FollowLinks;
        if ((options & ~all) != 0) throw new ArgumentOutOfRangeException(nameof(options));
        lock (_sync) { ThrowIfDisposed(); (_copyDirectoryFromGuest ?? throw new NotSupportedException("Guest-to-host directory copy is unavailable for this session."))(guestPath, hostPath, options); }
    }

    /// <summary>Copies a host directory tree to a guest filesystem path and waits for completion.</summary>
    /// <remarks>Recursive and follow-link flags require VirtualBox 7.0 or later.</remarks>
    public void CopyDirectoryToGuest(string hostPath, string guestPath,
        VirtualBoxGuestDirectoryCopyOptions options = VirtualBoxGuestDirectoryCopyOptions.None)
    {
        if (string.IsNullOrWhiteSpace(hostPath)) throw new ArgumentException("A host source directory is required.", nameof(hostPath));
        if (string.IsNullOrWhiteSpace(guestPath)) throw new ArgumentException("A guest destination directory is required.", nameof(guestPath));
        const VirtualBoxGuestDirectoryCopyOptions all = VirtualBoxGuestDirectoryCopyOptions.CopyIntoExisting |
            VirtualBoxGuestDirectoryCopyOptions.Recursive | VirtualBoxGuestDirectoryCopyOptions.FollowLinks;
        if ((options & ~all) != 0) throw new ArgumentOutOfRangeException(nameof(options));
        lock (_sync) { ThrowIfDisposed(); (_copyDirectoryToGuest ?? throw new NotSupportedException("Host-to-guest directory copy is unavailable for this session."))(hostPath, guestPath, options); }
    }

    /// <summary>Creates a guest directory. The default mode grants read/write/execute to user, group and others.</summary>
    public void CreateDirectory(string path, uint mode = 511, bool createParents = false)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest directory path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); (_createDirectory ?? throw new NotSupportedException("Guest directory creation is unavailable for this session."))(path, mode, createParents); }
    }

    /// <summary>Removes an empty guest directory.</summary>
    public void RemoveDirectory(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest directory path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); (_removeDirectory ?? throw new NotSupportedException("Guest directory removal is unavailable for this session."))(path); }
    }

    /// <summary>Recursively removes a guest directory and waits for completion.</summary>
    public void RemoveDirectoryRecursive(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest directory path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); (_removeDirectoryRecursive ?? throw new NotSupportedException("Recursive guest directory removal is unavailable for this session."))(path); }
    }

    /// <summary>Removes a guest filesystem object (file or directory).</summary>
    public void RemoveFileSystemObject(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest filesystem path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); (_removeFileSystemObject ?? throw new NotSupportedException("Guest filesystem-object removal is unavailable for this session."))(path); }
    }

    /// <summary>Gets guest filesystem metadata for a file or other filesystem object.</summary>
    public VirtualBoxGuestFileInformation GetFileInformation(string path, bool followSymlinks = true)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest filesystem path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); return (_getFileInformation ?? throw new NotSupportedException("Guest filesystem metadata queries are unavailable for this session."))(path, followSymlinks); }
    }

    /// <summary>Lists guest directory entries matching a DOS/NT wildcard filter.</summary>
    public IReadOnlyList<VirtualBoxGuestDirectoryEntry> GetDirectoryContents(string path, string filter = "*")
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest directory path is required.", nameof(path));
        if (filter is null) throw new ArgumentNullException(nameof(filter));
        lock (_sync) { ThrowIfDisposed(); return (_getDirectoryContents ?? throw new NotSupportedException("Guest directory enumeration is unavailable for this session."))(path, filter); }
    }

    /// <summary>Creates a guest symbolic link. Guest Additions may report E_NOTIMPL on unsupported guests.</summary>
    public void CreateSymbolicLink(string path, string target, VirtualBoxGuestSymbolicLinkType type = VirtualBoxGuestSymbolicLinkType.Unknown)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest symbolic-link path is required.", nameof(path));
        if (string.IsNullOrWhiteSpace(target)) throw new ArgumentException("A guest symbolic-link target is required.", nameof(target));
        if (!Enum.IsDefined(typeof(VirtualBoxGuestSymbolicLinkType), type)) throw new ArgumentOutOfRangeException(nameof(type));
        lock (_sync) { ThrowIfDisposed(); (_createSymbolicLink ?? throw new NotSupportedException("Guest symbolic-link creation is unavailable for this session."))(path, target, type); }
    }

    /// <summary>Checks whether a guest path identifies a symbolic link.</summary>
    public bool SymbolicLinkExists(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest symbolic-link path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); return (_symbolicLinkExists ?? throw new NotSupportedException("Guest symbolic-link queries are unavailable for this session."))(path); }
    }

    /// <summary>Reads the target path stored in a guest symbolic link.</summary>
    public string ReadSymbolicLink(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest symbolic-link path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); return (_readSymbolicLink ?? throw new NotSupportedException("Guest symbolic-link reads are unavailable for this session."))(path); }
    }

    /// <summary>Renames a guest filesystem object. Replacement is opt-in and does not replace directories.</summary>
    public void RenameFileSystemObject(string oldPath, string newPath, bool replace = false)
    {
        if (string.IsNullOrWhiteSpace(oldPath)) throw new ArgumentException("A guest source path is required.", nameof(oldPath));
        if (string.IsNullOrWhiteSpace(newPath)) throw new ArgumentException("A guest destination path is required.", nameof(newPath));
        lock (_sync) { ThrowIfDisposed(); (_renameFileSystemObject ?? throw new NotSupportedException("Guest filesystem-object rename is unavailable for this session."))(oldPath, newPath, replace); }
    }

    /// <summary>Moves a guest filesystem object, optionally replacing the destination, following links, or allowing directory moves.</summary>
    public void MoveFileSystemObject(string sourcePath, string destinationPath,
        VirtualBoxGuestFileSystemObjectMoveOptions options = VirtualBoxGuestFileSystemObjectMoveOptions.None)
    {
        if (string.IsNullOrWhiteSpace(sourcePath)) throw new ArgumentException("A guest source path is required.", nameof(sourcePath));
        if (string.IsNullOrWhiteSpace(destinationPath)) throw new ArgumentException("A guest destination path is required.", nameof(destinationPath));
        const VirtualBoxGuestFileSystemObjectMoveOptions all = VirtualBoxGuestFileSystemObjectMoveOptions.Replace |
            VirtualBoxGuestFileSystemObjectMoveOptions.FollowLinks | VirtualBoxGuestFileSystemObjectMoveOptions.AllowDirectoryMoves;
        if ((options & ~all) != 0) throw new ArgumentOutOfRangeException(nameof(options));
        lock (_sync)
        {
            ThrowIfDisposed();
            (_moveFileSystemObject ?? throw new NotSupportedException("Guest filesystem-object moves are unavailable for this session."))(sourcePath, destinationPath, options);
        }
    }

    /// <summary>Copies a file from one guest path to another and waits for the Guest Control progress result.</summary>
    public void CopyFile(string sourcePath, string destinationPath,
        VirtualBoxGuestFileCopyOptions options = VirtualBoxGuestFileCopyOptions.None)
    {
        if (string.IsNullOrWhiteSpace(sourcePath)) throw new ArgumentException("A guest source path is required.", nameof(sourcePath));
        if (string.IsNullOrWhiteSpace(destinationPath)) throw new ArgumentException("A guest destination path is required.", nameof(destinationPath));
        const VirtualBoxGuestFileCopyOptions all = VirtualBoxGuestFileCopyOptions.NoReplace |
            VirtualBoxGuestFileCopyOptions.FollowLinks | VirtualBoxGuestFileCopyOptions.Update;
        if ((options & ~all) != 0) throw new ArgumentOutOfRangeException(nameof(options));
        lock (_sync) { ThrowIfDisposed(); (_copyFile ?? throw new NotSupportedException("Guest-to-guest file copy is unavailable for this session."))(sourcePath, destinationPath, options); }
    }

    /// <summary>Copies a guest directory tree to another guest path.</summary>
    /// <remarks>Recursive and follow-link options require VirtualBox 7.0 or later; VirtualBox 6.1 supports CopyIntoExisting only.</remarks>
    public void CopyDirectory(string sourcePath, string destinationPath,
        VirtualBoxGuestDirectoryCopyOptions options = VirtualBoxGuestDirectoryCopyOptions.None)
    {
        if (string.IsNullOrWhiteSpace(sourcePath)) throw new ArgumentException("A guest source directory is required.", nameof(sourcePath));
        if (string.IsNullOrWhiteSpace(destinationPath)) throw new ArgumentException("A guest destination directory is required.", nameof(destinationPath));
        const VirtualBoxGuestDirectoryCopyOptions all = VirtualBoxGuestDirectoryCopyOptions.CopyIntoExisting |
            VirtualBoxGuestDirectoryCopyOptions.Recursive | VirtualBoxGuestDirectoryCopyOptions.FollowLinks;
        if ((options & ~all) != 0) throw new ArgumentOutOfRangeException(nameof(options));
        lock (_sync) { ThrowIfDisposed(); (_copyDirectory ?? throw new NotSupportedException("Guest-to-guest directory copy is unavailable for this session."))(sourcePath, destinationPath, options); }
    }

    /// <summary>Copies multiple guest files and/or directories to a host destination.</summary>
    /// <remarks>Sources, filters and flags are parallel arrays. Filters use DOS/NT wildcards; flags are passed to Guest Additions as comma-separated per-source strings.</remarks>
    public void CopyFromGuest(IEnumerable<string> sources, IEnumerable<string> filters, IEnumerable<string> flags, string destination)
    {
        var values = ValidateGuestBatchCopyArguments(sources, filters, flags, destination, nameof(sources), nameof(destination));
        lock (_sync) { ThrowIfDisposed(); (_copyFromGuest ?? throw new NotSupportedException("Bulk guest-to-host copy is unavailable for this session."))(values.Sources, values.Filters, values.Flags, destination); }
    }

    /// <summary>Copies multiple host files and/or directories to a guest destination.</summary>
    /// <remarks>Sources, filters and flags are parallel arrays. Filters use DOS/NT wildcards; flags are passed to Guest Additions as comma-separated per-source strings.</remarks>
    public void CopyToGuest(IEnumerable<string> sources, IEnumerable<string> filters, IEnumerable<string> flags, string destination)
    {
        var values = ValidateGuestBatchCopyArguments(sources, filters, flags, destination, nameof(sources), nameof(destination));
        lock (_sync) { ThrowIfDisposed(); (_copyToGuest ?? throw new NotSupportedException("Bulk host-to-guest copy is unavailable for this session."))(values.Sources, values.Filters, values.Flags, destination); }
    }

    private static (string[] Sources, string[] Filters, string[] Flags) ValidateGuestBatchCopyArguments(
        IEnumerable<string> sources, IEnumerable<string> filters, IEnumerable<string> flags, string destination,
        string sourceParameterName, string destinationParameterName)
    {
        if (sources is null) throw new ArgumentNullException(sourceParameterName);
        if (filters is null) throw new ArgumentNullException(nameof(filters));
        if (flags is null) throw new ArgumentNullException(nameof(flags));
        if (string.IsNullOrWhiteSpace(destination)) throw new ArgumentException("A copy destination path is required.", destinationParameterName);
        var sourceArray = sources.ToArray(); var filterArray = filters.ToArray(); var flagArray = flags.ToArray();
        if (sourceArray.Length == 0) throw new ArgumentException("At least one copy source is required.", sourceParameterName);
        if (sourceArray.Length != filterArray.Length || sourceArray.Length != flagArray.Length)
            throw new ArgumentException("Sources, filters and flags must contain the same number of entries.");
        if (sourceArray.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("Copy source paths cannot be empty.", sourceParameterName);
        if (filterArray.Any(value => value is null) || flagArray.Any(value => value is null))
            throw new ArgumentException("Filter and flag entries cannot be null; use an empty string when no value is required.");
        return (sourceArray, filterArray, flagArray);
    }

    /// <summary>Reads the complete guest file into a byte array using bounded chunks.</summary>
    public byte[] ReadFile(string path, uint bufferSize = 65536, uint timeoutMilliseconds = 30000)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest file path is required.", nameof(path));
        if (bufferSize == 0) throw new ArgumentOutOfRangeException(nameof(bufferSize));
        lock (_sync) { ThrowIfDisposed(); return (_readFile ?? throw new NotSupportedException("Guest file reading is unavailable for this session."))(path, bufferSize, timeoutMilliseconds); }
    }

    /// <summary>Creates or replaces a guest file and writes all supplied bytes using bounded chunks.</summary>
    public long WriteFile(string path, byte[] contents, uint creationMode = 0, uint bufferSize = 65536, uint timeoutMilliseconds = 30000)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest file path is required.", nameof(path));
        if (contents is null) throw new ArgumentNullException(nameof(contents));
        if (bufferSize == 0) throw new ArgumentOutOfRangeException(nameof(bufferSize));
        lock (_sync) { ThrowIfDisposed(); return (_writeFile ?? throw new NotSupportedException("Guest file writing is unavailable for this session."))(path, contents, creationMode, bufferSize, timeoutMilliseconds); }
    }

    /// <summary>Changes the length of an existing guest file, truncating or extending it as required.</summary>
    public void SetFileSize(string path, long size)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest file path is required.", nameof(path));
        if (size < 0) throw new ArgumentOutOfRangeException(nameof(size));
        lock (_sync) { ThrowIfDisposed(); (_setFileSize ?? throw new NotSupportedException("Guest file resizing is unavailable for this session."))(path, size); }
    }

    /// <summary>Reads up to <paramref name="count"/> bytes from an explicit 64-bit guest-file offset.</summary>
    public byte[] ReadFileAt(string path, long offset, uint count, uint timeoutMilliseconds = 30000)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest file path is required.", nameof(path));
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
        if (count > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(count), "A single managed read cannot exceed Int32.MaxValue bytes.");
        lock (_sync) { ThrowIfDisposed(); return (_readFileAt ?? throw new NotSupportedException("Offset-based guest file reading is unavailable for this session."))(path, offset, count, timeoutMilliseconds); }
    }

    /// <summary>Writes all supplied bytes at an explicit 64-bit guest-file offset without changing the file's shared seek position.</summary>
    public long WriteFileAt(string path, long offset, byte[] contents, uint timeoutMilliseconds = 30000)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest file path is required.", nameof(path));
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
        if (contents is null) throw new ArgumentNullException(nameof(contents));
        _ = checked(offset + contents.LongLength);
        lock (_sync) { ThrowIfDisposed(); return (_writeFileAt ?? throw new NotSupportedException("Offset-based guest file writing is unavailable for this session."))(path, offset, contents, timeoutMilliseconds); }
    }

    /// <summary>Opens a persistent guest-file handle owned by this guest session.</summary>
    public VirtualBoxGuestFile OpenFile(string path, VirtualBoxGuestFileAccessMode accessMode = VirtualBoxGuestFileAccessMode.ReadWrite,
        VirtualBoxGuestFileOpenAction openAction = VirtualBoxGuestFileOpenAction.OpenExisting, uint creationMode = 0)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest file path is required.", nameof(path));
        if (!Enum.IsDefined(typeof(VirtualBoxGuestFileAccessMode), accessMode)) throw new ArgumentOutOfRangeException(nameof(accessMode));
        if (!Enum.IsDefined(typeof(VirtualBoxGuestFileOpenAction), openAction)) throw new ArgumentOutOfRangeException(nameof(openAction));
        lock (_sync)
        {
            ThrowIfDisposed();
            var file = (_openFile ?? throw new NotSupportedException("Persistent guest-file handles are unavailable for this session."))(path, accessMode, openAction, 0, creationMode);
            try { file.AttachOnDisposed(() => { lock (_sync) _files.Remove(file); }); _files.Add(file); return file; }
            catch { file.Dispose(); throw; }
        }
    }

    /// <summary>Opens a persistent guest-file handle with explicit sharing semantics.</summary>
    public VirtualBoxGuestFile OpenFileEx(string path,
        VirtualBoxGuestFileAccessMode accessMode = VirtualBoxGuestFileAccessMode.ReadWrite,
        VirtualBoxGuestFileOpenAction openAction = VirtualBoxGuestFileOpenAction.OpenExisting,
        VirtualBoxGuestFileSharingMode sharingMode = VirtualBoxGuestFileSharingMode.All,
        uint creationMode = 0)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest file path is required.", nameof(path));
        if (!Enum.IsDefined(typeof(VirtualBoxGuestFileAccessMode), accessMode)) throw new ArgumentOutOfRangeException(nameof(accessMode));
        if (!Enum.IsDefined(typeof(VirtualBoxGuestFileOpenAction), openAction)) throw new ArgumentOutOfRangeException(nameof(openAction));
        if (!Enum.IsDefined(typeof(VirtualBoxGuestFileSharingMode), sharingMode)) throw new ArgumentOutOfRangeException(nameof(sharingMode));
        lock (_sync)
        {
            ThrowIfDisposed();
            var file = (_openFile ?? throw new NotSupportedException("Extended guest-file opening is unavailable for this session."))(path, accessMode, openAction, (int)sharingMode, creationMode);
            try { file.AttachOnDisposed(() => { lock (_sync) _files.Remove(file); }); _files.Add(file); return file; }
            catch { file.Dispose(); throw; }
        }
    }

    /// <summary>Creates a uniquely named temporary file in the guest and returns its full guest path.</summary>
    /// <remarks>The returned file handle is closed after its filename is read. Use <see cref="OpenFile"/> to reopen it. The template must contain at least one X; the first consecutive X group is replaced with random alphanumeric characters.</remarks>
    public string CreateTemporaryFile(string templateName, string path, uint mode = 384, bool secure = true)
    {
        if (string.IsNullOrWhiteSpace(templateName)) throw new ArgumentException("A temporary-file name template is required.", nameof(templateName));
        if (templateName.IndexOf('X') < 0) throw new ArgumentException("The temporary-file template must contain at least one X character.", nameof(templateName));
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest directory path is required.", nameof(path));
        lock (_sync)
        {
            ThrowIfDisposed();
            var createdPath = (_createTemporaryFile ?? throw new NotSupportedException("Guest temporary-file creation is unavailable for this session."))(templateName, mode, path, secure);
            if (string.IsNullOrWhiteSpace(createdPath)) throw new InvalidOperationException("VirtualBox returned an empty temporary-file path.");
            return createdPath;
        }
    }

    /// <summary>Opens a persistent guest-directory handle for incremental enumeration.</summary>
    public VirtualBoxGuestDirectory OpenDirectory(string path, string filter = "*")
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest directory path is required.", nameof(path));
        if (filter is null) throw new ArgumentNullException(nameof(filter));
        lock (_sync)
        {
            ThrowIfDisposed();
            var directory = (_openDirectory ?? throw new NotSupportedException("Persistent guest-directory handles are unavailable for this session."))(path, filter);
            try { directory.AttachOnDisposed(() => { lock (_sync) _directories.Remove(directory); }); _directories.Add(directory); return directory; }
            catch { directory.Dispose(); throw; }
        }
    }

    /// <summary>Checks whether any guest filesystem object exists at the supplied path.</summary>
    public bool FileSystemObjectExists(string path, bool followSymlinks = false)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest filesystem-object path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); return (_fileSystemObjectExists ?? throw new NotSupportedException("Generic guest filesystem-object queries are unavailable for this session."))(path, followSymlinks); }
    }

    /// <summary>Creates a uniquely named temporary directory in the guest and returns its full path.</summary>
    public string CreateTemporaryDirectory(string templateName, string path = "", uint mode = 448, bool secure = false)
    {
        if (string.IsNullOrWhiteSpace(templateName) || templateName.IndexOf('X') < 0)
            throw new ArgumentException("The temporary-directory template must contain at least one 'X'.", nameof(templateName));
        if (path is null) throw new ArgumentNullException(nameof(path));
        lock (_sync) { ThrowIfDisposed(); return (_createTemporaryDirectory ?? throw new NotSupportedException("Guest temporary-directory creation is unavailable for this session."))(templateName, mode, path, secure); }
    }

    /// <summary>Schedules an environment-variable value for processes subsequently started in this guest session.</summary>
    public void ScheduleEnvironmentVariable(string name, string value)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("An environment-variable name is required.", nameof(name));
        if (value is null) throw new ArgumentNullException(nameof(value));
        lock (_sync) { ThrowIfDisposed(); (_scheduleEnvironmentVariable ?? throw new NotSupportedException("Guest environment scheduling is unavailable for this session."))(name, value); }
    }

    /// <summary>Removes a scheduled environment-variable override from this guest session.</summary>
    public void UnscheduleEnvironmentVariable(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("An environment-variable name is required.", nameof(name));
        lock (_sync) { ThrowIfDisposed(); (_unscheduleEnvironmentVariable ?? throw new NotSupportedException("Guest environment scheduling is unavailable for this session."))(name); }
    }

    /// <summary>Gets the base guest environment-variable value, excluding scheduled overrides.</summary>
    public string GetBaseEnvironmentVariable(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("An environment-variable name is required.", nameof(name));
        lock (_sync) { ThrowIfDisposed(); return (_getBaseEnvironmentVariable ?? throw new NotSupportedException("Guest base environment queries are unavailable for this session."))(name); }
    }

    /// <summary>Checks whether a variable exists in the base guest environment.</summary>
    public bool BaseEnvironmentVariableExists(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("An environment-variable name is required.", nameof(name));
        lock (_sync) { ThrowIfDisposed(); return (_baseEnvironmentVariableExists ?? throw new NotSupportedException("Guest base environment queries are unavailable for this session."))(name); }
    }

    private void ThrowIfDisposed()
    { if (_lease is null) throw new ObjectDisposedException(nameof(VirtualBoxGuestSession)); }

    internal void AttachOnDisposed(Action callback)
    { lock (_sync) { ThrowIfDisposed(); _onDisposed = callback; } }

    public void Close() => Dispose();

    public void Dispose()
    {
        IDisposable? lease; Action? callback; VirtualBoxGuestProcess[] processes; VirtualBoxGuestFile[] files; VirtualBoxGuestDirectory[] directories; VirtualBoxGuestSessionEventSubscription[] eventSubscriptions;
        lock (_sync)
        {
            lease = _lease; _lease = null; callback = _onDisposed; _onDisposed = null;
            processes = _processes.ToArray(); _processes.Clear();
            files = _files.ToArray(); _files.Clear();
            directories = _directories.ToArray(); _directories.Clear();
            eventSubscriptions = _eventSubscriptions.ToArray(); _eventSubscriptions.Clear();
        }
        if (lease is null) return;
        Exception? failure = null;
        foreach (var subscription in eventSubscriptions)
        {
            try { subscription.Dispose(); } catch (Exception ex) { failure ??= ex; }
        }
        foreach (var directory in directories)
        {
            try { directory.Dispose(); } catch (Exception ex) { failure ??= ex; }
        }
        foreach (var file in files)
        {
            try { file.Dispose(); } catch (Exception ex) { failure ??= ex; }
        }
        foreach (var process in processes)
        {
            try { process.Dispose(); } catch (Exception ex) { failure ??= ex; }
        }
        try { _close(); } catch (Exception ex) { failure ??= ex; }
        try { lease.Dispose(); } catch (Exception ex) { failure ??= ex; }
        try { callback?.Invoke(); } catch (Exception ex) { failure ??= ex; }
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
