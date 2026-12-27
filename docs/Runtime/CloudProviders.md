# Cloud providers

VirtualBox 6.1 and later expose cloud provider metadata through `IVirtualBox.CloudProviderManager` and `ICloudProviderManager.Providers`. `VirtualBoxConnection.GetCloudProviders()` and PowerShell `Get-VBoxCloudProvider` return each provider's ID, display name, short name, supported profile names, and supported property names.

```powershell
Get-VBoxCloudProvider | Format-Table Id, Name, ShortName
Get-VBoxCloudProvider | Where-Object Id -eq 'OCI' | Select-Object -ExpandProperty SupportedPropertyNames
```

The implementation reads SAFEARRAYs of provider interfaces and BSTR capability arrays, then copies the data into immutable managed values. The generated COM signatures are verified for VirtualBox 6.1.4, 7.0.6, 7.1.8, and 7.2.24. The cloud provider manager is available in all four supported releases.
