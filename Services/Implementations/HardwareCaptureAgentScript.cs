using System.Text;

namespace Gestor_Equipos.Services.Implementations
{
    // Genera el .bat descargable que instala, una sola vez por PC, el agente local de detección
    // de hardware: escribe agente.ps1 en %LOCALAPPDATA% y registra el protocolo de URL
    // "gestorequipos-hw://" en HKCU (sin requerir admin), igual mecánica que apps como
    // zoommtg:///slack:// para que un clic en el navegador lance un script local ya instalado.
    internal static class HardwareCaptureAgentScript
    {
        // Placeholder reemplazado por la URL base real al generar el .bat — así el endpoint
        // queda embebido en agente.ps1 y no depende de que la PC tenga el host correcto a mano.
        private const string BaseUrlPlaceholder = "__BASEURL__";

        // Contenido del agente, como si fuera un .ps1 normal — se transforma línea por línea a
        // "echo <línea>" dentro del .bat generado (BuildInstallerBat). $token/$cs/etc. son
        // variables de PowerShell, nunca se expanden aquí (string C# sin interpolación).
        // ServerCertificateValidationCallback/SkipCertificateCheck: el servidor de pruebas usa
        // un certificado TLS autofirmado (temporal, ver DEPLOYMENT.md sección 3.3). El navegador
        // ya aceptó esa excepción al cargar la página, pero Invoke-RestMethod valida el
        // certificado por su cuenta — sin este bypass, la llamada falla en silencio (el catch de
        // la última línea) y el técnico nunca ve una respuesta del conector.
        private const string AgentPs1Template = """
            param([string]$Uri)
            $ErrorActionPreference = 'SilentlyContinue'
            if ($Uri -match 'token=([a-fA-F0-9-]+)') { $token = $Matches[1] } else { exit 1 }
            $endpoint = '__BASEURL__/HardwareCapture/Captura'
            try { [System.Net.ServicePointManager]::ServerCertificateValidationCallback = { $true } } catch {}
            $irmParams = @{ Method = 'Post'; ContentType = 'application/json; charset=utf-8'; TimeoutSec = 10 }
            if ((Get-Command Invoke-RestMethod).Parameters.ContainsKey('SkipCertificateCheck')) { $irmParams['SkipCertificateCheck'] = $true }
            $cs = $null
            $bios = $null
            $cpuName = $null
            $osCaption = $null
            try { $cs = Get-CimInstance Win32_ComputerSystem } catch {}
            try { $bios = Get-CimInstance Win32_BIOS } catch {}
            try { $cpuName = (Get-CimInstance Win32_Processor | Select-Object -First 1).Name } catch {}
            try { $osCaption = (Get-CimInstance Win32_OperatingSystem).Caption } catch {}
            $ramType = $null
            try {
                $ramModules = Get-CimInstance Win32_PhysicalMemory
                $ramType = ($ramModules | Where-Object { $_.SMBIOSMemoryType -gt 2 } | Select-Object -First 1 -ExpandProperty SMBIOSMemoryType)
                if (-not $ramType) { $ramType = ($ramModules | Where-Object { $_.MemoryType -gt 2 } | Select-Object -First 1 -ExpandProperty MemoryType) }
            } catch {}
            $diskGB = $null
            $diskMedia = $null
            $diskBus = $null
            $boot = $null
            try {
                $bootDiskNumber = (Get-Disk | Where-Object IsBoot | Select-Object -First 1).Number
                if ($null -ne $bootDiskNumber) { $boot = Get-PhysicalDisk | Where-Object { "$($_.DeviceId)" -eq "$bootDiskNumber" } | Select-Object -First 1 }
            } catch {}
            if (-not $boot) {
                try { $boot = Get-PhysicalDisk | Sort-Object Size -Descending | Select-Object -First 1 } catch {}
            }
            if ($boot) {
                try { $diskGB = [math]::Round($boot.Size / 1GB) } catch {}
                try { $diskMedia = "$($boot.MediaType)" } catch {}
                try { $diskBus = "$($boot.BusType)" } catch {}
            }
            if (-not $diskGB) {
                try { $diskGB = [math]::Round((Get-CimInstance Win32_DiskDrive | Where-Object { $_.MediaType -match 'Fixed' } | Measure-Object -Property Size -Sum).Sum / 1GB) } catch {}
            }
            $tieneBateria = $false
            try { $tieneBateria = $null -ne (Get-CimInstance Win32_Battery) } catch {}
            $ipv4 = $null
            $ipEsEstatica = $false
            try {
                $cfg = Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq 'Up' } |
                    Sort-Object { $_.NetIPv4Interface.InterfaceMetric } | Select-Object -First 1
                if ($cfg) {
                    $addr = $cfg.IPv4Address | Select-Object -First 1
                    if ($addr) { $ipv4 = $addr.IPAddress; $ipEsEstatica = $addr.PrefixOrigin -eq 'Manual' }
                }
            } catch {}
            $body = @{
                token = $token
                nombreEquipo = $env:COMPUTERNAME
                tipoEquipo = if ($tieneBateria) { 'portatil' } else { 'escritorio' }
                marca = if ($cs) { $cs.Manufacturer } else { $null }
                modelo = if ($cs) { $cs.Model } else { $null }
                serial = if ($bios) { $bios.SerialNumber } else { $null }
                procesador = $cpuName
                memoriaRamBytes = if ($cs) { $cs.TotalPhysicalMemory } else { $null }
                memoriaRamTipoSmbios = $ramType
                almacenamientoTotalGB = $diskGB
                almacenamientoMediaType = $diskMedia
                almacenamientoBusType = $diskBus
                sistemaOperativo = if ($osCaption) { $osCaption.Replace('Microsoft ', '') } else { $null }
                tieneBateria = $tieneBateria
                direccionIPv4 = $ipv4
                ipEsEstatica = $ipEsEstatica
            } | ConvertTo-Json -Compress
            try { Invoke-RestMethod -Uri $endpoint -Body $body @irmParams } catch {}
            """;

        public static byte[] BuildInstallerBat(string baseUrl)
        {
            var ps1Content = AgentPs1Template.Replace(BaseUrlPlaceholder, baseUrl.TrimEnd('/'));
            var ps1Lines = ps1Content.Replace("\r\n", "\n").Split('\n');

            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine("echo Instalando conector de deteccion de hardware GestorEquipos...");
            sb.AppendLine();
            sb.AppendLine("set \"DIR=%LOCALAPPDATA%\\GestorEquiposHW\"");
            sb.AppendLine("if not exist \"%DIR%\" mkdir \"%DIR%\"");
            sb.AppendLine();
            sb.AppendLine("> \"%DIR%\\agente.ps1\" (");

            foreach (var line in ps1Lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                sb.Append("    echo ").AppendLine(EscapeForBatchEcho(line));
            }

            sb.AppendLine(")");
            sb.AppendLine();
            sb.AppendLine("reg add \"HKCU\\Software\\Classes\\gestorequipos-hw\" /ve /d \"URL:Protocolo deteccion de hardware GestorEquipos\" /f >nul");
            sb.AppendLine("reg add \"HKCU\\Software\\Classes\\gestorequipos-hw\" /v \"URL Protocol\" /d \"\" /f >nul");
            sb.AppendLine("reg add \"HKCU\\Software\\Classes\\gestorequipos-hw\\shell\\open\\command\" /ve /d \"powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \\\"%DIR%\\agente.ps1\\\" \\\"%%1\\\"\" /f >nul");
            sb.AppendLine();
            sb.AppendLine("echo.");
            sb.AppendLine("echo [OK] Conector instalado correctamente en este equipo.");
            sb.AppendLine("echo Ya puedes usar \"Detectar Hardware de este PC\" al registrar un equipo.");
            sb.AppendLine("timeout /t 4 >nul");
            sb.AppendLine("exit");

            return Encoding.UTF8.GetBytes(sb.ToString());
        }

        // Escapa los caracteres que cmd.exe interpretaría dentro de la línea "echo ..." (el
        // bloque completo ya está entre paréntesis por la redirección "> archivo ( ... )", así
        // que cualquier paréntesis/ampersand/pipe/redirect propio de la línea de PowerShell
        // necesita "^" para no confundir al parser de cmd.exe — mismo truco que el script de
        // referencia que generó esta idea).
        private static string EscapeForBatchEcho(string line)
        {
            var specialChars = new[] { '^', '&', '<', '>', '|', '(', ')' };
            var sb = new StringBuilder(line.Length);

            foreach (var ch in line)
            {
                if (Array.IndexOf(specialChars, ch) >= 0)
                {
                    sb.Append('^');
                }

                sb.Append(ch);
            }

            return sb.ToString();
        }
    }
}
