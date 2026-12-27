using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Creates and inserts a machine USB-device filter at a zero-based position.</summary>
    /// <remarks>Registered machines are write-locked and saved automatically. For an unregistered machine, call <see cref="SaveSettings"/> after configuration changes.</remarks>
    public void AddUsbDeviceFilter(VirtualBoxMachineUsbDeviceFilterOptions options, uint position)
    {
        if (options is null) throw new ArgumentNullException(nameof(options));
        options.Validate();

        if (IsRegistered)
        {
            ExecuteWrite(
                mutable => AddV61(mutable, options, position),
                mutable => AddV70(mutable, options, position),
                mutable => AddV71(mutable, options, position),
                mutable => AddV72(mutable, options, position));
            return;
        }

        var dispatch = GetDispatchContext(Adapter);
        switch (dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": AddV61((VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject, options, position); break;
            case "VirtualBox.Interop.V7_0_6": AddV70((VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject, options, position); break;
            case "VirtualBox.Interop.V7_1_8": AddV71((VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject, options, position); break;
            case "VirtualBox.Interop.V7_2_24": AddV72((VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject, options, position); break;
            default: throw new NotSupportedException("The machine COM interface does not match a supported VirtualBox release family.");
        }
    }

    /// <summary>Updates a machine USB-device filter at its current zero-based position.</summary>
    /// <remarks>Registered machines are write-locked and saved automatically. Null optional match expressions preserve their current values; empty strings clear them.</remarks>
    public void UpdateUsbDeviceFilter(uint position, VirtualBoxMachineUsbDeviceFilterOptions options)
    {
        if (options is null) throw new ArgumentNullException(nameof(options));
        options.Validate();

        if (IsRegistered)
        {
            ExecuteWrite(
                mutable => UpdateV61(mutable, position, options),
                mutable => UpdateV70(mutable, position, options),
                mutable => UpdateV71(mutable, position, options),
                mutable => UpdateV72(mutable, position, options));
            return;
        }

        var dispatch = GetDispatchContext(Adapter);
        switch (dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": UpdateV61((VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject, position, options); break;
            case "VirtualBox.Interop.V7_0_6": UpdateV70((VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject, position, options); break;
            case "VirtualBox.Interop.V7_1_8": UpdateV71((VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject, position, options); break;
            case "VirtualBox.Interop.V7_2_24": UpdateV72((VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject, position, options); break;
            default: throw new NotSupportedException("The machine COM interface does not match a supported VirtualBox release family.");
        }
    }

    /// <summary>Removes a machine USB-device filter at the specified zero-based position.</summary>
    /// <remarks>Registered machines are write-locked and saved automatically.</remarks>
    public void RemoveUsbDeviceFilter(uint position)
    {
        if (IsRegistered)
        {
            ExecuteWrite(
                mutable => RemoveV61(mutable, position),
                mutable => RemoveV70(mutable, position),
                mutable => RemoveV71(mutable, position),
                mutable => RemoveV72(mutable, position));
            return;
        }

        var dispatch = GetDispatchContext(Adapter);
        switch (dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": RemoveV61((VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject, position); break;
            case "VirtualBox.Interop.V7_0_6": RemoveV70((VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject, position); break;
            case "VirtualBox.Interop.V7_1_8": RemoveV71((VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject, position); break;
            case "VirtualBox.Interop.V7_2_24": RemoveV72((VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject, position); break;
            default: throw new NotSupportedException("The machine COM interface does not match a supported VirtualBox release family.");
        }
    }

    private static void AddV61(VirtualBox.Interop.V6_1_4.IMachine machine, VirtualBoxMachineUsbDeviceFilterOptions options, uint position) =>
        AddMachineUsbDeviceFilter(machine, options, position,
            item => { var hr = item.USBDeviceFilters(out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V6_1_4.IUSBDeviceFilters>(pointer),
            (filters, name) => { var hr = filters.CreateDeviceFilter(name, out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V6_1_4.IUSBDeviceFilter>(pointer),
            (filter, value) => filter.VendorId(value), (filter, value) => filter.ProductId(value),
            (filter, value) => filter.Revision(value), (filter, value) => filter.Manufacturer(value),
            (filter, value) => filter.Product(value), (filter, value) => filter.SerialNumber(value),
            (filter, value) => filter.Port(value), (filter, value) => filter.Remote(value),
            (filter, value) => filter.Active(value), (filter, value) => filter.MaskedInterfaces(value),
            (filters, index, pointer) => filters.InsertDeviceFilter(index, pointer), "6.1");

    private static void AddV70(VirtualBox.Interop.V7_0_6.IMachine machine, VirtualBoxMachineUsbDeviceFilterOptions options, uint position) =>
        AddMachineUsbDeviceFilter(machine, options, position,
            item => { var hr = item.USBDeviceFilters(out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_0_6.IUSBDeviceFilters>(pointer),
            (filters, name) => { var hr = filters.CreateDeviceFilter(name, out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_0_6.IUSBDeviceFilter>(pointer),
            (filter, value) => filter.VendorId(value), (filter, value) => filter.ProductId(value),
            (filter, value) => filter.Revision(value), (filter, value) => filter.Manufacturer(value),
            (filter, value) => filter.Product(value), (filter, value) => filter.SerialNumber(value),
            (filter, value) => filter.Port(value), (filter, value) => filter.Remote(value),
            (filter, value) => filter.Active(value), (filter, value) => filter.MaskedInterfaces(value),
            (filters, index, pointer) => filters.InsertDeviceFilter(index, pointer), "7.0");

    private static void AddV71(VirtualBox.Interop.V7_1_8.IMachine machine, VirtualBoxMachineUsbDeviceFilterOptions options, uint position) =>
        AddMachineUsbDeviceFilter(machine, options, position,
            item => { var hr = item.USBDeviceFilters(out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_1_8.IUSBDeviceFilters>(pointer),
            (filters, name) => { var hr = filters.CreateDeviceFilter(name, out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_1_8.IUSBDeviceFilter>(pointer),
            (filter, value) => filter.VendorId(value), (filter, value) => filter.ProductId(value),
            (filter, value) => filter.Revision(value), (filter, value) => filter.Manufacturer(value),
            (filter, value) => filter.Product(value), (filter, value) => filter.SerialNumber(value),
            (filter, value) => filter.Port(value), (filter, value) => filter.Remote(value),
            (filter, value) => filter.Active(value), (filter, value) => filter.MaskedInterfaces(value),
            (filters, index, pointer) => filters.InsertDeviceFilter(index, pointer), "7.1");

    private static void AddV72(VirtualBox.Interop.V7_2_24.IMachine machine, VirtualBoxMachineUsbDeviceFilterOptions options, uint position) =>
        AddMachineUsbDeviceFilter(machine, options, position,
            item => { var hr = item.USBDeviceFilters(out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_2_24.IUSBDeviceFilters>(pointer),
            (filters, name) => { var hr = filters.CreateDeviceFilter(name, out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_2_24.IUSBDeviceFilter>(pointer),
            (filter, value) => filter.VendorId(value), (filter, value) => filter.ProductId(value),
            (filter, value) => filter.Revision(value), (filter, value) => filter.Manufacturer(value),
            (filter, value) => filter.Product(value), (filter, value) => filter.SerialNumber(value),
            (filter, value) => filter.Port(value), (filter, value) => filter.Remote(value),
            (filter, value) => filter.Active(value), (filter, value) => filter.MaskedInterfaces(value),
            (filters, index, pointer) => filters.InsertDeviceFilter(index, pointer), "7.2");

    private static void UpdateV61(VirtualBox.Interop.V6_1_4.IMachine machine, uint position, VirtualBoxMachineUsbDeviceFilterOptions options) =>
        UpdateMachineUsbDeviceFilter(machine, position, options,
            item => { var hr = item.USBDeviceFilters(out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V6_1_4.IUSBDeviceFilters>(pointer),
            filters => { var hr = filters.DeviceFilters(out var pointer); return (hr, pointer); },
            array => ComSafeArrayMarshaller.ReadInterfaceArray<VirtualBox.Interop.V6_1_4.IUSBDeviceFilter>(array),
            (filter, value) => filter.Name(value), (filter, value) => filter.VendorId(value),
            (filter, value) => filter.ProductId(value), (filter, value) => filter.Revision(value),
            (filter, value) => filter.Manufacturer(value), (filter, value) => filter.Product(value),
            (filter, value) => filter.SerialNumber(value), (filter, value) => filter.Port(value),
            (filter, value) => filter.Remote(value), (filter, value) => filter.Active(value),
            (filter, value) => filter.MaskedInterfaces(value), "6.1");

    private static void UpdateV70(VirtualBox.Interop.V7_0_6.IMachine machine, uint position, VirtualBoxMachineUsbDeviceFilterOptions options) =>
        UpdateMachineUsbDeviceFilter(machine, position, options,
            item => { var hr = item.USBDeviceFilters(out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_0_6.IUSBDeviceFilters>(pointer),
            filters => { var hr = filters.DeviceFilters(out var pointer); return (hr, pointer); },
            array => ComSafeArrayMarshaller.ReadInterfaceArray<VirtualBox.Interop.V7_0_6.IUSBDeviceFilter>(array),
            (filter, value) => filter.Name(value), (filter, value) => filter.VendorId(value),
            (filter, value) => filter.ProductId(value), (filter, value) => filter.Revision(value),
            (filter, value) => filter.Manufacturer(value), (filter, value) => filter.Product(value),
            (filter, value) => filter.SerialNumber(value), (filter, value) => filter.Port(value),
            (filter, value) => filter.Remote(value), (filter, value) => filter.Active(value),
            (filter, value) => filter.MaskedInterfaces(value), "7.0");

    private static void UpdateV71(VirtualBox.Interop.V7_1_8.IMachine machine, uint position, VirtualBoxMachineUsbDeviceFilterOptions options) =>
        UpdateMachineUsbDeviceFilter(machine, position, options,
            item => { var hr = item.USBDeviceFilters(out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_1_8.IUSBDeviceFilters>(pointer),
            filters => { var hr = filters.DeviceFilters(out var pointer); return (hr, pointer); },
            array => ComSafeArrayMarshaller.ReadInterfaceArray<VirtualBox.Interop.V7_1_8.IUSBDeviceFilter>(array),
            (filter, value) => filter.Name(value), (filter, value) => filter.VendorId(value),
            (filter, value) => filter.ProductId(value), (filter, value) => filter.Revision(value),
            (filter, value) => filter.Manufacturer(value), (filter, value) => filter.Product(value),
            (filter, value) => filter.SerialNumber(value), (filter, value) => filter.Port(value),
            (filter, value) => filter.Remote(value), (filter, value) => filter.Active(value),
            (filter, value) => filter.MaskedInterfaces(value), "7.1");

    private static void UpdateV72(VirtualBox.Interop.V7_2_24.IMachine machine, uint position, VirtualBoxMachineUsbDeviceFilterOptions options) =>
        UpdateMachineUsbDeviceFilter(machine, position, options,
            item => { var hr = item.USBDeviceFilters(out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_2_24.IUSBDeviceFilters>(pointer),
            filters => { var hr = filters.DeviceFilters(out var pointer); return (hr, pointer); },
            array => ComSafeArrayMarshaller.ReadInterfaceArray<VirtualBox.Interop.V7_2_24.IUSBDeviceFilter>(array),
            (filter, value) => filter.Name(value), (filter, value) => filter.VendorId(value),
            (filter, value) => filter.ProductId(value), (filter, value) => filter.Revision(value),
            (filter, value) => filter.Manufacturer(value), (filter, value) => filter.Product(value),
            (filter, value) => filter.SerialNumber(value), (filter, value) => filter.Port(value),
            (filter, value) => filter.Remote(value), (filter, value) => filter.Active(value),
            (filter, value) => filter.MaskedInterfaces(value), "7.2");

    private static void RemoveV61(VirtualBox.Interop.V6_1_4.IMachine machine, uint position) =>
        RemoveMachineUsbDeviceFilter(machine, position,
            item => { var hr = item.USBDeviceFilters(out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V6_1_4.IUSBDeviceFilters>(pointer),
            (filters, index) => { var hr = filters.RemoveDeviceFilter(index, out var pointer); return (hr, pointer); }, "6.1");

    private static void RemoveV70(VirtualBox.Interop.V7_0_6.IMachine machine, uint position) =>
        RemoveMachineUsbDeviceFilter(machine, position,
            item => { var hr = item.USBDeviceFilters(out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_0_6.IUSBDeviceFilters>(pointer),
            (filters, index) => { var hr = filters.RemoveDeviceFilter(index, out var pointer); return (hr, pointer); }, "7.0");

    private static void RemoveV71(VirtualBox.Interop.V7_1_8.IMachine machine, uint position) =>
        RemoveMachineUsbDeviceFilter(machine, position,
            item => { var hr = item.USBDeviceFilters(out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_1_8.IUSBDeviceFilters>(pointer),
            (filters, index) => { var hr = filters.RemoveDeviceFilter(index, out var pointer); return (hr, pointer); }, "7.1");

    private static void RemoveV72(VirtualBox.Interop.V7_2_24.IMachine machine, uint position) =>
        RemoveMachineUsbDeviceFilter(machine, position,
            item => { var hr = item.USBDeviceFilters(out var pointer); return (hr, pointer); },
            pointer => ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_2_24.IUSBDeviceFilters>(pointer),
            (filters, index) => { var hr = filters.RemoveDeviceFilter(index, out var pointer); return (hr, pointer); }, "7.2");

    private static void AddMachineUsbDeviceFilter<TMachine, TFilters, TFilter>(
        TMachine machine, VirtualBoxMachineUsbDeviceFilterOptions options, uint position,
        Func<TMachine, (int Result, IntPtr Pointer)> getCollection,
        Func<IntPtr, TFilters> createCollection,
        Func<TFilters, IntPtr, (int Result, IntPtr Pointer)> createFilter,
        Func<IntPtr, TFilter> wrapFilter,
        Func<TFilter, IntPtr, int> setVendorId, Func<TFilter, IntPtr, int> setProductId,
        Func<TFilter, IntPtr, int> setRevision, Func<TFilter, IntPtr, int> setManufacturer,
        Func<TFilter, IntPtr, int> setProduct, Func<TFilter, IntPtr, int> setSerialNumber,
        Func<TFilter, IntPtr, int> setPort, Func<TFilter, IntPtr, int> setRemote,
        Func<TFilter, int, int> setActive, Func<TFilter, uint, int> setMaskedInterfaces,
        Func<TFilters, uint, IntPtr, int> insert, string version)
        where TFilters : class where TFilter : class
    {
        var response = getCollection(machine);
        if (response.Pointer == IntPtr.Zero)
        {
            HResult.ThrowIfFailed(response.Result, "IMachine.USBDeviceFilters");
            throw new InvalidOperationException("IMachine.USBDeviceFilters succeeded without returning IUSBDeviceFilters.");
        }
        var collection = createCollection(response.Pointer);
        try
        {
            HResult.ThrowIfFailed(response.Result, "IMachine.USBDeviceFilters");
            using var name = BStrHandle.Allocate(options.Name);
            var created = createFilter(collection, name.DangerousGetHandle());
            if (created.Result < 0)
            {
                if (created.Pointer != IntPtr.Zero) Marshal.Release(created.Pointer);
                HResult.ThrowIfFailed(created.Result, $"IUSBDeviceFilters.CreateDeviceFilter ({version})");
            }
            if (created.Pointer == IntPtr.Zero) throw new InvalidOperationException("CreateDeviceFilter succeeded without returning IUSBDeviceFilter.");
            var filter = wrapFilter(created.Pointer);
            try
            {
                SetMachineUsbFilterString(filter, options.VendorId, setVendorId, "IUSBDeviceFilter.VendorId");
                SetMachineUsbFilterString(filter, options.ProductId, setProductId, "IUSBDeviceFilter.ProductId");
                SetMachineUsbFilterString(filter, options.Revision, setRevision, "IUSBDeviceFilter.Revision");
                SetMachineUsbFilterString(filter, options.Manufacturer, setManufacturer, "IUSBDeviceFilter.Manufacturer");
                SetMachineUsbFilterString(filter, options.Product, setProduct, "IUSBDeviceFilter.Product");
                SetMachineUsbFilterString(filter, options.SerialNumber, setSerialNumber, "IUSBDeviceFilter.SerialNumber");
                SetMachineUsbFilterString(filter, options.Port, setPort, "IUSBDeviceFilter.Port");
                SetMachineUsbFilterString(filter, options.Remote, setRemote, "IUSBDeviceFilter.Remote");
                HResult.ThrowIfFailed(setActive(filter, options.Active ? 1 : 0), "IUSBDeviceFilter.Active");
                HResult.ThrowIfFailed(setMaskedInterfaces(filter, options.MaskedInterfaces), "IUSBDeviceFilter.MaskedInterfaces");
                var pointer = ComObjectMarshaller.GetInterfacePointer<TFilter>(filter);
                try { HResult.ThrowIfFailed(insert(collection, position, pointer), $"IUSBDeviceFilters.InsertDeviceFilter ({version})"); }
                finally { Marshal.Release(pointer); }
            }
            finally { ComObjectMarshaller.Release(filter); }
        }
        finally { ComObjectMarshaller.Release(collection); }
    }

    private static void UpdateMachineUsbDeviceFilter<TMachine, TFilters, TFilter>(
        TMachine machine, uint position, VirtualBoxMachineUsbDeviceFilterOptions options,
        Func<TMachine, (int Result, IntPtr Pointer)> getCollection,
        Func<IntPtr, TFilters> createCollection,
        Func<TFilters, (int Result, IntPtr Pointer)> getFilters,
        Func<ComSafeArrayHandle, IReadOnlyList<TFilter>> readFilters,
        Func<TFilter, IntPtr, int> setName, Func<TFilter, IntPtr, int> setVendorId,
        Func<TFilter, IntPtr, int> setProductId, Func<TFilter, IntPtr, int> setRevision,
        Func<TFilter, IntPtr, int> setManufacturer, Func<TFilter, IntPtr, int> setProduct,
        Func<TFilter, IntPtr, int> setSerialNumber, Func<TFilter, IntPtr, int> setPort,
        Func<TFilter, IntPtr, int> setRemote, Func<TFilter, int, int> setActive,
        Func<TFilter, uint, int> setMaskedInterfaces, string version)
        where TFilters : class where TFilter : class
    {
        var response = getCollection(machine);
        if (response.Pointer == IntPtr.Zero)
        {
            HResult.ThrowIfFailed(response.Result, "IMachine.USBDeviceFilters");
            throw new InvalidOperationException("IMachine.USBDeviceFilters succeeded without returning IUSBDeviceFilters.");
        }
        var collection = createCollection(response.Pointer);
        try
        {
            HResult.ThrowIfFailed(response.Result, "IMachine.USBDeviceFilters");
            var arrayResponse = getFilters(collection);
            if (arrayResponse.Pointer == IntPtr.Zero)
            {
                HResult.ThrowIfFailed(arrayResponse.Result, $"IUSBDeviceFilters.DeviceFilters ({version})");
                throw new InvalidOperationException("IUSBDeviceFilters.DeviceFilters succeeded without returning a SAFEARRAY.");
            }
            using var array = ComSafeArrayHandle.FromOwned(arrayResponse.Pointer);
            HResult.ThrowIfFailed(arrayResponse.Result, $"IUSBDeviceFilters.DeviceFilters ({version})");
            var filters = readFilters(array);
            try
            {
                if (position >= (uint)filters.Count)
                    throw new ArgumentOutOfRangeException(nameof(position), position, "The machine USB filter position is outside the current collection.");
                var filter = filters[(int)position];
                SetMachineUsbFilterString(filter, options.Name, setName, "IUSBDeviceFilter.Name");
                SetMachineUsbFilterString(filter, options.VendorId, setVendorId, "IUSBDeviceFilter.VendorId");
                SetMachineUsbFilterString(filter, options.ProductId, setProductId, "IUSBDeviceFilter.ProductId");
                SetMachineUsbFilterString(filter, options.Revision, setRevision, "IUSBDeviceFilter.Revision");
                SetMachineUsbFilterString(filter, options.Manufacturer, setManufacturer, "IUSBDeviceFilter.Manufacturer");
                SetMachineUsbFilterString(filter, options.Product, setProduct, "IUSBDeviceFilter.Product");
                SetMachineUsbFilterString(filter, options.SerialNumber, setSerialNumber, "IUSBDeviceFilter.SerialNumber");
                SetMachineUsbFilterString(filter, options.Port, setPort, "IUSBDeviceFilter.Port");
                SetMachineUsbFilterString(filter, options.Remote, setRemote, "IUSBDeviceFilter.Remote");
                HResult.ThrowIfFailed(setActive(filter, options.Active ? 1 : 0), "IUSBDeviceFilter.Active");
                HResult.ThrowIfFailed(setMaskedInterfaces(filter, options.MaskedInterfaces), "IUSBDeviceFilter.MaskedInterfaces");
            }
            finally { foreach (var filter in filters) ComObjectMarshaller.Release(filter); }
        }
        finally { ComObjectMarshaller.Release(collection); }
    }

    private static void RemoveMachineUsbDeviceFilter<TMachine, TFilters>(
        TMachine machine, uint position,
        Func<TMachine, (int Result, IntPtr Pointer)> getCollection,
        Func<IntPtr, TFilters> createCollection,
        Func<TFilters, uint, (int Result, IntPtr Pointer)> remove,
        string version)
        where TFilters : class
    {
        var response = getCollection(machine);
        if (response.Pointer == IntPtr.Zero)
        {
            HResult.ThrowIfFailed(response.Result, "IMachine.USBDeviceFilters");
            throw new InvalidOperationException("IMachine.USBDeviceFilters succeeded without returning IUSBDeviceFilters.");
        }
        var collection = createCollection(response.Pointer);
        try
        {
            HResult.ThrowIfFailed(response.Result, "IMachine.USBDeviceFilters");
            var removed = remove(collection, position);
            if (removed.Result < 0)
            {
                if (removed.Pointer != IntPtr.Zero) Marshal.Release(removed.Pointer);
                HResult.ThrowIfFailed(removed.Result, $"IUSBDeviceFilters.RemoveDeviceFilter ({version})");
            }
            if (removed.Pointer != IntPtr.Zero) Marshal.Release(removed.Pointer);
        }
        finally { ComObjectMarshaller.Release(collection); }
    }

    private static void SetMachineUsbFilterString<TFilter>(TFilter filter, string? value, Func<TFilter, IntPtr, int> setter, string operation)
        where TFilter : class
    {
        if (value is null) return;
        using var valueHandle = BStrHandle.Allocate(value);
        HResult.ThrowIfFailed(setter(filter, valueHandle.DangerousGetHandle()), operation);
    }
}
