# SYGMA ERP Industrial

**Versão 1.0 RC24 — candidata a lançamento** | Projeto de portfólio de Thiago de Abreu Lino.

Aplicação desktop para organizar processos comerciais, operacionais, industriais e financeiros da indústria de lentes ópticas. Funciona localmente, com banco independente por instalação.

## Funcionalidades

- Catálogo óptico inicial com 352 produtos, filtros e regras comerciais.
- Cadastro de clientes e fornecedores, validação de CPF/CNPJ.
- Estoque, movimentações, compras, vendas e ordens de produção.
- Editor de etiquetas e exportação GM670 (SPR/PNG), com 136 modelos de referência.
- Financeiro integrado e nove relatórios gerenciais (SYGMA Analytics).
- Autenticação, perfis, permissões e auditoria.
- Backup automático local e backup manual protegido com AES-256-GCM.

## Arquitetura e tecnologias

C#, .NET 10, WPF/XAML, SQLite, SQL, PowerShell e Inno Setup. A interface em `Views/` utiliza serviços em `Services/`, repositórios em `Data/` e modelos em `Models/`. Os testes integrados estão em `Tests/`.

## Executar no Windows

Requer SDK .NET 10 e Windows x64 compatível. A restauração inicial dos pacotes pode exigir internet. No PowerShell, na raiz do projeto:

```powershell
dotnet build
```

Para uma primeira execução isolada, utilize o roteiro de homologação:

```powershell
powershell.exe -NoProfile -File .\VALIDAR_ETAPA_23_2.ps1
```

O modo de teste normal requer banco de teste previamente preparado. Não utilize dados reais para homologação.

## Testes e distribuição

```powershell
powershell.exe -NoProfile -File .\VALIDAR_ETAPA_22.ps1
```

Na Etapa 22, 65 verificações automatizadas foram aprovadas no Windows e a auditoria NuGet não identificou pacotes vulneráveis nas fontes consultadas. Esses resultados não substituem a homologação manual.

Para gerar o instalador RC24, instale também Inno Setup e execute `GERAR_INSTALADOR.cmd`. Consulte `ETAPA_24_LEIA-ME.txt`.

## Estado e limitações

- A impressão física GM670 e a leitura de código de barras ainda precisam ser homologadas.
- Instalação, atualização e desinstalação RC24 em outros computadores e assinatura digital permanecem pendentes.
- Não há sincronização de dados entre computadores nem emissão de NF-e.
- O banco ativo e os backups automáticos não são criptografados.
- O arquivo `InstallAssets/catalogo_inicial.db` é o catálogo inicial de distribuição; não é um banco operacional.

## Material de portfólio

A apresentação de 15 slides está em `docs/SYGMA_LinkedIn_Portfolio.pdf`.

## Direitos e privacidade

Este repositório é destinado inicialmente a acesso privado. Nenhuma licença de código aberto foi concedida. Antes de tornar o repositório público, revise a titularidade do código e a autorização de divulgação das artes, marcas, biblioteca GM670 e dados do catálogo. Não inclua bancos operacionais, backups, senhas ou dados pessoais de clientes.

Desenvolvimento com apoio de ferramentas de inteligência artificial.
