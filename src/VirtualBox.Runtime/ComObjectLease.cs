using System;
using System.Threading;

namespace VirtualBox.Runtime;

/// <summary>
/// Owns a runtime-callable COM wrapper. QueryInterface creates an independently
/// owned lease, so the returned interface remains valid after this lease is disposed.
/// </summary>
public sealed class ComObjectLease<T> : IDisposable where T : class
{
    private readonly object _sync = new();
    private T? _value;

    public ComObjectLease(T value) => _value = value ?? throw new ArgumentNullException(nameof(value));

    public T Value
    {
        get
        {
            lock (_sync)
                return _value ?? throw new ObjectDisposedException(nameof(ComObjectLease<T>));
        }
    }

    /// <summary>
    /// Queries the leased COM object for a release-matched interface and returns
    /// a separately disposable lease over its runtime-callable wrapper.
    /// </summary>
    /// <typeparam name="TInterface">A COM interface with an explicit Guid attribute.</typeparam>
    public ComObjectLease<TInterface> QueryInterface<TInterface>() where TInterface : class
    {
        ComInterfaceReference reference;
        lock (_sync)
        {
            var value = _value ?? throw new ObjectDisposedException(nameof(ComObjectLease<T>));
            reference = ComInterfaceReference.FromObject(value);
        }

        using (reference)
        using (var typed = reference.QueryInterface<TInterface>())
        {
            var wrapper = typed.GetRuntimeCallableWrapper<TInterface>();
            return new ComObjectLease<TInterface>(wrapper);
        }
    }

    public void Dispose()
    {
        T? value;
        lock (_sync)
        {
            value = _value;
            _value = null;
        }

        ComObjectMarshaller.Release(value);
    }
}
