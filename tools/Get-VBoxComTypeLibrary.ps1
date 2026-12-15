[CmdletBinding()]
param(
    [string] $OutputPath = (Join-Path (Get-Location) 'artifacts/com-typelib.json'),
    [string] $ProgId = 'VirtualBox.VirtualBox'
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -eq 'Core' -and -not $IsWindows) { throw 'COM type-library discovery requires Windows.' }
if ($PSVersionTable.PSEdition -eq 'Desktop' -and $env:OS -ne 'Windows_NT') { throw 'COM type-library discovery requires Windows.' }
$fullPath = [IO.Path]::GetFullPath($OutputPath)
New-Item -ItemType Directory -Path (Split-Path -Parent $fullPath) -Force | Out-Null
$typeLib = $null
$typeInfo = $null
try {
    $comType = [type]::GetTypeFromProgID($ProgId, $false)
    if ($null -eq $comType) { throw "COM ProgID '$ProgId' is not registered." }
    $guid = [Runtime.InteropServices.Marshal]::GetTypeLibGuidForAssembly($comType.Assembly)
    $major = 0; $minor = 0
    [Runtime.InteropServices.Marshal]::GetTypeLibVersionForAssembly($comType.Assembly, [ref]$major, [ref]$minor)
    $typeLib = [Runtime.InteropServices.Marshal]::GetTypeLibForAssembly($comType.Assembly)
    $typeInfoCount = $typeLib.GetTypeInfoCount()
    $types = for ($i = 0; $i -lt $typeInfoCount; $i++) {
        $typeInfo = $null; $typeAttrPtr = [IntPtr]::Zero
        try {
            $typeInfo = $typeLib.GetTypeInfo($i)
            $typeInfo.GetTypeAttr([ref]$typeAttrPtr)
            $typeAttr = [Runtime.InteropServices.ComTypes.TYPEATTR][Runtime.InteropServices.Marshal]::PtrToStructure($typeAttrPtr, [type][Runtime.InteropServices.ComTypes.TYPEATTR])
            $name = $null; $doc = $null; $help = 0; $helpFile = $null
            $typeInfo.GetDocumentation(-1, [ref]$name, [ref]$doc, [ref]$help, [ref]$helpFile)
            [pscustomobject]@{ Name = $name; Guid = $typeAttr.guid.ToString(); TypeKind = $typeAttr.typekind.ToString(); FunctionCount = $typeAttr.cFuncs; VariableCount = $typeAttr.cVars }
        }
        finally {
            if ($typeAttrPtr -ne [IntPtr]::Zero) { $typeInfo.ReleaseTypeAttr($typeAttrPtr) }
            if ($null -ne $typeInfo -and [Runtime.InteropServices.Marshal]::IsComObject($typeInfo)) { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($typeInfo) }
        }
    }
    [pscustomobject]@{ ProgId = $ProgId; TypeLibraryGuid = $guid.ToString(); MajorVersion = $major; MinorVersion = $minor; TypeInfoCount = $typeInfoCount; Types = @($types); DiscoveredUtc = [DateTimeOffset]::UtcNow.ToString('o'); Note = 'Type inventory only; member-level signatures will be added in a subsequent generator increment.' } | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $fullPath -Encoding UTF8
    Write-Host "Wrote COM type-library inventory to $fullPath"
}
finally {
    if ($null -ne $typeLib -and [Runtime.InteropServices.Marshal]::IsComObject($typeLib)) { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($typeLib) }
}
