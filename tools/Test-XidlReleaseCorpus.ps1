$ErrorActionPreference = 'Stop'

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$generatorProject = Join-Path $repositoryRoot 'src/VirtualBox.Generator/VirtualBox.Generator.csproj'
$temporaryRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('VirtualBox-Xidl-Corpus-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temporaryRoot -Force | Out-Null

$releases = @(
    [pscustomobject]@{ Version = '6.1.4'; Sha256 = '19463d9fd26bde03585dc2d36bbe5519d4af06b7313d3d3d6451d75a0c679b49'; Interfaces = 196; ComInterfaces = 194; Enums = 122; EnumValues = 825; Methods = 571; Attributes = 958; Parameters = 1370; Coclasses = 4; LibraryUuid = 'd7569351-1750-46f0-936e-bd127d5bc264'; LibraryVersion = '1.3'; ApplicationUuid = '819B4D85-9CEE-493C-B6FC-64FFE759B3C9'; VirtualBoxClassUuid = 'B1A7A4F2-47B9-4A1E-82B2-07CCD5323C3F'; VirtualBoxUuid = 'd0a0163f-e254-4e5b-a1f2-011cf991c38d'; ReservedMethods = '8' },
    [pscustomobject]@{ Version = '7.0.6'; Sha256 = '0c89e1d4f1232663e73937bfe674de0cdcc5215ac0bfa9284451b4cab46c345d'; Interfaces = 226; ComInterfaces = 224; Enums = 139; EnumValues = 1096; Methods = 632; Attributes = 1120; Parameters = 1507; Coclasses = 4; LibraryUuid = 'd7569351-1750-46f0-936e-bd127d5bc264'; LibraryVersion = '1.3'; ApplicationUuid = '819B4D85-9CEE-493C-B6FC-64FFE759B3C9'; VirtualBoxClassUuid = 'B1A7A4F2-47B9-4A1E-82B2-07CCD5323C3F'; VirtualBoxUuid = '7682d5eb-f00e-44f1-8ca2-99d08b1cd607'; ReservedMethods = '8' },
    [pscustomobject]@{ Version = '7.1.8'; Sha256 = '10172e9509f47ced75536c84b25b1ebcc9b0509b10d8c5bdfc2007381e6c2a49'; Interfaces = 242; ComInterfaces = 240; Enums = 144; EnumValues = 1143; Methods = 654; Attributes = 1169; Parameters = 1562; Coclasses = 4; LibraryUuid = 'd7569351-1750-46f0-936e-bd127d5bc264'; LibraryVersion = '1.3'; ApplicationUuid = '61ff179a-5f10-4077-81f4-060beba09dec'; VirtualBoxClassUuid = 'B1A7A4F2-47B9-4A1E-82B2-07CCD5323C3F'; VirtualBoxUuid = 'd644ad1e-c501-4fc7-9ab6-aa6d763bc540'; ReservedMethods = '8' },
    [pscustomobject]@{ Version = '7.2.4'; Sha256 = 'a32df9bce202516583ebebb189e3609ffe40ae3753153e0da2d46f2b6fb0f567'; Interfaces = 242; ComInterfaces = 240; Enums = 147; EnumValues = 1164; Methods = 658; Attributes = 1177; Parameters = 1572; Coclasses = 4; LibraryUuid = 'd7569351-1750-46f0-936e-bd127d5bc264'; LibraryVersion = '1.3'; ApplicationUuid = '61ff179a-5f10-4077-81f4-060beba09dec'; VirtualBoxClassUuid = 'B1A7A4F2-47B9-4A1E-82B2-07CCD5323C3F'; VirtualBoxUuid = '2ce10519-3c09-45d8-a12d-e887786146b7'; ReservedMethods = '6' }
    [pscustomobject]@{ Version = '7.2.24'; Sha256 = '023c4153575e8059d3f83b218979ae81e8de78751c3c650304e768bbcdff14eb'; Interfaces = 242; ComInterfaces = 240; Enums = 147; EnumValues = 1165; Methods = 659; Attributes = 1178; Parameters = 1574; Coclasses = 4; LibraryUuid = 'd7569351-1750-46f0-936e-bd127d5bc264'; LibraryVersion = '1.3'; ApplicationUuid = '61ff179a-5f10-4077-81f4-060beba09dec'; VirtualBoxClassUuid = 'B1A7A4F2-47B9-4A1E-82B2-07CCD5323C3F'; VirtualBoxUuid = '2ce10519-3c09-45d8-a12d-e887786146b7'; ReservedMethods = '6' }
)

try {
    foreach ($release in $releases) {
        $sourcePath = Join-Path $temporaryRoot ('VirtualBox-' + $release.Version + '.xidl')
        $manifestPath = Join-Path $temporaryRoot ('manifest-' + $release.Version + '.json')
        $sourceUri = 'https://raw.githubusercontent.com/VirtualBox/virtualbox/v' + $release.Version + '/src/VBox/Main/idl/VirtualBox.xidl'

        Write-Host ('Checking upstream VirtualBox ' + $release.Version)
        $downloadCompleted = $false
        for ($attempt = 1; $attempt -le 6; $attempt++) {
            try {
                Invoke-WebRequest -Uri $sourceUri -OutFile $sourcePath -TimeoutSec 120 -Headers @{ 'User-Agent' = 'VirtualBox.PowerShell-XidlCorpus/1.0' }
                $downloadCompleted = $true
                break
            }
            catch {
                $statusCode = 0
                if ($null -ne $_.Exception.Response) {
                    try { $statusCode = [int]$_.Exception.Response.StatusCode } catch { $statusCode = 0 }
                }

                $isTransient = $statusCode -in @(429, 500, 502, 503, 504) -or $statusCode -eq 0
                if (-not $isTransient -or $attempt -eq 6) {
                    throw
                }

                $retryAfterSeconds = 0
                if ($null -ne $_.Exception.Response) {
                    try {
                        $retryAfterHeader = $_.Exception.Response.Headers['Retry-After']
                        [void][int]::TryParse([string]$retryAfterHeader, [ref]$retryAfterSeconds)
                    }
                    catch { $retryAfterSeconds = 0 }
                }
                if ($retryAfterSeconds -le 0) {
                    $retryAfterSeconds = [int][Math]::Min(60, [Math]::Pow(2, $attempt) * 2)
                }

                Write-Warning ("GitHub returned HTTP {0} while fetching VirtualBox {1} XIDL; retry {2}/6 in {3}s." -f $statusCode, $release.Version, $attempt, $retryAfterSeconds)
                Start-Sleep -Seconds $retryAfterSeconds
            }
        }
        if (-not $downloadCompleted) {
            throw ("Unable to download VirtualBox {0} XIDL after six attempts." -f $release.Version)
        }
        $actualHash = (Get-FileHash -Path $sourcePath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($actualHash -ne $release.Sha256) {
            throw ('SHA-256 mismatch for VirtualBox ' + $release.Version + ': expected ' + $release.Sha256 + ', got ' + $actualHash)
        }

        & dotnet run --project $generatorProject --configuration Release --no-build -- discover --input $sourcePath --output $manifestPath --version $release.Version
        if ($LASTEXITCODE -ne 0) {
            throw ('XIDL discovery failed for VirtualBox ' + $release.Version + ' with exit code ' + $LASTEXITCODE)
        }

        $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
        $actual = [ordered]@{
            Interfaces = @($manifest.interfaces).Count
            ComInterfaces = @($manifest.interfaces | Where-Object { $_.metadata.xidlConditionalTarget -notin @('xpidl', 'wsdl') }).Count
            Enums = @($manifest.enums).Count
            EnumValues = (@($manifest.enums) | ForEach-Object { @($_.values).Count } | Measure-Object -Sum).Sum
            Methods = (@($manifest.interfaces) | ForEach-Object { @($_.methods).Count } | Measure-Object -Sum).Sum
            Attributes = (@($manifest.interfaces) | ForEach-Object { @($_.attributes).Count } | Measure-Object -Sum).Sum
            Parameters = (@($manifest.interfaces) | ForEach-Object { @($_.methods) } | ForEach-Object { @($_.parameters).Count } | Measure-Object -Sum).Sum
            Coclasses = @($manifest.coclasses).Count
        }

        foreach ($property in $actual.Keys) {
            $expectedCount = [int]$release.$property
            $actualCount = [int]$actual[$property]
            if ($actualCount -ne $expectedCount) {
                throw ('VirtualBox ' + $release.Version + ' ' + $property + ' count mismatch: expected ' + $expectedCount + ', got ' + $actualCount)
            }
        }

        $virtualBoxInterface = @($manifest.interfaces | Where-Object name -eq 'IVirtualBox')
        if ($virtualBoxInterface.Count -ne 1) {
            throw ('Expected exactly one IVirtualBox interface in VirtualBox ' + $release.Version)
        }
        if ($virtualBoxInterface[0].uuid -ne $release.VirtualBoxUuid) {
            throw ('IVirtualBox UUID mismatch for VirtualBox ' + $release.Version)
        }
        if ([string]$virtualBoxInterface[0].metadata.reservedMethods -ne $release.ReservedMethods) {
            throw ('IVirtualBox reservedMethods mismatch for VirtualBox ' + $release.Version)
        }
        if ($manifest.sourceSha256 -ne $release.Sha256 -or $manifest.virtualBoxVersion -ne $release.Version) {
            throw ('Manifest provenance mismatch for VirtualBox ' + $release.Version)
        }
        if ($manifest.library.name -ne 'VirtualBox' -or $manifest.library.uuid -ne $release.LibraryUuid -or $manifest.library.version -ne $release.LibraryVersion) {
            throw ('Type-library identity mismatch for VirtualBox ' + $release.Version)
        }
        $virtualBoxCoclass = @($manifest.coclasses | Where-Object name -eq 'VirtualBox')
        if ($virtualBoxCoclass.Count -ne 1 -or $virtualBoxCoclass[0].uuid -ne $release.VirtualBoxClassUuid) {
            throw ('VirtualBox coclass identity mismatch for VirtualBox ' + $release.Version)
        }
        if ($virtualBoxCoclass[0].applicationUuid -ne $release.ApplicationUuid -or $virtualBoxCoclass[0].moduleName -ne 'VBoxSVC' -or $virtualBoxCoclass[0].moduleContext -ne 'LocalServer') {
            throw ('VirtualBox COM server registration metadata mismatch for VirtualBox ' + $release.Version)
        }
        $defaultInterface = @($virtualBoxCoclass[0].interfaces | Where-Object isDefault)
        if ($defaultInterface.Count -ne 1 -or $defaultInterface[0].name -ne 'IVirtualBox') {
            throw ('VirtualBox default interface binding mismatch for VirtualBox ' + $release.Version)
        }

        $typeIndexPath = Join-Path $temporaryRoot ('type-index-' + $release.Version + '.json')
        & dotnet run --project $generatorProject --configuration Release --no-build -- validate --xidl $manifestPath --output $typeIndexPath
        if ($LASTEXITCODE -ne 0) {
            throw ('Type-index validation failed for VirtualBox ' + $release.Version + ' with exit code ' + $LASTEXITCODE)
        }
        $typeIndex = Get-Content -LiteralPath $typeIndexPath -Raw | ConvertFrom-Json -AsHashtable
        $expectedTypeCount = [int]$release.Interfaces + [int]$release.Enums
        $actualTypeCount = $typeIndex['byName'].Count
        if ($actualTypeCount -ne $expectedTypeCount) {
            throw ('VirtualBox ' + $release.Version + ' type-index count mismatch: expected ' + $expectedTypeCount + ', got ' + $actualTypeCount)
        }
        if (@($typeIndex['diagnostics'] | Where-Object { $_['code'] -eq 'XIDL101' }).Count -ne 0) {
            throw ('Unexpected duplicate type declarations remain in VirtualBox ' + $release.Version)
        }

        $catalogPath = Join-Path $temporaryRoot ('ApiCatalog-' + $release.Version + '.g.cs')
        $catalogNamespace = 'VirtualBox.Generated.Release_' + $release.Version.Replace('.', '_')
        & dotnet run --project $generatorProject --configuration Release --no-build -- catalog --xidl $manifestPath --output $catalogPath --namespace $catalogNamespace
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $catalogPath)) {
            throw ('Catalog generation failed for VirtualBox ' + $release.Version)
        }

        if ($release.Version -eq '7.2.24') {
            $compileProjectPath = Join-Path $temporaryRoot 'CatalogCompile.csproj'
            $compileProject = @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="ApiCatalog-7.2.24.g.cs" />
  </ItemGroup>
</Project>
'@
            Set-Content -LiteralPath $compileProjectPath -Value $compileProject -Encoding utf8
            & dotnet build $compileProjectPath --configuration Release --verbosity quiet
            if ($LASTEXITCODE -ne 0) {
                throw 'The generated VirtualBox 7.2.24 API catalog did not compile without implicit usings.'
            }
        }

        Write-Host ('PASS ' + $release.Version + ': ' + $actual.Interfaces + ' interfaces, ' + $actual.Methods + ' methods, ' + $actual.Attributes + ' attributes, ' + $actual.Parameters + ' parameters, ' + $actual.EnumValues + ' enum values; type index and catalog passed.')
    }

    Write-Host ('Validated ' + $releases.Count + ' pinned upstream VirtualBox XIDL releases.')
}
finally {
    if (Test-Path -LiteralPath $temporaryRoot) {
        Remove-Item -LiteralPath $temporaryRoot -Recurse -Force
    }
}
