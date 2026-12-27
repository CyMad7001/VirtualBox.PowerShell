namespace VirtualBox.Runtime;

/// <summary>Immutable snapshot of virtual machine audio configuration.</summary>
public sealed class VirtualBoxMachineAudioConfiguration
{
    public VirtualBoxMachineAudioConfiguration(bool enabled,bool enabledIn,bool enabledOut,string audioController,string audioCodec,string audioDriver)
    {
        Enabled=enabled; EnabledIn=enabledIn; EnabledOut=enabledOut;
        AudioController=audioController??string.Empty; AudioCodec=audioCodec??string.Empty; AudioDriver=audioDriver??string.Empty;
    }
    public bool Enabled { get; }
    public bool EnabledIn { get; }
    public bool EnabledOut { get; }
    public string AudioController { get; }
    public string AudioCodec { get; }
    public string AudioDriver { get; }
}
