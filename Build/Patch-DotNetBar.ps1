param(
    [Parameter(Mandatory = $true)]
    [string] $AssemblyPath,

    [Parameter(Mandatory = $true)]
    [string] $CecilPath
)

$ErrorActionPreference = 'Stop'

$assemblyPath = [System.IO.Path]::GetFullPath($AssemblyPath)
$cecilPath = [System.IO.Path]::GetFullPath($CecilPath)

if (-not [System.IO.File]::Exists($assemblyPath)) {
    throw "DotNetBar assembly was not found: $assemblyPath"
}

if (-not [System.IO.File]::Exists($cecilPath)) {
    throw "Mono.Cecil was not found: $cecilPath"
}

Add-Type -Path $cecilPath

$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($assemblyPath)
$patchedPInvoke = 0
$patchedTypeReferences = 0
$patchedMethodReferences = 0
$tempPath = "$assemblyPath.net10-patched"

try {
    $comboBoxType = $assembly.MainModule.Types |
        Where-Object FullName -eq 'DevComponents.DotNetBar.Controls.ComboBoxEx'
    $setWindowTheme = $comboBoxType.Methods |
        Where-Object { $_.IsPInvokeImpl -and $_.Name -eq 'SetWindowTheme' } |
        Select-Object -First 1

    if ($null -eq $setWindowTheme) {
        throw 'Could not find ComboBoxEx.SetWindowTheme.'
    }

    if ($setWindowTheme.PInvokeInfo.Module.Name -ne 'UxTheme.dll') {
        $uxThemeModule = $assembly.MainModule.ModuleReferences |
            Where-Object Name -eq 'UxTheme.dll' |
            Select-Object -First 1
        if ($null -eq $uxThemeModule) {
            $uxThemeModule = [Mono.Cecil.ModuleReference]::new('UxTheme.dll')
            $assembly.MainModule.ModuleReferences.Add($uxThemeModule)
        }
        $setWindowTheme.PInvokeInfo.Module = $uxThemeModule
        $patchedPInvoke++
    }

    $advTreeType = $assembly.MainModule.Types |
        Where-Object FullName -eq 'DevComponents.AdvTree.AdvTree'
    $mouseDownHelper = $advTreeType.Methods |
        Where-Object {
            $_.HasBody -and @($_.Body.Instructions | Where-Object {
                ($_.Operand -is [Mono.Cecil.TypeReference] -and $_.Operand.FullName -eq 'System.Windows.Forms.ContextMenu') -or
                ($_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.DeclaringType.FullName -eq 'System.Windows.Forms.ContextMenu')
            }).Count -gt 0
        } |
        Select-Object -First 1

    if ($null -eq $mouseDownHelper) {
        throw 'Could not find the AdvTree mouse-down helper.'
    }

    $contextMenuStripType = $assembly.MainModule.GetTypeReferences() |
        Where-Object FullName -eq 'System.Windows.Forms.ContextMenuStrip' |
        Select-Object -First 1

    if ($null -eq $contextMenuStripType) {
        throw 'Could not find the ContextMenuStrip type reference.'
    }

    foreach ($instruction in $mouseDownHelper.Body.Instructions) {
        if ($instruction.Operand -is [Mono.Cecil.TypeReference] -and
            $instruction.Operand.FullName -eq 'System.Windows.Forms.ContextMenu') {
            $instruction.Operand = $contextMenuStripType
            $patchedTypeReferences++
        }
        elseif ($instruction.Operand -is [Mono.Cecil.MethodReference] -and
            $instruction.Operand.DeclaringType.FullName -eq 'System.Windows.Forms.ContextMenu') {
            $instruction.Operand.DeclaringType = $contextMenuStripType
            $patchedMethodReferences++
        }
    }

    if ($patchedPInvoke -eq 0 -and $patchedTypeReferences -eq 0 -and $patchedMethodReferences -eq 0) {
        Write-Host 'DotNetBar is already patched for .NET 10.'
        return
    }

    $assembly.Write($tempPath)
}
finally {
    $assembly.Dispose()
}

try {
    [System.IO.File]::Copy($tempPath, $assemblyPath, $true)
}
finally {
    if ([System.IO.File]::Exists($tempPath)) {
        [System.IO.File]::Delete($tempPath)
    }
}

Write-Host "Patched DotNetBar for .NET 10: PInvoke=$patchedPInvoke, type refs=$patchedTypeReferences, method refs=$patchedMethodReferences."
