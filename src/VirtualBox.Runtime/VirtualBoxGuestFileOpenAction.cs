namespace VirtualBox.Runtime;

/// <summary>Action used when opening a guest file.</summary>
public enum VirtualBoxGuestFileOpenAction
{
    OpenExisting = 1,
    OpenOrCreate = 2,
    CreateNew = 3,
    CreateOrReplace = 4,
    OpenExistingTruncated = 5,
    AppendOrCreate = 99
}
