<#
.SYNOPSIS
    Auto-configura la red entre la PC y la PS2 (OPL + OPLServer).
#>

param(
    [string]$PcIp = "192.168.10.10",
    [string]$Ps2Ip = "192.168.10.20",
    [string]$SubnetMask = "255.255.255.0",
    [int]$ServerPort = 1024,
    [string]$ShareName = "PS2",
    [string]$SharePath = "",
    [switch]$EnableLog,
    [switch]$Hide,
    [switch]$RestoreDhcp
)

$ErrorActionPreference = "Stop"
$BaseDir = Split-Path -Parent $MyInvocation.MyCommand.Path

function Test-IsAdmin {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Build-ElevatedArguments {
    param([hashtable]$BoundParams, [string]$ScriptPath)
    $parts = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", "`"$ScriptPath`"")
    foreach ($key in $BoundParams.Keys) {
        $val = $BoundParams[$key]
        if ($val -is [switch]) {
            if ($val.IsPresent) { $parts += "-$key" }
        }
        else {
            $parts += "-$key"
            $parts += "`"$val`""
        }
    }
    return ($parts -join " ")
}

if (-not (Test-IsAdmin)) {
    Write-Host "Solicitando permisos de Administrador..." -ForegroundColor Yellow
    $argList = Build-ElevatedArguments -BoundParams $PSBoundParameters -ScriptPath $MyInvocation.MyCommand.Path
    Start-Process -FilePath "powershell.exe" -ArgumentList $argList -Verb RunAs
    exit 0
}

function Select-EthernetAdapter {
    $wired = @(Get-NetAdapter | Where-Object {
        $_.MediaType -eq "802.3" -and
        $_.InterfaceDescription -notmatch "Virtual|Hyper-V|VMware|VirtualBox|Loopback|Bluetooth|Wi-Fi|Wireless"
    })

    if ($wired.Count -eq 0) {
        throw "No se encontro ningun adaptador Ethernet cableado."
    }

    if ($wired.Count -gt 1) {
        $preferred = $wired | Where-Object { $_.Name -eq "Ethernet" } | Select-Object -First 1
        if ($preferred) {
            $selected = $preferred
        }
        else {
            Write-Host "`nAdaptadores Ethernet disponibles:" -ForegroundColor Cyan
            for ($i = 0; $i -lt $wired.Count; $i++) {
                Write-Host "  [$i] $($wired[$i].Name) - $($wired[$i].InterfaceDescription) ($($wired[$i].Status))"
            }
            $idx = -1
            while ($true) {
                $raw = Read-Host "Elige el numero del adaptador conectado a la PS2"
                if ([int]::TryParse($raw, [ref]$idx) -and $idx -ge 0 -and $idx -lt $wired.Count) {
                    break
                }
                Write-Host "  Indice invalido. Introduce un numero entre 0 y $($wired.Count - 1)." -ForegroundColor Yellow
            }
            $selected = $wired[$idx]
        }
    }
    else {
        $selected = $wired[0]
    }

    if ($selected.Status -ne "Up") {
        Write-Host "  AVISO: El adaptador '$($selected.Name)' aparece como '$($selected.Status)' (verifica el cable Ethernet)." -ForegroundColor Yellow
    }

    return $selected
}

function Set-PcEthernetIp {
    param([string]$AdapterName, [string]$Ip, [string]$Mask)
    Write-Host "`n[1/5] Configurando adaptador '$AdapterName' -> IP $Ip ($Mask)..." -ForegroundColor Cyan
    & netsh interface ip set address name="$AdapterName" static $Ip $Mask | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "No se pudo asignar la IP $Ip al adaptador '$AdapterName'."
    }
    & netsh interface ip delete dnsservers name="$AdapterName" all | Out-Null
    Write-Host "  OK: IP configurada en '$AdapterName' sin puerta de enlace (no afecta al Wi-Fi)." -ForegroundColor Green
}

function Restore-PcEthernetDhcp {
    param([string]$AdapterName, [int]$Port)
    Write-Host "`nRestaurando configuracion DHCP en '$AdapterName'..." -ForegroundColor Cyan
    Get-Process -Name "OPLServer" -ErrorAction SilentlyContinue | Stop-Process -Force
    & netsh interface ip set address name="$AdapterName" dhcp | Out-Null
    & netsh interface ip set dnsservers name="$AdapterName" dhcp | Out-Null
    & netsh advfirewall firewall delete rule name="OPLServer_AutoConfig_App" | Out-Null
    & netsh advfirewall firewall delete rule name="OPLServer_AutoConfig_Port_$Port" | Out-Null
    Write-Host "  OK: Adaptador '$AdapterName' restaurado a DHCP y reglas temporales eliminadas." -ForegroundColor Green
}

function Ensure-FirewallRules {
    param([string]$ExePath, [int]$Port, [string]$Ps2Ip)
    Write-Host "`n[2/5] Verificando Firewall de Windows..." -ForegroundColor Cyan
    $ruleApp = "OPLServer_AutoConfig_App"
    $rulePort = "OPLServer_AutoConfig_Port_$Port"

    & netsh advfirewall firewall delete rule name="$ruleApp" | Out-Null
    & netsh advfirewall firewall delete rule name="$rulePort" | Out-Null

    & netsh advfirewall firewall add rule name="$ruleApp" dir=in action=allow program="$ExePath" enable=yes profile=any | Out-Null
    & netsh advfirewall firewall add rule name="$rulePort" dir=in action=allow protocol=TCP localport=$Port remoteip=$Ps2Ip enable=yes profile=any | Out-Null
    Write-Host "  OK: Reglas de entrada permitidas para OPLServer.exe y TCP $Port solo desde $Ps2Ip." -ForegroundColor Green
}

function Ensure-OplFolders {
    param([string]$RootPath)
    foreach ($sub in @("CD", "DVD", "ART", "CFG", "CHT", "VMC", "THM", "APPS")) {
        $dir = Join-Path $RootPath $sub
        if (-not (Test-Path $dir)) {
            New-Item -ItemType Directory -Path $dir -Force | Out-Null
        }
    }
}

function Resolve-SharePath {
    param([string]$ExplicitPath, [string]$LocalFallback)
    if (-not [string]::IsNullOrEmpty($ExplicitPath)) {
        Ensure-OplFolders -RootPath $ExplicitPath
        return $ExplicitPath
    }

    $drives = Get-PSDrive -PSProvider FileSystem | Where-Object { $_.Name -ne "C" } | Sort-Object Name
    foreach ($d in $drives) {
        $candidate = Join-Path "$($d.Name):\" "PS2"
        if ((Test-Path (Join-Path $candidate "DVD")) -or (Test-Path (Join-Path $candidate "CD"))) {
            Ensure-OplFolders -RootPath $candidate
            return $candidate
        }
    }

    if (Test-Path "F:\PS2") {
        Ensure-OplFolders -RootPath "F:\PS2"
        return "F:\PS2"
    }

    Ensure-OplFolders -RootPath $LocalFallback
    return $LocalFallback
}

function Update-OplServerConfig {
    param([string]$ConfigPath, [string]$SharePath, [string]$ShareName, [string]$ServerIp, [int]$Port, [bool]$LogEnabled)
    Write-Host "`n[3/5] Actualizando OPLServer.exe.config..." -ForegroundColor Cyan
    $logFlag = if ($LogEnabled) { "1" } else { "0" }
    $xml = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
    <appSettings>
        <add key="SharePath" value="$SharePath" />
        <add key="ShareName" value="$ShareName" />
        <add key="ServerIP" value="$ServerIp" />
        <add key="ServerPort" value="$Port" />
        <add key="EnableLog" value="$logFlag" />
        <add key="AutoScroll" value="1" />
        <add key="LogCritical" value="1" />
        <add key="LogDebug" value="0" />
        <add key="LogError" value="1" />
        <add key="LogInfo" value="1" />
        <add key="LogTrace" value="0" />
        <add key="LogVerbose" value="0" />
        <add key="LogWarn" value="1" />
    </appSettings>
</configuration>
"@
    [System.IO.File]::WriteAllText($ConfigPath, $xml, (New-Object System.Text.UTF8Encoding($false)))
    Write-Host "  OK: Share='\\$ServerIp\$ShareName' -> '$SharePath', Port=$Port, Log=$logFlag." -ForegroundColor Green
}

function Write-Ps2NetworkConfig {
    param([string]$TargetPath, [string]$PcIp, [string]$Ps2Ip, [string]$Mask, [int]$Port, [string]$Share)
    $cfg = @(
        "ps2_ip_addr=$Ps2Ip"
        "ps2_netmask=$Mask"
        "ps2_gateway=$PcIp"
        "ps2_dns=$PcIp"
        "eth_linkmode=0"
        "ps2_ip_use_dhcp=0"
        "smb_share_use_nbns=0"
        "smb_share_nb_addr="
        "smb_ip=$PcIp"
        "smb_port=$Port"
        "smb_share=$Share"
        "smb_user="
        "smb_pass="
    ) -join "`r`n"
    $parent = Split-Path -Parent $TargetPath
    if (-not (Test-Path $parent)) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
    [System.IO.File]::WriteAllText($TargetPath, $cfg, (New-Object System.Text.UTF8Encoding($false)))
}

function Update-Ps2Files {
    param([string]$PcIp, [string]$Ps2Ip, [string]$Mask, [int]$Port, [string]$Share)
    Write-Host "`n[4/5] Generando configuracion de red para PS2 (OPL)..." -ForegroundColor Cyan
    $localOut = Join-Path $BaseDir "PS2_Config\conf_network.cfg"
    Write-Ps2NetworkConfig -TargetPath $localOut -PcIp $PcIp -Ps2Ip $Ps2Ip -Mask $Mask -Port $Port -Share $Share
    Write-Host "  OK: Generado '$localOut'." -ForegroundColor Green

    $usbDrives = Get-CimInstance Win32_LogicalDisk -Filter "DriveType=2" -ErrorAction SilentlyContinue
    foreach ($usb in $usbDrives) {
        $root = "$($usb.DeviceID)\"
        $cdDir = Join-Path $root "CD"
        $targetDir = if (Test-Path $cdDir) { $cdDir } else { Join-Path $root "OPL_Config" }
        $usbNet = Join-Path $targetDir "conf_network.cfg"
        Write-Ps2NetworkConfig -TargetPath $usbNet -PcIp $PcIp -Ps2Ip $Ps2Ip -Mask $Mask -Port $Port -Share $Share
        Write-Host "  OK: Copiado tambien al USB en '$usbNet'." -ForegroundColor Green

        $usbOpl = Join-Path $targetDir "conf_opl.cfg"
        if (Test-Path $usbOpl) {
            $lines = Get-Content $usbOpl
            $lines = $lines | ForEach-Object {
                if ($_ -match "^eth_mode=") { "eth_mode=2" }
                elseif ($_ -match "^eth_prefix=") { "eth_prefix=" }
                else { $_ }
            }
            [System.IO.File]::WriteAllText($usbOpl, ($lines -join "`r`n"), (New-Object System.Text.UTF8Encoding($false)))
            Write-Host "  OK: Actualizado eth_mode=2 (Auto) en '$usbOpl'." -ForegroundColor Green
        }
    }
}

function Start-AndVerifyServer {
    param([string]$ExePath, [string]$PcIp, [int]$Port, [string]$Ps2Ip, [bool]$LogEnabled, [bool]$HideWindow)
    Write-Host "`n[5/5] Reiniciando OPLServer y comprobando conectividad..." -ForegroundColor Cyan
    Get-Process -Name "OPLServer" -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 500

    $serverArgs = @("/START", "/IP=$PcIp")
    if (-not $LogEnabled) { $serverArgs += "/NOLOG" }
    if ($HideWindow) {
        $serverArgs += "/HIDE"
        $serverArgs += "/SILENT"
    }

    Start-Process -FilePath $ExePath -WorkingDirectory $BaseDir -ArgumentList $serverArgs
    Start-Sleep -Seconds 2

    $listen = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue
    if ($listen) {
        Write-Host "  OK: OPLServer.exe escuchando en ${PcIp}:$Port." -ForegroundColor Green
    }
    else {
        Write-Host "  AVISO: OPLServer.exe aun no aparece escuchando en el puerto $Port." -ForegroundColor Yellow
    }

    Write-Host "  Probando ping a la PS2 ($Ps2Ip)..." -ForegroundColor Gray
    $pingOk = Test-Connection -ComputerName $Ps2Ip -Count 2 -Quiet -ErrorAction SilentlyContinue
    if ($pingOk) {
        Write-Host "  OK: La PS2 ($Ps2Ip) responde correctamente." -ForegroundColor Green
    }
    else {
        Write-Host "  INFO: La PS2 ($Ps2Ip) no respondio al ping (normal si esta apagada o fuera de OPL)." -ForegroundColor Yellow
    }
}

try {
    Write-Host "===============================================" -ForegroundColor White
    Write-Host "  Auto-Configuracion Red PC <-> PS2 (OPLServer) " -ForegroundColor White
    Write-Host "===============================================" -ForegroundColor White

    $exePath = Join-Path $BaseDir "OPLServer.exe"
    $cfgPath = Join-Path $BaseDir "OPLServer.exe.config"
    $localPs2 = Join-Path $BaseDir "PS2"

    $adapter = Select-EthernetAdapter

    if ($RestoreDhcp) {
        Restore-PcEthernetDhcp -AdapterName $adapter.Name -Port $ServerPort
    }
    else {
        if (-not (Test-Path $exePath)) {
            throw "No se encuentra OPLServer.exe en '$BaseDir'."
        }

        Set-PcEthernetIp -AdapterName $adapter.Name -Ip $PcIp -Mask $SubnetMask
        Ensure-FirewallRules -ExePath $exePath -Port $ServerPort -Ps2Ip $Ps2Ip
        $resolvedShare = Resolve-SharePath -ExplicitPath $SharePath -LocalFallback $localPs2
        Update-OplServerConfig -ConfigPath $cfgPath -SharePath $resolvedShare -ShareName $ShareName -ServerIp $PcIp -Port $ServerPort -LogEnabled $EnableLog.IsPresent
        Update-Ps2Files -PcIp $PcIp -Ps2Ip $Ps2Ip -Mask $SubnetMask -Port $ServerPort -Share $ShareName
        Start-AndVerifyServer -ExePath $exePath -PcIp $PcIp -Port $ServerPort -Ps2Ip $Ps2Ip -LogEnabled $EnableLog.IsPresent -HideWindow $Hide.IsPresent

        Write-Host "`nTodo listo en la PC." -ForegroundColor Green
        Write-Host "Si cambiaste la configuracion en PS2, copia 'PS2_Config\conf_network.cfg' a mc0:/OPL/ con uLaunchELF." -ForegroundColor Cyan
    }
}
catch {
    Write-Host "`nERROR: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""
Read-Host "Presiona Enter para cerrar"
