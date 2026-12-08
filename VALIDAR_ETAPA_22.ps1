$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$report = Join-Path $PSScriptRoot ('RESULTADO_ETAPA_22_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '.txt')
$work = Join-Path ([IO.Path]::GetTempPath()) ('SYGMA_BuildTest_' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
Start-Transcript -LiteralPath $report
try {
    Write-Host 'ETAPA 22 - compilacao, testes unitarios e integracao isolada' -ForegroundColor Cyan
    # Compile the normal application and run the existing document/crypto and GM670 checks.
    & (Join-Path $PSScriptRoot 'VALIDAR_ETAPA_21_1.ps1')
    # A second build in a separate directory uses only source files, never real local databases.
    foreach ($dir in @('Data','Models','Services','Views','Themes','GM670','InstallAssets','Tests')) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $dir) -Destination $work -Recurse
    }
    foreach ($file in @('App.xaml','App.xaml.cs','AssemblyInfo.cs','BrazilianDate.cs','MainWindow.xaml','MainWindow.xaml.cs','SYGMA.Desktop.csproj')) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $work
    }
    $testProject = Join-Path $work 'SYGMA.Desktop.csproj'
    dotnet build "$testProject" -p:SygmaIntegration=true -p:SygmaProduction=false --no-incremental
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar o executor de integracao.' }
    $dll = Join-Path $work 'bin\Debug\net10.0-windows\SYGMA.Desktop.dll'
    dotnet "$dll"
    if ($LASTEXITCODE -ne 0) { throw 'Falha no teste integrado. Confira a primeira mensagem de erro.' }
    Write-Host 'Auditoria NuGet (confira avisos e fontes consultadas):' -ForegroundColor Cyan
    dotnet list (Join-Path $PSScriptRoot 'SYGMA.Desktop.csproj') package --vulnerable --include-transitive
    if ($LASTEXITCODE -ne 0) { throw 'Nao foi possivel concluir a auditoria NuGet.' }
    Write-Host 'Testes automatizados concluidos. Revise a auditoria NuGet e realize os testes de interface e impressao fisica.' -ForegroundColor Green
} finally {
    try { Remove-Item -LiteralPath $work -Recurse -Force } finally { Stop-Transcript }
    Write-Host "Relatorio: $report"
}
