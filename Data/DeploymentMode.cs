using System.IO;
namespace SYGMA.Desktop.Data;
internal static class DeploymentMode
{
#if SYGMA_PRODUCTION
    public const bool IsProduction = true;
#else
    public const bool IsProduction = false;
#endif
#if SYGMA_HOMOLOGATION
    public const bool IsHomologation = true;
    public static string EnvironmentId => "HOMOLOGACAO";
    public static string DataFolder => "SYGMA_Homologacao_23_2";
    public static string BackupFolder => "SYGMA_Backups_Homologacao_23_2";
    public static string MutexName => @"Local\SYGMA_Homologacao_23_2";
    public static string Title => "SYGMA — HOMOLOGAÇÃO (Etapa 23.2)";
#else
    public const bool IsHomologation = false;
#if SYGMA_INTEGRATION
    public static string EnvironmentId => "TESTE_INTEGRADO";
    public static string DataFolder => Path.Combine(SYGMA.Desktop.Tests.IntegrationRunner.Root,"Dados");
    public static string BackupFolder => Path.Combine(SYGMA.Desktop.Tests.IntegrationRunner.Root,"Backups");
#else
    public static string EnvironmentId => IsProduction ? "PRODUCAO" : "TESTE";
    public static string DataFolder => IsProduction ? "SYGMA_Producao" : "SYGMA_Etiquetas_Teste";
    public static string BackupFolder => IsProduction ? "SYGMA_Backups_Producao" : "SYGMA_Backups_Teste";
#endif
    public static string MutexName => IsProduction ? @"Local\SYGMA_Producao_Etapa18" : @"Local\SYGMA_Etiquetas_Teste_Etapa17";
    public static string Title => IsProduction ? "SYGMA — Produção (1.0 RC24)" : "SYGMA — Teste (Etapa 24)";
#endif
}
