using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using OmegaSolver.UI;

namespace OmegaSolver.Core;

/// <summary>
/// Equivalente a Invoke-OmegaTaskAsync / Invoke-OmegaTask: overlay de carga,
/// rotacion de pasos, mensajes reales con "[Ns]" y watchdog.
/// </summary>
public static class TaskRunner
{
    private static int _active;

    public static bool IsBusy => _active > 0;

    private static Palette? CurrentPalette => Ui.Main?.CurrentPalette;

    private static OmegaLoadingWindow ShowOverlay(Window owner, string title, string[] steps)
    {
        var palette = CurrentPalette;
        var window = new OmegaLoadingWindow(title, steps.Length > 0 ? steps[0] : string.Empty, palette);
        try
        {
            window.Owner = owner;
            owner.IsEnabled = false;
            window.Show();
        }
        catch
        {
            try { window.Show(); } catch { }
        }
        Interlocked.Increment(ref _active);
        return window;
    }

    private static void CloseOverlay(OmegaLoadingWindow window, Window owner)
    {
        try { window.Close(); } catch { }
        try { owner.IsEnabled = true; owner.Activate(); } catch { }
        Interlocked.Decrement(ref _active);
        try { GC.Collect(); } catch { }
    }

    public static async Task<bool> RunAsync(
        Window owner,
        string title,
        string[] steps,
        Func<IProgress<string>, CancellationToken, Task> work,
        double timeoutSec = 900,
        string? errorContext = null,
        bool reportErrors = true)
    {
        steps = steps.Length > 0 ? steps : new[] { title };
        var window = ShowOverlay(owner, title, steps);
        var started = DateTime.UtcNow;
        string realMessage = "Iniciando tarea...";
        int stepIndex = 0;
        DateTime lastRotation = started;
        bool closed = false;

        var stepTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        stepTimer.Tick += (_, _) =>
        {
            try
            {
                if (closed) return;
                int elapsed = (int)(DateTime.UtcNow - started).TotalSeconds;
                if (!string.IsNullOrWhiteSpace(realMessage) &&
                    realMessage != "Iniciando tarea..." && realMessage != "Iniciando tarefa...")
                {
                    window.MainMessage = "[" + elapsed + "s] " + realMessage;
                }
                else
                {
                    if ((DateTime.UtcNow - lastRotation).TotalSeconds >= 2.5)
                    {
                        lastRotation = DateTime.UtcNow;
                        stepIndex = (stepIndex + 1) % steps.Length;
                    }
                    window.MainMessage = steps[stepIndex] + "   (" + elapsed + "s)";
                }
            }
            catch { }
        };

        var watchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        watchdog.Tick += (_, _) =>
        {
            try
            {
                if (closed) { watchdog.Stop(); return; }
                if ((DateTime.UtcNow - started).TotalSeconds > timeoutSec + 30)
                {
                    watchdog.Stop();
                    Log.Write("[WARN] Watchdog: tarea excedio el limite; cerrando forzosamente.");
                    Close();
                }
            }
            catch { }
        };

        void Close()
        {
            if (closed) return;
            closed = true;
            stepTimer.Stop();
            watchdog.Stop();
            CloseOverlay(window, owner);
        }

        stepTimer.Start();
        watchdog.Start();

        var progress = new Progress<string>(message =>
        {
            if (!string.IsNullOrWhiteSpace(message)) realMessage = message.Trim();
        });

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSec + 30));
        bool ok = true;
        try
        {
            await work(progress, cts.Token);
        }
        catch (OperationCanceledException)
        {
            ok = false;
            Log.Write("[WARN] Tarea cancelada o fuera de tiempo: " + title);
        }
        catch (Exception ex)
        {
            ok = false;
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
            if (reportErrors) Ui.ShowTaskError(errorContext ?? title, ex);
        }
        finally
        {
            Close();
        }

        return ok;
    }

    /// <summary>Invoke-OmegaTask: accion sincrona que devuelve procesos a esperar.</summary>
    public static async Task<bool> RunProcessAsync(
        Window owner,
        string title,
        string[] steps,
        Func<IProgress<string>, CancellationToken, Task<Process?[]>> start,
        double timeoutSec = 900,
        string? errorContext = null)
    {
        steps = steps.Length > 0 ? steps : new[] { title };
        var window = ShowOverlay(owner, title, steps);
        var stepTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        int stepIndex = 0;
        stepTimer.Tick += (_, _) =>
        {
            try
            {
                stepIndex = (stepIndex + 1) % steps.Length;
                window.MainMessage = steps[stepIndex];
            }
            catch { }
        };
        stepTimer.Start();

        bool ok = true;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSec));
            var progress = new Progress<string>(_ => { });
            Process?[] processes = await start(progress, cts.Token);

            if (processes.Length == 0)
            {
                await Task.Delay(1500);
            }
            else
            {
                var deadline = DateTime.UtcNow.AddMinutes(15);
                foreach (var process in processes)
                {
                    if (process is null) continue;
                    try
                    {
                        using var registration = cts.Token.Register(() =>
                        {
                            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
                        });
                        var remaining = deadline - DateTime.UtcNow;
                        if (remaining <= TimeSpan.Zero) break;
                        using var timeout = new CancellationTokenSource(remaining);
                        await process.WaitForExitAsync(timeout.Token);
                    }
                    catch { }
                    finally
                    {
                        try { process.Dispose(); } catch { }
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            ok = false;
        }
        catch (Exception ex)
        {
            ok = false;
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
            Ui.ShowTaskError(errorContext ?? title, ex);
        }
        finally
        {
            stepTimer.Stop();
            CloseOverlay(window, owner);
        }

        return ok;
    }

    /// <summary>Invoke-OmegaAsync: trabajo silencioso con timeout y aviso opcional.</summary>
    public static async Task<bool> RunSilentAsync(
        Func<CancellationToken, Task> work,
        double timeoutSec = 300,
        string? errorContext = null,
        bool reportErrors = false)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSec + 30));
            await work(cts.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
            if (reportErrors) Ui.ShowTaskError(errorContext ?? Loc.Get("Err_BackgroundTask"), ex);
            return false;
        }
    }
}
