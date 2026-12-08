# SYGMA — Etapa 20 | Auditoria técnica inicial

**Data:** 05/12/2026  
**Base:** SYGMA_Etapa_19_Visual_Premium.zip e banco recuperado sygma.db, disponíveis nesta conversa.  
**Escopo:** inspeção estática dirigida, verificações SQLite somente leitura, integridade dos ZIPs e ativos GM670. Não é uma certificação de segurança nem homologação comercial.

## 1. Evidências verificadas

- ZIP RC19: 361 entradas, CRC sem erro; 56 arquivos C# e 21 XAML (XML bem formado).
- Banco inicial InstallAssets/catalogo_inicial.db: PRAGMA integrity_check = ok; PRAGMA foreign_key_check = 0 linhas; DatabaseVersion = 8. 352 produtos, 352 registros Inventory, saldo total zero, zero saldos negativos. Sem usuários, clientes, fornecedores, compras, vendas, produção, movimentações ou recebimentos. Nenhuma divergência Products.Quantity / Inventory.Quantity.
- Banco recuperado sygma.db: PRAGMA integrity_check = ok; PRAGMA foreign_key_check = 0 linhas; DatabaseVersion = 8. 352 produtos, 352 registros Inventory, saldo total 17, zero saldos negativos; 1 usuário, 4 clientes, 3 fornecedores, 1 pedido de compra, 1 recebimento e 8 movimentações; 0 vendas e 0 ordens de produção nesta cópia histórica. Não representa os dados atuais do Windows do usuário.
- GM670: 136 SPR JSON válidos e 136 PNG distintos referenciados; todos os PNG abrem e têm 1216 × 308 pixels. SHA-256 dos 272 arquivos coincide com Etapa 02 e Etapa 18; ZIPs comparados passaram no CRC. O teste físico da impressora não foi executado.
- RC19 tem referências Microsoft.Data.Sqlite 10.0.10 e SQLitePCLRaw.lib.e_sqlite3 3.53.3. A versão nativa 3.53.3 apareceu na captura da Etapa 17.1, mas não foi executada ou auditada via NuGet neste ambiente.
- Cópia Etapa 20: consolida as duas alterações XAML do script 19.1 já validado pelo usuário. Não modifica repositórios, serviços, regras de negócio, banco inicial ou configuração do instalador. Nome de versão interno permanece RC19; não gerar instalador agora.

## 2. Achados e plano de correções

| ID | Prioridade | Evidência no código / dados | Ação e critério de aceitação |
|---|---|---|---|
| A01 | Alta | Banco recuperado: IDs 294 e 316 têm Products.Quantity = 0, mas Inventory.Quantity = 10 e 7, respectivamente. | Manter Inventory como fonte oficial; criar reconciliação auditável e testada. Não alterar os 17 itens sem conferência. |
| A02 | Alta | Services/BackupService.cs: BackupManifest contém Version, CreatedUtc e Files, sem identificação de ambiente. InspectCore/CheckDb não distinguem teste e produção. | Identificar origem no manifesto e no banco; bloquear restauração entre ambientes por padrão; definir fluxo de migração explícito e testar backups legados. |
| A03 | Alta | Data/DeploymentMode.cs e DatabaseService.cs: banco local por perfil Windows; permissões de aplicativo não são isolamento dos arquivos. BackupService gera ZIP sem criptografia. | Revisar ACLs, proteção de dados e backups externos criptografados; planejar criptografia e recuperação de chaves antes de uso comercial. Não abrir SQLite compartilhado em rede. |
| A04 | Alta | DatabaseService.Initialize aceita DatabaseVersion >= 8; BackupService.CheckDb exige exatamente 8. Vários repositórios criam tabelas complementares ao abrir. | Centralizar migrações, identificar versão do esquema e rejeitar versões futuras incompatíveis; testar upgrade e recuperação. |
| A05 | Alta | SalesRepository, PurchaseRepository, StockRepository, ProductionRepository e FinanceRepository usam transações e validações; não há teste WPF integrado executado aqui. | Executar fluxos completos em base descartável, incluindo rollback, duplicidade, saldo insuficiente, cancelamento e baixas financeiras. |
| A06 | Média | CustomerRepository.Save e SupplierRepository.Save verificam formato/duplicidade, não dígitos verificadores. | Validar CPF e CNPJ numérico e alfanumérico conforme regras aplicáveis, sem eliminar cadastros legados. Testar casos válidos, inválidos e vazios. |
| A07 | Média | SecurityService.Allowed abre conexão e chama MustChange (outra conexão). GetLensCatalog em DatabaseService não possui Require e não tem chamadores encontrados. | Revisar autorização e vinculação da sessão ao operador; proteger/remover API legada; medir acessos repetidos, testar todos os perfis e operações. |
| A08 | Média | Gm670ProjectNumberService.Reserve consulta histórico completo de ZIP/USB a cada reserva; LabelHistoryService.Load também lê todos os registros. | Medir com volume grande, implementar índices/paginação e evitar varredura repetida preservando numeração. |
| A09 | Média | Financeiro atual trabalha com um título por documento, sem parcelamento/conciliação; produção ainda sem consumo automático de insumos. | Planejar incrementos funcionais e definir critérios comerciais antes de classificar a versão como completa. |
| A10 | Alta | Instalador RC19 sem assinatura; não há evidência de upgrade/desinstalação homologados. | Testar em máquina limpa e atualização RC18 -> versão final com backup; manter AppId e dados. Assinar o instalador antes de distribuição comercial. |

As prioridades acima são avaliação inicial por impacto, não pontuação CVSS. Não há alegação de exploração nem de que todo o código tenha sido revisado linha por linha.

## 3. Roteiro de homologação (base de teste isolada)

1. Compilar no Windows (dotnet build --no-incremental) e executar auditoria NuGet incluindo transitivas; registrar falhas e avisos. Testar formulário de datas no Analytics, inclusive 31/02/2026 rejeitado.
2. Login: administrador e perfil consulta; testar troca de senha, bloqueio, logout, inatividade, acesso direto a operações restritas. Não divulgar senhas.
3. Clientes e fornecedores: criar/editar/inativar cadastros fictícios; bloquear documentos duplicados; conferir pesquisa.
4. Produtos: criar item fictício com saldo 0, preço e código únicos. Gerar etiqueta sem alterar saldo.
5. Compras: pedido de 10 unidades a R$ 10,00; aprovar, receber 4 e depois 6 com documentos distintos. Saldo esperado 10, contas a pagar R$ 100,00. Rejeitar repetição e excesso.
6. Vendas: vender 3 unidades a R$ 25,00; confirmar; saldo esperado 7, conta a receber R$ 75,00. Rejeitar tentativa de vender 8. Receber R$ 25,00; saldo a receber R$ 50,00; bloquear cancelamento até estornar baixa. Estornar baixa e venda se elegível; saldo volta a 10.
7. Produção: planejar 10, registrar 8 aprovadas e 2 rejeitadas; finalizar. Saldo esperado 18 após o estorno da venda; impedir finalização duplicada. Testar estorno em condição elegível.
8. Analytics: conferir valores com operações confirmadas e não canceladas, datas brasileiras e CSV. Compras recebidas não equivalem ao custo das vendas. Fluxo realizado não é saldo bancário.
9. Backup: criar e verificar ZIP; restaurar somente numa instalação/base descartável, confirmar contagens, integridade e sequência de etiqueta. Não testar restauração em produção.
10. GM670: exportar modelo original e novo, conferir SPR/PNG, pendrive, data, leitura do código de barras e impressão física.
11. Instalador definitivo somente após as correções e testes integrados: instalação limpa, offline, atualização e desinstalação com preservação dos dados. Assinatura e aprovação de distribuição.

## 4. Limitações

Não há runtime .NET/WPF ou Windows neste ambiente de auditoria. A compilação, testes end-to-end, auditoria NuGet atual, acesso ao banco atualizado no computador, avaliação de desempenho sob carga e impressão física não foram executados. Não foi realizada alteração em nenhum banco. A Etapa 19.1 local foi reproduzida a partir do script enviado na conversa; alterações adicionais eventualmente realizadas no computador não estão incluídas. A Etapa 20 é uma revisão técnica inicial, não homologação de produção.
