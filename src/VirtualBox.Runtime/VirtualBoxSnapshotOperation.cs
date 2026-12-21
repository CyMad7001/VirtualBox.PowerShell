using System;

namespace VirtualBox.Runtime;

public sealed class VirtualBoxSnapshotOperation : IDisposable
{
    internal VirtualBoxSnapshotOperation(string snapshotId, VirtualBoxProgress progress)
    {
        SnapshotId = snapshotId;
        Progress = progress;
    }

    public string SnapshotId { get; }
    public VirtualBoxProgress Progress { get; }

    public void Dispose() => Progress.Dispose();
}
