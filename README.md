# SYGMA ERP Industrial

**Da lente ao controle industrial.**

Aplicação desktop para gestão da indústria de lentes ópticas, integrando operações comerciais, produção, estoque e financeiro em uma única plataforma local.

`C#` · `.NET 10` · `WPF / XAML` · `SQLite` · `Windows x64`

**Autor:** Thiago de Abreu Lino | **Versão:** 1.0.0-rc.24 | **Status:** candidata a lançamento

![Dashboard do SYGMA no ambiente de homologação](docs/screenshots/dashboard.png)

*Ambiente de homologação da Etapa 23.2, inicializado com catálogo e estoque zerado.*

| 352 produtos | 136 modelos GM670 | 65 verificações aprovadas | 9 relatórios |
| :---: | :---: | :---: | :---: |
| Catálogo inicial | Biblioteca de referência | Execução da Etapa 22 no Windows | SYGMA Analytics |

[Apresentação profissional (PDF, 15 slides)](docs/SYGMA_LinkedIn_Portfolio.pdf) · [Arquitetura](#arquitetura) · [Funcionalidades](#funcionalidades) · [Execução](#execução-no-windows) · [Qualidade](#qualidade-e-segurança)

## O desafio

Centralizar o fluxo operacional de uma indústria óptica: organizar o catálogo de lentes, registrar compras e recebimentos, acompanhar a fabricação e a qualidade, controlar os saldos, gerar etiquetas e integrar vendas a contas a receber.

A solução adota persistência local e transações SQLite, com foco em rastreabilidade, validação das regras de negócio e continuidade da operação offline. Cada instalação possui banco independente; não há sincronização multiusuário em rede.

## Funcionalidades

| Módulo | Usabilidade e integração |
| --- | --- |
| Dashboard | Consultar produtos, estoque baixo, ordens abertas e movimentações recentes. |
| Produtos e lentes | Filtrar por fabricante, tratamento, base e adição; cadastrar, editar, duplicar e gerar etiquetas. |
| Clientes e fornecedores | Cadastrar, consultar, editar e ativar/inativar registros; validar CPF/CNPJ. |
| Estoque | Registrar entradas, saídas, ajustes e inventário físico; consultar histórico e impedir saldo negativo. |
| Compras | Criar e aprovar pedidos, receber parcial ou totalmente, atualizar estoque e gerar títulos financeiros. |
| Produção | Planejar ordens, registrar lote, quantidades aprovadas e rejeitadas; incorporar aprovadas ao estoque. |
| Etiquetas | Selecionar produtos ou criar modelos, visualizar e exportar SPR/PNG em ZIP ou pendrive para GM670. |
| Vendas | Criar e aprovar pedidos, confirmar disponibilidade, baixar estoque e gerar contas a receber. |
| Financeiro | Acompanhar contas a pagar e receber, vencimentos, baixas e fluxo realizado. |
| Relatórios | Selecionar período, consultar indicadores gerenciais e exportar CSV. |
| Administração | Gerenciar usuários, perfis, permissões, auditoria e integridade do estoque. |
| Backup | Criar cópias automáticas locais, verificar arquivos e restaurar backups compatíveis; opção manual criptografada. |

## Galeria de telas

Capturas reais das etapas de desenvolvimento e homologação, com recortes para omitir informações pessoais e caminhos locais. Algumas telas correspondem a versões anteriores à RC24; os valores exibidos são de teste. As artes industriais permanecem sujeitas à revisão de direitos de divulgação.

### Catálogo, estoque e cadastros

![Catálogo de produtos e lentes — Etapa 09](docs/screenshots/catalog.png)

![Central de estoque — Etapa 10](docs/screenshots/stock.png)

<details>
<summary>Clientes e fornecedores — Etapas 07 e 08</summary>

![Central de clientes](docs/screenshots/customers.png)

![Central de fornecedores](docs/screenshots/suppliers.png)

</details>

### Operação comercial e financeira

![Central de compras — Etapa 11](docs/screenshots/purchase.png)

<details>
<summary>Vendas e financeiro — Etapas 12 e 14</summary>

![Central de vendas](docs/screenshots/sales.png)

![Central financeira](docs/screenshots/finance.png)

A confirmação da venda é interna; não equivale à emissão de NF-e.

</details>

### Produção e etiquetas industriais

```mermaid
flowchart LR
    A[Planejar ordem] --> B[Registrar fabricacao e lote]
    B --> C[Conferir qualidade]
    C --> D[Aprovadas entram no estoque]
    C --> E[Registrar rejeitadas]
```

*Diagrama do fluxo implementado, não uma captura de tela. Matéria-prima: registro informativo, sem consumo automático.*

![Prévia de um modelo original de etiqueta GM670](docs/screenshots/label.png)

Os modelos usam imagens de 1216 × 308 px. A estrutura digital de um modelo original e de uma etiqueta gerada foi aprovada; impressão física e leitura por scanner ainda pendentes.

### Business Intelligence

![SYGMA Analytics — Etapa 15](docs/screenshots/bi.png)

### Segurança e continuidade

<details>
<summary>Auditoria e backup — Etapas 19 e 17.1</summary>

![Trilha de auditoria](docs/screenshots/audit.png)

![Central de backup e restauração](docs/screenshots/backup.png)

</details>

## Arquitetura

```mermaid
flowchart TD
    UI[WPF / XAML - Views] --> S[Servicos C# e regras de negocio]
    UI --> R[Repositorios - Data]
    S --> R
    R --> DB[(SQLite local)]
    M[Models - entidades] --- S
    S --> GM[Exportacao GM670 - SPR e PNG]
    S --> BK[Backup e restauracao]
```

*Visão conceitual dos componentes; algumas telas também acessam diretamente os repositórios.*

| Tecnologia | Aplicação |
| --- | --- |
| C# / .NET 10 | Aplicação, regras de negócio e serviços |
| WPF / XAML | Interface desktop e temas visuais |
| Microsoft.Data.Sqlite / SQL | Persistência, consultas, índices e transações |
| PowerShell | Automação de compilação, publicação e validação |
| Inno Setup | Empacotamento e instalação no Windows |
| Git / GitHub | Versionamento e documentação |

```text
SYGMA-ERP-Industrial/
├── Data/           # Persistência e repositórios
├── Models/         # Entidades de domínio
├── Services/       # Serviços e regras de negócio
├── Views/          # Telas e formulários WPF
├── Themes/         # Recursos de interface
├── Tests/          # Executor de testes integrados
├── GM670/          # Biblioteca de etiquetas
├── InstallAssets/  # Catálogo inicial e recursos
├── Instalador/     # Configuração do instalador
└── docs/           # Apresentação e capturas
```

## Execução no Windows

Pré-requisitos: Windows x64 compatível (preferencialmente Windows 11 atualizado), SDK .NET 10. O restore inicial pode exigir internet. Execute a partir da raiz do repositório:

```powershell
dotnet restore
dotnet build
```

Para inicializar uma base independente com catálogo de distribuição e configurar o primeiro administrador, utilize a publicação de homologação:

```powershell
powershell.exe -NoProfile -File .\VALIDAR_ETAPA_23_2.ps1
```

Revise o script antes de executá-lo. O script publica e abre o aplicativo em modo de homologação, separado de teste e produção. Use apenas dados fictícios. O modo de desenvolvimento padrão requer um banco de teste previamente preparado; não substitua bancos existentes.

## Qualidade e segurança

A suíte de integração executa os repositórios e serviços em uma base temporária. Na Etapa 22, em 05/12/2026, foram aprovadas **65 verificações**, sem falhas reportadas. A auditoria NuGet dessa execução não identificou pacotes vulneráveis nas fontes consultadas.

![Resultado real da execução automatizada no Windows](docs/screenshots/test.png)

Para executar novamente:

```powershell
powershell.exe -NoProfile -File .\VALIDAR_ETAPA_22.ps1
```

Cenários abrangidos: autenticação, autorização, compras, recebimentos, produção, vendas, financeiro, estornos, estoque, backup e integridade referencial. A suíte não substitui homologação manual, de impressão e segurança completa.

- Autenticação com derivação de senha PBKDF2-SHA256 e controle por perfil.
- Backup manual protegido com AES-256-GCM; verificação de integridade e isolamento de ambientes.
- Registro de eventos administrativos, tratamento de falhas e logs locais.
- O banco ativo e os backups automáticos não são criptografados; devem permanecer em armazenamento protegido.

## Distribuição

O primeiro instalador RC18 foi gerado no Windows. O gerador RC24 está preparado para publicação self-contained em Windows x64, incluindo runtime .NET, SQLite e catálogo inicial.

![Registro do instalador RC18 gerado](docs/screenshots/installer.png)

Para gerar o instalador RC24, instale o Inno Setup 6/7, além do SDK .NET 10, e execute:

```powershell
.\GERAR_INSTALADOR.cmd
```

Consulte [o roteiro da RC24](ETAPA_24_LEIA-ME.txt). O executável esperado é `SYGMA_Setup_1.0_RC24.exe`, em `bin\Etapa24\` dentro da pasta da geração. Faça backup antes de atualizar qualquer instalação existente.

## Estado e próximos passos

| Entrega | Situação |
| --- | --- |
| Módulos e identidade visual | Implementados; catálogo com funcionalidades ainda parciais |
| Suíte integrada | 65 verificações aprovadas na Etapa 22 |
| Ambiente isolado de homologação | Inicialização confirmada no Windows |
| Estrutura digital GM670 | Dois pacotes verificados |
| Instalador RC24 | Gerador preparado; homologação da distribuição pendente |
| Impressão física, scanner e assinatura digital | Pendentes |
| Pipeline CI/CD | Planejado, ainda não implementado |

Não há emissão de NF-e ou sincronização de dados entre computadores. A RC24 não é uma versão comercial plenamente homologada.

## Autor e competências

**Thiago de Abreu Lino** — projeto de portfólio de Engenharia de Software.

[Perfil GitHub](https://github.com/talino) · [Apresentação do projeto](docs/SYGMA_LinkedIn_Portfolio.pdf)

Competências trabalhadas: levantamento de requisitos, arquitetura desktop, modelagem relacional, transações, regras de negócio, segurança, testes integrados, automação e distribuição. Desenvolvimento com apoio de ferramentas de inteligência artificial.

## Direitos e privacidade

Repositório inicialmente privado. Nenhuma licença de código aberto foi concedida. Antes de qualquer divulgação pública, revise titularidade do código, autorização das artes, marcas, modelos GM670 e catálogo, além de dados e credenciais. O arquivo `InstallAssets/catalogo_inicial.db` é o catálogo de distribuição e não um banco operacional. Não envie bancos operacionais, backups, senhas nem informações pessoais de clientes.
