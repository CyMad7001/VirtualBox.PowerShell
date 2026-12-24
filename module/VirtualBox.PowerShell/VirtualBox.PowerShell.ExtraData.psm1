function Set-VBoxMachineExtraData {
    [CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='Medium')]
    param(
        [Parameter(Mandatory=$true,ValueFromPipeline=$true)][VirtualBox.Runtime.VirtualBoxMachine]$Machine,
        [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Key,
        [Parameter(Mandatory=$true)][AllowEmptyString()][string]$Value
    )
    process {
        $operation = if ([string]::IsNullOrEmpty($Value)) { "Remove extra-data key '$Key'" } else { "Set extra-data key '$Key'" }
        if ($PSCmdlet.ShouldProcess($Machine.Name, $operation)) {
            $Machine.SetExtraData($Key, $Value)
        }
    }
}

Export-ModuleMember -Function Set-VBoxMachineExtraData
