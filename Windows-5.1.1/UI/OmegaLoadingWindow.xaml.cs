using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OmegaSolver.Core;

namespace OmegaSolver.UI;

public partial class OmegaLoadingWindow : Window
{
    public OmegaLoadingWindow(string title, string firstStep, Palette? palette)
    {
        InitializeComponent();
        Palettes.Apply(Resources, palette);
        if (palette is not null)
        {
            try { Background = Palettes.ToBrush(palette["PanelBg"]); } catch { }
        }

        BitmapSource? logo = Logos.Loading;
        if (logo is not null) imgLoadingLogo.Source = logo;

        lblTitle.Text = title;
        lblMainMessage.Text = firstStep;
        lblSubMessage.Text = Loc.Get("Loading_SubMessage");
        lblDoNotClose.Text = Loc.Get("Loading_DoNotClose");
    }

    public string MainMessage
    {
        get => lblMainMessage.Text;
        set => lblMainMessage.Text = value;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.ApplyChrome(this);
    }
}
