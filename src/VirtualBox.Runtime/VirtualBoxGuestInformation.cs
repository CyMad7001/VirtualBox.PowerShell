namespace VirtualBox.Runtime;

/// <summary>Immutable live guest OS and Guest Additions information.</summary>
public sealed class VirtualBoxGuestInformation
{
    public VirtualBoxGuestInformation(string osTypeId,string additionsVersion,uint additionsRevision,string additionsRunLevel)
    { OSTypeId=osTypeId??string.Empty;AdditionsVersion=additionsVersion??string.Empty;AdditionsRevision=additionsRevision;AdditionsRunLevel=additionsRunLevel??string.Empty; }
    public string OSTypeId { get; }
    public string AdditionsVersion { get; }
    public uint AdditionsRevision { get; }
    public string AdditionsRunLevel { get; }
}
