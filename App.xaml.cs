using SYGMA.Desktop.Data;
using SYGMA.Desktop.Views;
using System.Windows;
using System.Threading;
using SYGMA.Desktop.Services;

namespace SYGMA.Desktop;

public partial class App : Application
{
    private Mutex? _instance;
    private bool _ownsMutex;
    protected override void OnExit(ExitEventArgs e)
    {
        if(_ownsMutex)_instance?.ReleaseMutex();
        _instance?.Dispose();
        base.OnExit(e);
    }
    protected override void OnStartup(
        StartupEventArgs e)
    {
        DispatcherUnhandledException += (_,args)=>
        {
            string id=TechnicalLog.Record("UI_FATAL",args.Exception);
            args.Handled=true;
            MessageBox.Show("O SYGMA encontrou uma falha inesperada e será encerrado para proteger os dados. Referência: "+id,"SYGMA",MessageBoxButton.OK,MessageBoxImage.Error);
            Shutdown(1);
        };
        AppDomain.CurrentDomain.UnhandledException += (_,args)=>{if(args.ExceptionObject is Exception ex)TechnicalLog.Record("PROCESSO_FATAL",ex);};
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_,args)=>TechnicalLog.Record("TAREFA_NAO_OBSERVADA",args.Exception);
        base.OnStartup(e);

        try
        {
            _instance=new Mutex(false,DeploymentMode.MutexName);
            try{_ownsMutex=_instance.WaitOne(0);}catch(AbandonedMutexException){_ownsMutex=true;}
            if(!_ownsMutex){MessageBox.Show("O SYGMA já está aberto nesta sessão.");Shutdown();return;}
            bool restored=BackupService.ApplyPending();
            if ((DeploymentMode.IsProduction || DeploymentMode.IsHomologation) && !System.IO.File.Exists(DatabaseService.CurrentDatabasePath))
            {
                ShutdownMode=ShutdownMode.OnExplicitShutdown;
                var setup = new FirstRunWindow();
                if (setup.ShowDialog()!=true) { Shutdown(); return; }
            }
            DatabaseService.Initialize();
            SecurityService.Initialize();
            if(restored){SecurityService.RestoredAudit();MessageBox.Show("Restauração concluída. Entre com a senha válida na data do backup. A pasta anterior foi preservada.","SYGMA");}
            try{BackupService.Automatic();}catch(Exception ex){TechnicalLog.Record("BACKUP_AUTO",ex);MessageBox.Show("Backup automático não realizado: "+ex.Message,"SYGMA",MessageBoxButton.OK,MessageBoxImage.Warning);}

            LoginWindow loginWindow = new();

            loginWindow.Show();
            MainWindow=loginWindow;
            ShutdownMode=ShutdownMode.OnLastWindowClose;
        }
        catch (Exception exception)
        {
            TechnicalLog.Record("INICIALIZACAO",exception);
            MessageBox.Show(
                $"Não foi possível iniciar o SYGMA.\n\n{exception.Message}",
                "Erro de inicialização",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown();
        }
    }
}