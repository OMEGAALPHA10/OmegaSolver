using System.Threading;
using System.Windows;
using OmegaSolver.Core;
using OmegaSolver.Features;
using OmegaSolver.UI;

namespace OmegaSolver;

public partial class App : Application
{
    private Mutex? _mutex;
    private bool _mutexOwned;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Length > 0)
        {
            Core.NativeMethods.AttachParentConsole();
            int code = Cli.Run(e.Args);
            Shutdown(code);
            return;
        }

        AcquireMutex();
        if (!_mutexOwned)
        {
            try
            {
                MessageBox.Show(Loc.Get("SingleInstance_Message"), Loc.Get("SingleInstance_Title"),
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch { }
            try { _mutex?.Dispose(); } catch { }
            Shutdown(0);
            return;
        }

        NativeMethods.SetTaskbarIdentity();
        Modules.Extensions.OmegaHQ.Initialize();

        var window = new MainWindow();
        MainWindow = window;

        try { ProfileService.Prompt(); }
        catch (Exception ex) { try { Log.Write("[Features] perfil: " + ex.Message); } catch { } }
        try { PolicyGate.Apply(window); } catch { }
        try { QuickActions.Wire(window); } catch { }
        try { CustomButtons.Render(window); } catch { }
        try { AutoClean.Start(); } catch { }

        window.Show();
    }

    private void AcquireMutex()
    {
        try
        {
            _mutex = new Mutex(false, AppPaths.MutexName);
            try { _mutexOwned = _mutex.WaitOne(0, false); }
            catch (AbandonedMutexException) { _mutexOwned = true; }
        }
        catch { _mutexOwned = false; }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { if (_mutexOwned && _mutex is not null) _mutex.ReleaseMutex(); } catch { }
        try { _mutex?.Dispose(); } catch { }
        base.OnExit(e);
    }
}
