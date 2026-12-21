using System;
using System.Threading;

namespace VirtualBox.Runtime;

public sealed class ComObjectLease<T> : IDisposable where T : class
{
    private T? _value;

    public ComObjectLease(T value) => _value = value ?? throw new ArgumentNullException(nameof(value));

    public T Value => _value ?? throw new ObjectDisposedException(nameof(ComObjectLease<T>));

    public void Dispose()
    {
        var value = Interlocked.Exchange(ref _value, null);
        ComObjectMarshaller.Release(value);
    }
}
