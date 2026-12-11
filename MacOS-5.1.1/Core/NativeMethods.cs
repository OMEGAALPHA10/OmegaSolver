using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace OmegaSolver.Core;

internal static class NativeMethods
{
    [DllImport("dnsapi.dll", EntryPoint = "DnsFlushResolverCache")]
    private static extern uint DnsFlushResolverCache();

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? rootPath, uint flags);

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int processId);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetStdHandle(int nStdHandle);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

    // El .exe es WinExe: sin consola propia. Al lanzarlo desde cmd/PowerShell
    // se engancha a la consola del padre para que --version/--selftest se lean.
    // Si no hay consola pero stdout está redirigido a archivo/tubería, se
    // reengancha Console.Out a ese handle para que el CLI no pierda la salida.
    public static void AttachParentConsole()
    {
        try { if (AttachConsole(-1)) return; } catch { }
        try
        {
            IntPtr handle = GetStdHandle(-11);
            if (handle == IntPtr.Zero || handle == new IntPtr(-1)) return;
            var stream = new FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle(handle, ownsHandle: false),
                FileAccess.Write, bufferSize: 1024);
            Console.SetOut(new StreamWriter(stream, new System.Text.UTF8Encoding(false)) { AutoFlush = true });
        }
        catch { }
    }

    public static bool FlushDns()
    {
        try { return DnsFlushResolverCache() != 0; }
        catch { return false; }
    }

    public static bool EmptyRecycleBin()
    {
        const uint NoConfirmation = 0x1;
        const uint NoProgressUi = 0x2;
        const uint NoSound = 0x4;
        try { return SHEmptyRecycleBin(IntPtr.Zero, null, NoConfirmation | NoProgressUi | NoSound) == 0; }
        catch { return false; }
    }

    // Equivalente a Set-OmegaWindowChrome: borde oscuro (33) y Mica (34 = -2).
    public static void ApplyChrome(Window window)
    {
        try
        {
            IntPtr handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;
            int dark = 1;
            DwmSetWindowAttribute(handle, 33, ref dark, sizeof(int));
            int backdrop = -2;
            DwmSetWindowAttribute(handle, 34, ref backdrop, sizeof(int));
        }
        catch { }
    }

    public static void SetTaskbarIdentity(string appId = "OMEGA_ALPHA.OmegaSolver")
    {
        try { SetCurrentProcessExplicitAppUserModelID(appId); } catch { }
    }
}
