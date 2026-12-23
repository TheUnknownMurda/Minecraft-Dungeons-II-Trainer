# Fabrique l'installateur, la version portable et leurs empreintes, dans le dossier dist du projet.
# powershell -ExecutionPolicy Bypass -File construire.ps1
param([string]$Sortie = "$PSScriptRoot\..\..\dist")
$ErrorActionPreference = 'Stop'
(Get-Process -Id $PID).PriorityClass = 'BelowNormal'      # ne ralentit pas un jeu ouvert

$nom = 'Minecraft Dungeons II Trainer'; $fichier = 'Minecraft-Dungeons-II-Trainer'
$projet = "$PSScriptRoot\..\$nom.csproj"
$version = ([xml](Get-Content $projet -Raw -Encoding UTF8)).Project.PropertyGroup.Version
$iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe" | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 est introuvable : https://jrsoftware.org/isdl.php' }
$travail = Join-Path ([IO.Path]::GetTempPath()) "$fichier construction"
New-Item -ItemType Directory -Force $Sortie | Out-Null; $Sortie = (Resolve-Path $Sortie).Path

function Publier([string]$sorte, [string[]]$options) {
    $dossier = Join-Path $travail $sorte
    if (Test-Path "$dossier\publish") { Remove-Item "$dossier\publish" -Recurse -Force }
    $texte = & dotnet publish $projet -c Release --artifacts-path $dossier -nologo -v quiet @options
    if ($LASTEXITCODE) { $texte | Out-Host; throw "La version $sorte ne compile pas." }
    (Get-ChildItem "$dossier\publish" -Recurse -Filter "$nom.exe" | Select-Object -First 1).DirectoryName
}

$portable = Publier 'portable' @()                             # petite, demande .NET 10
$complete = Publier 'complète' @('-p:SelfContained=true')      # tout compris, pour l'installateur

& $iscc /Q "/DDossier=$complete" "/DVersion=$version" "/DSortie=$Sortie" "$PSScriptRoot\installateur.iss"
if ($LASTEXITCODE) { throw "L'installateur ne compile pas." }
Copy-Item "$portable\$nom.exe" "$Sortie\$fichier-portable.exe" -Force
$faits = Get-Item "$Sortie\$fichier-portable.exe", "$Sortie\$fichier-Setup.exe"
[IO.File]::WriteAllText("$Sortie\SHA256SUMS.txt", -join ($faits | ForEach-Object { "$((Get-FileHash $_).Hash.ToLower())  $($_.Name)`n" }))
$faits | Select-Object Name, @{ n = 'Version'; e = { $_.VersionInfo.FileVersion } }, @{ n = 'Mo'; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table -AutoSize
