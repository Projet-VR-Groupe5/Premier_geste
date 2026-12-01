<#
.SYNOPSIS
  Fabrique les voix du scénario avec une voix de synthèse française de Windows, en attendant les vraies prises de l'équipe.

.DESCRIPTION
  - Lit les textes dans docs/textes-voix.md (tableaux : `01_Accueil.wav`, `Repartiteur_01.wav`, `DEA_Analyse.wav`…).
  - Écrit un fichier WAV par texte dans Assets/_Project/Audio/Voix, avec le nom exact attendu par le jeu.
  - Ne remplace JAMAIS une voix qui existe déjà, en .wav, .mp3 ou .ogg (vraie prise ou voix ElevenLabs), sauf avec -Remplacer.
  - Voix différentes : une pour l'instructeur, une autre pour le répartiteur du 911 (si Windows en a deux).
  Ensuite, dans Unity : Premiers Gestes → Installer le guidage dans Main, puis Ctrl+S.

  Il faut une voix française dans Windows : Paramètres → Heure et langue → Voix → Gérer les voix → Ajouter des voix
  → Français (Canada) ou Français (France).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Outils\generer-voix.ps1
  powershell -ExecutionPolicy Bypass -File Outils\generer-voix.ps1 -Liste
  powershell -ExecutionPolicy Bypass -File Outils\generer-voix.ps1 -Remplacer
#>
param(
    [switch]$Remplacer,          # Refaire aussi les fichiers qui existent déjà
    [switch]$Liste,              # Seulement afficher les voix disponibles et les textes trouvés
    [string]$Dossier,            # Dossier de sortie (par défaut : Assets/_Project/Audio/Voix)
    [string]$Langue = 'fr'       # Langue des voix (fr = toutes les voix françaises)
)

$ErrorActionPreference = 'Stop'
$racine = Split-Path -Parent $PSScriptRoot
$textes = Join-Path $racine 'docs\textes-voix.md'
if (-not $Dossier) { $Dossier = Join-Path $racine 'Assets\_Project\Audio\Voix' }

# --- Les textes : une ligne de tableau par fichier ---
$lignes = @()
foreach ($ligne in Get-Content -Path $textes -Encoding UTF8) {
    if ($ligne -match '^\|\s*`([A-Za-z0-9_]+)\.wav`\s*\|[^|]*\|\s*(.+?)\s*\|\s*$') {
        $nom = $Matches[1]
        $role = if ($nom -like 'Repartiteur_*') { 'repartiteur' } elseif ($nom -like 'DEA_*') { 'dea' } else { 'instructeur' }
        $lignes += [pscustomobject]@{ Nom = $nom; Role = $role; Texte = $Matches[2] }
    }
}
if ($lignes.Count -eq 0) { throw "Aucun texte trouvé dans $textes." }

# --- Les voix de Windows (voix « OneCore », les plus nombreuses) ---
Add-Type -AssemblyName System.Runtime.WindowsRuntime
[void][Windows.Media.SpeechSynthesis.SpeechSynthesizer, Windows.Media.SpeechSynthesis, ContentType = WindowsRuntime]
[void][Windows.Storage.Streams.DataReader, Windows.Storage.Streams, ContentType = WindowsRuntime]
$enTache = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
    $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'
} | Select-Object -First 1
function Attendre($operation, [Type]$type) {
    $tache = $enTache.MakeGenericMethod($type).Invoke($null, @($operation))
    [void]$tache.Wait(-1)
    return $tache.Result
}

$voix = @([Windows.Media.SpeechSynthesis.SpeechSynthesizer]::AllVoices | Where-Object { $_.Language -like "$Langue*" })
Write-Host "Voix disponibles ($Langue) :"
if ($voix.Count -eq 0) {
    Write-Host "  aucune"
    Write-Host ""
    Write-Host "Ajoute une voix française dans Windows : Paramètres > Heure et langue > Voix > Gérer les voix > Ajouter des voix > Français (Canada)."
    Write-Host "Puis relance ce script."
    exit 1
}
$voix | ForEach-Object { Write-Host "  $($_.DisplayName) | $($_.Language) | $($_.Gender)" }

# Instructeur : de préférence une voix du Canada ; répartiteur : une autre voix (si possible de l'autre genre)
function Choisir($liste, $exclue) {
    $ordre = $liste | Sort-Object @{ Expression = { if ($_.Language -like '*CA') { 0 } else { 1 } } }, DisplayName
    $autres = @($ordre | Where-Object { $exclue -eq $null -or $_.Id -ne $exclue.Id })
    if ($exclue -ne $null) {
        $autreGenre = @($autres | Where-Object { $_.Gender -ne $exclue.Gender -and $_.Language -eq $exclue.Language })
        if ($autreGenre.Count -gt 0) { return $autreGenre[0] }
        $autreGenre = @($autres | Where-Object { $_.Gender -ne $exclue.Gender })
        if ($autreGenre.Count -gt 0) { return $autreGenre[0] }
    }
    if ($autres.Count -gt 0) { return $autres[0] }
    return $ordre[0]
}
$voixInstructeur = Choisir $voix $null
$voixRepartiteur = Choisir $voix $voixInstructeur
$voixDea = $voixInstructeur
Write-Host ""
Write-Host "Instructeur : $($voixInstructeur.DisplayName) ($($voixInstructeur.Language))"
Write-Host "Répartiteur : $($voixRepartiteur.DisplayName) ($($voixRepartiteur.Language))"
Write-Host ""

if ($Liste) {
    $lignes | ForEach-Object { Write-Host "$($_.Nom).wav [$($_.Role)] : $($_.Texte)" }
    exit 0
}

# Ce qui se lit mal tel quel
function Prononcer([string]$texte) {
    $t = $texte -replace '9-1-1', 'neuf-un-un' -replace '\bDEA\b', 'D.E.A.' -replace '[«»]', '"'
    return $t
}

New-Item -ItemType Directory -Force -Path $Dossier | Out-Null
$synthe = New-Object Windows.Media.SpeechSynthesis.SpeechSynthesizer
$faits = 0; $gardes = 0
foreach ($l in $lignes) {
    $fichier = Join-Path $Dossier "$($l.Nom).wav"
    # Une voix déjà là, même en .mp3 ou .ogg (ex. ElevenLabs), est gardée : le jeu choisirait sinon le .wav en premier
    $existant = @('.wav', '.mp3', '.ogg') | ForEach-Object { Join-Path $Dossier "$($l.Nom)$_" } | Where-Object { Test-Path $_ } | Select-Object -First 1
    if ($existant -and -not $Remplacer) {
        Write-Host "  gardé    $(Split-Path $existant -Leaf) (existe déjà)"
        $gardes++
        continue
    }
    $v = switch ($l.Role) { 'repartiteur' { $voixRepartiteur } 'dea' { $voixDea } default { $voixInstructeur } }
    $vitesse = switch ($l.Role) { 'repartiteur' { '0%' } default { '-8%' } }
    $texte = [System.Security.SecurityElement]::Escape((Prononcer $l.Texte))
    $ssml = "<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='$($v.Language)'>" +
            "<break time='250ms'/><prosody rate='$vitesse'>$texte</prosody><break time='300ms'/></speak>"
    $synthe.Voice = $v
    $flux = Attendre ($synthe.SynthesizeSsmlToStreamAsync($ssml)) ([Windows.Media.SpeechSynthesis.SpeechSynthesisStream])
    $lecteur = New-Object Windows.Storage.Streams.DataReader($flux.GetInputStreamAt(0))
    $taille = [uint32]$flux.Size
    [void](Attendre ($lecteur.LoadAsync($taille)) ([uint32]))
    $octets = New-Object byte[] $taille
    $lecteur.ReadBytes($octets)
    [IO.File]::WriteAllBytes($fichier, $octets)
    $lecteur.Dispose(); $flux.Dispose()
    $debit = [BitConverter]::ToInt32($octets, 28) # Octets par seconde, lu dans l'en-tête du WAV
    Write-Host ("  créé     {0}.wav ({1:0.0} s, {2})" -f $l.Nom, (($taille - 44) / [Math]::Max($debit, 1)), $v.DisplayName)
    $faits++
}
Write-Host ""
Write-Host "$faits fichier(s) créé(s), $gardes gardé(s) dans $Dossier."
Write-Host "Dans Unity : Premiers Gestes > Installer le guidage dans Main, puis Ctrl+S."
