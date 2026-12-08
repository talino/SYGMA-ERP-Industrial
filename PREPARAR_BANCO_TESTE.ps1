$ErrorActionPreference = 'Stop'
$origem = Join-Path $env:LOCALAPPDATA 'SYGMA'
$destino = Join-Path $env:LOCALAPPDATA 'SYGMA_Etiquetas_Teste'
$origemDb = Join-Path $origem 'sygma.db'
$destinoDb = Join-Path $destino 'sygma.db'
if (!(Test-Path -LiteralPath $origemDb)) { throw 'Banco original nao encontrado. Copie o sygma.db recuperado manualmente para a pasta de teste.' }
if (Test-Path -LiteralPath $destinoDb) { Write-Host 'Banco de teste ja existe. Nenhum arquivo substituido.'; return }
$wal = "$origemDb-wal"
if ((Test-Path -LiteralPath $wal) -and (Get-Item -LiteralPath $wal).Length -gt 0) { throw 'WAL com dados pendentes. Feche o SYGMA antes de copiar o banco; nao copie somente o arquivo principal.' }
New-Item -ItemType Directory -Path $destino -Force | Out-Null
Copy-Item -LiteralPath $origemDb -Destination $destinoDb -ErrorAction Stop
Write-Host "Copia de teste criada: $destinoDb" -ForegroundColor Green
