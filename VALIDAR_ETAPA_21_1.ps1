$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$project = Join-Path $PSScriptRoot 'SYGMA.Desktop.csproj'
dotnet build "$project" --no-incremental
if ($LASTEXITCODE -ne 0) { throw 'Falha na compilacao.' }
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'ETAPA_20_GM670_SHA256.json') -Raw | ConvertFrom-Json
if (@($manifest.PSObject.Properties).Count -ne 272) { throw 'Manifesto GM670 invalido.' }
foreach ($entry in $manifest.PSObject.Properties) {
    if ((Get-FileHash -LiteralPath (Join-Path $PSScriptRoot $entry.Name) -Algorithm SHA256).Hash -ne $entry.Value) { throw "GM670 divergente: $($entry.Name)" }
}
$test = Join-Path ([System.IO.Path]::GetTempPath()) ('SYGMA_Teste_' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $test | Out-Null
try {
    Copy-Item (Join-Path $PSScriptRoot 'Data\BrazilianDocument.cs') $test
    Copy-Item (Join-Path $PSScriptRoot 'Services\ProtectedBackup.cs') $test
    @'
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup></Project>
'@ | Set-Content -LiteralPath (Join-Path $test 'Teste.csproj') -Encoding UTF8
    @'
using SYGMA.Desktop.Data;
using SYGMA.Desktop.Services;
static void Check(bool b,string name){if(!b)throw new Exception("FAIL: "+name);Console.WriteLine("OK: "+name);}
Check(BrazilianDocument.IsValid("52998224725","FISICA"),"CPF valid check digits");
Check(!BrazilianDocument.IsValid("52998224726","FISICA"),"CPF invalid check digits");
Check(!BrazilianDocument.IsValid("11111111111","FISICA"),"CPF repeated digits");
Check(BrazilianDocument.IsValid("11222333000181","JURIDICA"),"CNPJ numeric");
Check(BrazilianDocument.IsValid("12ABC34501DE35","JURIDICA"),"CNPJ alphanumeric");
Check(!BrazilianDocument.IsValid("12ABC34501DE36","JURIDICA"),"CNPJ invalid");
string dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
try{
    string input=Path.Combine(dir,"input"),encrypted=Path.Combine(dir,"encrypted"),output=Path.Combine(dir,"output"),bad=Path.Combine(dir,"bad");
    File.WriteAllText(input,"synthetic test only");const string pass="Test-only-2026!";
    ProtectedBackup.Encrypt(input,encrypted,pass);ProtectedBackup.Decrypt(encrypted,output,pass);
    Check(File.ReadAllBytes(input).SequenceEqual(File.ReadAllBytes(output)),"AES roundtrip");
    bool denied=false;try{ProtectedBackup.Decrypt(encrypted,bad,"Wrong-password!");}catch(InvalidDataException){denied=true;}
    Check(denied&&!File.Exists(bad),"wrong password rejected");
    var bytes=File.ReadAllBytes(encrypted);bytes[^1]^=1;File.WriteAllBytes(encrypted,bytes);denied=false;
    try{ProtectedBackup.Decrypt(encrypted,bad,pass);}catch(InvalidDataException){denied=true;}
    Check(denied&&!File.Exists(bad),"tampering rejected");
}finally{Directory.Delete(dir,true);}
'@ | Set-Content -LiteralPath (Join-Path $test 'Program.cs') -Encoding UTF8
    dotnet run --project (Join-Path $test 'Teste.csproj')
    if ($LASTEXITCODE -ne 0) { throw 'Falha nos testes unitarios.' }
} finally { Remove-Item -LiteralPath $test -Recurse -Force }
Write-Host 'Compilacao, GM670 e testes unitarios concluidos. Nenhum banco real foi alterado.' -ForegroundColor Green
