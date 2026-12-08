$ErrorActionPreference = 'Stop'
# Publica uma compilacao exclusiva de homologacao. Nao chama Inno Setup.
$root = $PSScriptRoot
$stamp = (Get-Date -Format 'yyyyMMdd_HHmmss') + '_' + [guid]::NewGuid().ToString('N').Substring(0,8)
$base = Join-Path $env:LOCALAPPDATA 'SYGMA_Publicacao_Homologacao'
$out = Join-Path $base $stamp
$work = Join-Path ([IO.Path]::GetTempPath()) ('SYGMA_HomologacaoBuild_' + [guid]::NewGuid().ToString('N'))
$report = Join-Path $root ('RESULTADO_ETAPA_23_2_' + $stamp + '.txt')
$catalogHash = 'f251a95eebbb7a064ae1d20d666b2268710bad333d8433d705cf200d787b5bc8'
function Check($condition, [string]$message) {
    if (!$condition) { throw "FALHA: $message" }
    Write-Host "OK: $message" -ForegroundColor Green
}
Start-Transcript -LiteralPath $report
try {
    Write-Host 'SYGMA - ETAPA 23.2 - HOMOLOGACAO ISOLADA (sem instalador)' -ForegroundColor Cyan
    $null = Get-Command dotnet -ErrorAction Stop
    $manifest = Get-Content -LiteralPath (Join-Path $root 'ETAPA_20_GM670_SHA256.json') -Raw | ConvertFrom-Json
    Check (@($manifest.PSObject.Properties).Count -eq 272) 'Manifesto de 272 arquivos GM670'
    Check ((Get-FileHash -LiteralPath (Join-Path $root 'InstallAssets\catalogo_inicial.db') -Algorithm SHA256).Hash -eq $catalogHash) 'Banco inicial original, sem cadastros de teste'
    New-Item -ItemType Directory -Path $work,$out | Out-Null
    foreach ($dir in @('Data','Models','Services','Views','Themes','GM670','InstallAssets','Tests')) {
        Copy-Item -LiteralPath (Join-Path $root $dir) -Destination $work -Recurse
    }
    foreach ($file in @('App.xaml','App.xaml.cs','AssemblyInfo.cs','BrazilianDate.cs','MainWindow.xaml','MainWindow.xaml.cs','SYGMA.Desktop.csproj')) {
        Copy-Item -LiteralPath (Join-Path $root $file) -Destination $work
    }
    $project = Join-Path $work 'SYGMA.Desktop.csproj'
    dotnet publish "$project" -c Release -r win-x64 --self-contained true -p:SygmaProduction=false -p:SygmaIntegration=false -p:SygmaHomologation=true -p:PublishSingleFile=false -o "$out"
    if ($LASTEXITCODE -ne 0) { throw 'Falha na publicacao. Nenhum instalador foi gerado.' }
    foreach ($file in @('SYGMA.Desktop.exe','SYGMA.Desktop.dll','SYGMA.Desktop.deps.json','SYGMA.Desktop.runtimeconfig.json','coreclr.dll','hostfxr.dll','hostpolicy.dll','PresentationFramework.dll')) {
        Check (Test-Path -LiteralPath (Join-Path $out $file) -PathType Leaf) "Arquivo publicado: $file"
    }
    Check (@(Get-ChildItem -LiteralPath $out -Recurse -File -Filter 'e_sqlite3.dll').Count -ge 1) 'Biblioteca nativa SQLite presente'
    $db = Join-Path $out 'InstallAssets\catalogo_inicial.db'
    Check ((Get-FileHash -LiteralPath $db -Algorithm SHA256).Hash -eq $catalogHash) 'Catalogo publicado identico ao original'
    $unexpected = @(Get-ChildItem -LiteralPath $out -Recurse -File | Where-Object { $_.FullName -ne $db -and $_.Name -match '(?i)\.(db|sqlite|sqlite3)(-wal|-shm|-journal)?$|\.sygbackup$' })
    Check ($unexpected.Count -eq 0) 'Nenhum outro banco ou backup publicado'
    foreach ($entry in $manifest.PSObject.Properties) {
        $actual = (Get-FileHash -LiteralPath (Join-Path $out $entry.Name) -Algorithm SHA256).Hash
        if ($actual -ne $entry.Value) { throw "GM670 divergente: $($entry.Name)" }
    }
    $gm = @(Get-ChildItem -LiteralPath (Join-Path $out 'GM670') -Recurse -File | Where-Object { $_.Extension -in '.spr','.png' })
    Check ($gm.Count -eq 272) '272 arquivos SPR/PNG publicados e hashes conferidos'
    $total = (Get-ChildItem -LiteralPath $out -Recurse -File | Measure-Object Length -Sum).Sum
    Write-Host ('Tamanho publicado: {0:N1} MiB' -f ($total / 1MB))
    Write-Host "PUBLICACAO APROVADA: $out" -ForegroundColor Green
    Write-Host 'Ambiente exclusivo: HOMOLOGACAO. Use apenas dados ficticios.' -ForegroundColor Cyan
    Write-Host 'Nenhum instalador gerado. O aplicativo sera aberto para os testes manuais.' -ForegroundColor Cyan
    # Only launch the validated build. Do not write to any active production/test directory.
    foreach ($folder in @('SYGMA_Homologacao_23_2','SYGMA_Backups_Homologacao_23_2','SYGMA_Homologacao_23_2_Logs','SYGMA_Homologacao_23_2_Restore_Pending','SYGMA_Homologacao_23_2_Restore_Previous')) {
        $path = Join-Path $env:LOCALAPPDATA $folder
        if ((Test-Path -LiteralPath $path) -and ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Pasta de homologacao redirecionada: $path. Nao executar."
        }
    }
    $exe = Join-Path $out 'SYGMA.Desktop.exe' 
    Write-Host "Para reabrir, execute: $exe"
    Start-Process -FilePath $exe -WorkingDirectory $out
} finally {
    try { if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force } } finally { Stop-Transcript }
    Write-Host "Relatorio: $report"
}
