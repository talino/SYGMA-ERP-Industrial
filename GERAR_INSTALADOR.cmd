@echo off
setlocal EnableExtensions
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0GERAR_INSTALADOR_RC24.ps1"
if errorlevel 1 (
 echo Falha na geracao. Nao distribua arquivos desta tentativa.
 pause
 exit /b 1
)
echo Geracao concluida. Confira o relatorio e a pasta aberta.
pause
exit /b 0
