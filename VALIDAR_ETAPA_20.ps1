$ErrorActionPreference = 'Stop'
& {
    Set-Location -LiteralPath $PSScriptRoot
    $project = Join-Path $PSScriptRoot 'SYGMA.Desktop.csproj'
    if (!(Test-Path -LiteralPath $project -PathType Leaf)) { throw 'Projeto nao encontrado.' }
    $manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'ETAPA_20_GM670_SHA256.json') -Raw | ConvertFrom-Json
    $entries = @($manifest.PSObject.Properties)
    if ($entries.Count -ne 272) { throw 'Manifesto GM670 invalido.' }
    foreach ($entry in $entries) {
        $file = Join-Path $PSScriptRoot $entry.Name
        $actual = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
        if ($actual -ne $entry.Value) { throw "Arquivo GM670 divergente: $($entry.Name)" }
    }
    Write-Host '272 arquivos GM670 conferidos.' -ForegroundColor Green
    $xamls = @(Get-ChildItem -Path $PSScriptRoot -Filter '*.xaml' -File -Recurse | Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' })
    foreach ($xaml in $xamls) { $null = [xml]([System.IO.File]::ReadAllText($xaml.FullName)) }
    Write-Host "$($xamls.Count) arquivos XAML: XML valido." -ForegroundColor Green
    dotnet build "$project" --no-incremental
    if ($LASTEXITCODE -ne 0) { throw 'Falha de compilacao. Nao execute o SYGMA.' }
    dotnet list "$project" package --vulnerable --include-transitive
    if ($LASTEXITCODE -ne 0) { throw 'Auditoria NuGet nao concluida.' }
    Write-Host 'Verifique os avisos NuGet acima. O codigo de saida nao comprova ausencia de vulnerabilidades.' -ForegroundColor Yellow
    Write-Host 'Nenhum banco foi aberto pelo script. Nenhum instalador foi gerado.' -ForegroundColor Cyan
}
