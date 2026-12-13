using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using OmegaSolver.Beta;
using OmegaSolver.Core;

namespace OmegaSolver.UI;

public partial class BetaGateWindow : Window
{
    private readonly bool _expired;

    public BetaGateWindow(bool expired = false)
    {
        InitializeComponent();
        _expired = expired;
        try { LoadLogo(); } catch { }
        ApplyTexts();
        btnEnter.Click += OnEnter;
        txtKey.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) OnEnter(this, null!); };
        if (_expired) ShowExpired();
    }

    private void ApplyTexts()
    {
        Title = "OmegaSolver - " + LinuxLoc.L("Beta_Title");
        txtTitle.Text = LinuxLoc.L("Beta_Title");
        txtSub.Text = LinuxLoc.L("Beta_Sub");
        txtBadge.Text = BetaGate.Badge;
        txtKeyLabel.Text = LinuxLoc.L("Beta_KeyLabel");
        btnEnter.Content = LinuxLoc.L("Beta_Enter");
        if (!_expired && BetaGate.DaysLeft() is < 30 and >= 0)
        {
            txtStatus.Text = string.Format(LinuxLoc.L("Beta_DaysLeft"), BetaGate.DaysLeft());
        }
    }

    private void ShowExpired()
    {
        txtExpired.Text = LinuxLoc.L("Beta_Expired");
        txtExpired.IsVisible = true;
        txtKey.IsEnabled = false;
        btnEnter.IsEnabled = false;
    }

    private void LoadLogo()
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("OmegaSolver.Resources.omega-logo.b64");
        if (stream is null) return;
        using var reader = new System.IO.StreamReader(stream);
        var b64 = reader.ReadToEnd().Trim();
        var bytes = Convert.FromBase64String(b64);
        imgLogo.Source = Bitmap.DecodeToWidth(new MemoryStream(bytes), 96);
    }

    private void OnEnter(object? sender, RoutedEventArgs? e)
    {
        if (_expired) return;
        var key = txtKey.Text ?? string.Empty;
        string? hash = BetaGate.Validate(key);
        if (hash is null)
        {
            txtStatus.Text = LinuxLoc.L("Beta_WrongKey");
            OmegaLog.Write("[BETA] Intento de acceso con clave invalida.");
            return;
        }
        if (BetaGate.IsExpired())
        {
            ShowExpired();
            return;
        }
        BetaGate.SaveSession(hash);
        OmegaLog.Write("[BETA] Acceso concedido (sesion guardada).");
        var main = new MainWindow();
        ((Avalonia.Application.Current!.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)!).MainWindow = main;
        main.Show();
        Close();
    }
}
