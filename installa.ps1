# Compila SmartSidebar e lo installa per questo utente, con un collegamento nel menu Start. Non serve essere amministratore.
# Rilancialo per aggiornare: impostazioni e dati stanno in %APPDATA%\SmartSidebar e non vengono toccati.
param([string]$Cartella = "$env:LOCALAPPDATA\Programs\SmartSidebar", [switch]$SenzaCollegamento)
$ErrorActionPreference = 'Stop'

$exe = Join-Path $Cartella 'SmartSidebar.exe'
$inUso = Get-Process SmartSidebar -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }
if ($inUso) { throw 'SmartSidebar e'' aperto: chiudilo (tasto destro sulla barra, Esci) e rilancia.' }

dotnet publish "$PSScriptRoot\src\SmartSidebar" -c Release -r win-x64 --self-contained false -o $Cartella -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Compilazione non riuscita.' }

if (-not $SenzaCollegamento) {
    $link = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'SmartSidebar.lnk'))
    $link.TargetPath = $exe
    $link.WorkingDirectory = $Cartella
    $link.Save()
}
Write-Host "Installato in $Cartella. Per l'avvio automatico: Impostazioni > Generale."
