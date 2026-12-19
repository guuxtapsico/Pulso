# Dependências oficiais do Pulso 1.2.0. Nenhum instalador é executado aqui.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$cache = Join-Path $PSScriptRoot '.cache'
[void][IO.Directory]::CreateDirectory($cache)

function Get-PulsoAsset {
    param([string]$File, [string]$Url, [string]$SHA256)
    if (!(Test-Path -LiteralPath $File -PathType Leaf)) {
        Write-Host "Baixando $([IO.Path]::GetFileName($File))..."
        $tmp = Join-Path $cache ([guid]::NewGuid().ToString('N') + '.part')
        try {
            Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $tmp
            if ((Get-FileHash -LiteralPath $tmp -Algorithm SHA256).Hash -ne $SHA256) {
                throw "Falha ao verificar o download de $Url"
            }
            [IO.File]::Move($tmp, $File)
        } finally {
            if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp }
        }
    }
    if ((Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash -ne $SHA256) {
        throw "SHA-256 incorreto para $File. Confira o arquivo antes de continuar."
    }
}

Get-PulsoAsset (Join-Path $PSScriptRoot 'PresentMon.exe') 'https://github.com/GameTechDev/PresentMon/releases/download/v2.6.1/PresentMon-2.6.1-x64.exe' '809C339627136CB618B1C702A330045614D90BED42A9A4C74F0D817D8142845A'
Get-PulsoAsset (Join-Path $PSScriptRoot 'PawnIO_setup.exe') 'https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe' '1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032'
$archive = Join-Path $cache 'LibreHardwareMonitor-0.9.6.zip'
Get-PulsoAsset $archive 'https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/releases/download/v0.9.6/LibreHardwareMonitor.zip' '086D9F1B5A99E643EDC2CFAAAC16051685B551E4C5AC0B32A57C58C0E529C001'

Add-Type -AssemblyName System.IO.Compression.FileSystem
$dir = Join-Path $PSScriptRoot 'LHM'
[void][IO.Directory]::CreateDirectory($dir)
$zip = [IO.Compression.ZipFile]::OpenRead($archive)
try {
    foreach ($entry in $zip.Entries) {
        if ($entry.FullName -notmatch '^[A-Za-z0-9_.-]+\.dll$') { continue }
        if ($entry.Name -in 'Aga.Controls.dll','Microsoft.Win32.TaskScheduler.dll','OxyPlot.dll','OxyPlot.WindowsForms.dll') { continue }
        $target = Join-Path $dir $entry.Name
        if (Test-Path -LiteralPath $target) {
            $stream = $entry.Open()
            try { $expected = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
            finally { $stream.Dispose() }
            if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $expected) {
                throw "Dependência local diferente da versão oficial: $target"
            }
        } else {
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target)
        }
    }
} finally { $zip.Dispose() }
