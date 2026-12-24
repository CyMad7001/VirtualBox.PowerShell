using System;
using System.Collections.Generic;
using System.Security;

namespace VirtualBox.Runtime;

/// <summary>CPU architecture requested when creating a virtual machine.</summary>
public enum VirtualBoxPlatformArchitecture
{
    /// <summary>Use the host's architecture where the API requires an explicit platform.</summary>
    Host = 0,
    X86 = 1,
    ARM = 2
}

/// <summary>Release-neutral options for creating an unregistered VirtualBox machine.</summary>
/// <remarks>
/// Encrypted creation is supported by VirtualBox 7.0 and later. The password is accepted as a
/// SecureString and marshalled directly to a zero-freed BSTR; callers retain ownership of the
/// supplied SecureString. VirtualBox 6.1 does not expose encryption parameters.
/// Register the returned machine separately with VirtualBoxConnection.RegisterMachine.
/// </remarks>
public sealed class VirtualBoxMachineCreateOptions
{
    public VirtualBoxMachineCreateOptions(
        string name,
        string osTypeId,
        string? settingsFile = null,
        IEnumerable<string>? groups = null,
        string? flags = null,
        VirtualBoxPlatformArchitecture platformArchitecture = VirtualBoxPlatformArchitecture.Host,
        string? encryptionCipher = null,
        string? encryptionPasswordId = null,
        SecureString? encryptionPassword = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A machine name is required.", nameof(name));
        if (string.IsNullOrWhiteSpace(osTypeId)) throw new ArgumentException("An operating-system type identifier is required.", nameof(osTypeId));
        if (!Enum.IsDefined(typeof(VirtualBoxPlatformArchitecture), platformArchitecture))
            throw new ArgumentOutOfRangeException(nameof(platformArchitecture), platformArchitecture, "Unknown platform architecture.");
        var groupValues = new List<string>();
        if (groups is not null)
        {
            foreach (var group in groups)
            {
                if (group is null) throw new ArgumentException("Machine group paths cannot contain null values.", nameof(groups));
                groupValues.Add(group);
            }
        }
        Name = name;
        OSTypeId = osTypeId;
        SettingsFile = settingsFile;
        Groups = groupValues.AsReadOnly();
        Flags = flags ?? string.Empty;
        PlatformArchitecture = platformArchitecture;

        var hasCipher = !string.IsNullOrWhiteSpace(encryptionCipher);
        var hasPasswordId = !string.IsNullOrWhiteSpace(encryptionPasswordId);
        var hasPassword = encryptionPassword is not null;
        if (hasCipher != hasPasswordId || hasCipher != hasPassword)
            throw new ArgumentException("Encrypted creation requires a cipher, password identifier and non-empty SecureString password together.");
        if (hasPassword && encryptionPassword!.Length == 0)
            throw new ArgumentException("The encryption password must not be empty.", nameof(encryptionPassword));
        if (hasCipher &&
            !string.Equals(encryptionCipher, "AES-128", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(encryptionCipher, "AES-256", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("VirtualBox VM encryption supports AES-128 or AES-256. Disk-image cipher identifiers are not valid VM encryption ciphers.", nameof(encryptionCipher));
        if ((encryptionCipher is not null && !hasCipher) || (encryptionPasswordId is not null && !hasPasswordId))
            throw new ArgumentException("Encryption cipher and password identifier must not be empty or whitespace.");

        EncryptionCipher = hasCipher ? encryptionCipher! : string.Empty;
        EncryptionPasswordId = hasPasswordId ? encryptionPasswordId! : string.Empty;
        EncryptionPassword = encryptionPassword;
    }

    public string Name { get; }
    public string OSTypeId { get; }
    public string? SettingsFile { get; }
    public IReadOnlyList<string> Groups { get; }
    public string Flags { get; }
    public VirtualBoxPlatformArchitecture PlatformArchitecture { get; }
    public string EncryptionCipher { get; }
    public string EncryptionPasswordId { get; }
    /// <summary>The caller owns and must dispose this SecureString.</summary>
    public SecureString? EncryptionPassword { get; }
    internal bool IsEncrypted => EncryptionPassword is not null;
}
