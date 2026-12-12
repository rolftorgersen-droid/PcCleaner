using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace PcCleaner;

/// <summary>
/// Färgar titelraden, titeltexten och fönsterkanten i temats färger, så att ramen längst upp
/// hänger ihop med resten av programmet. Gäller alla fönster, även dialogrutor.
/// Färgerna läses från temats resurser (nycklarna anges vid start).
/// Fungerar i Windows 11; i Windows 10 blir titelraden bara ljus eller mörk.
/// </summary>
public static class ThemedTitleBar
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_GAMMAL = 19; // äldre Windows 10
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_BORDER_COLOR = 34;                   // Windows 11
    private const int DWMWA_CAPTION_COLOR = 35;                  // Windows 11
    private const int DWMWA_TEXT_COLOR = 36;                     // Windows 11

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    private static bool _registrerad;
    private static bool _morkt;
    private static string _titelradNyckel = "";
    private static string _textNyckel = "";
    private static string _kantNyckel = "";

    /// <summary>
    /// Anropas en gång vid start. Alla fönster som öppnas därefter får titelraden i temats färger.
    /// </summary>
    /// <param name="titelradNyckel">Resursnyckel (Color eller SolidColorBrush) för titelradens bakgrund.</param>
    /// <param name="textNyckel">Resursnyckel för titeltexten.</param>
    /// <param name="kantNyckel">Resursnyckel för den tunna kanten runt fönstret.</param>
    /// <param name="morkt">true om temat är mörkt (ger mörka systemknappar i Windows 10).</param>
    public static void AnvandForAllaFonster(string titelradNyckel, string textNyckel, string kantNyckel, bool morkt)
    {
        _titelradNyckel = titelradNyckel;
        _textNyckel = textNyckel;
        _kantNyckel = kantNyckel;
        _morkt = morkt;
        if (_registrerad) return;
        _registrerad = true;
        System.Windows.EventManager.RegisterClassHandler(
            typeof(System.Windows.Window),
            System.Windows.FrameworkElement.LoadedEvent,
            new System.Windows.RoutedEventHandler((s, _) =>
            {
                if (s is System.Windows.Window w) Anvand(w);
            }));
    }

    /// <summary>Färgar titelraden på ett enskilt fönster (används automatiskt efter <see cref="AnvandForAllaFonster"/>).</summary>
    public static void Anvand(System.Windows.Window fonster)
    {
        try
        {
            var hwnd = new WindowInteropHelper(fonster).Handle;
            if (hwnd == IntPtr.Zero) return;

            int morkt = _morkt ? 1 : 0;
            if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref morkt, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_GAMMAL, ref morkt, sizeof(int));

            SattFarg(hwnd, DWMWA_CAPTION_COLOR, _titelradNyckel);
            SattFarg(hwnd, DWMWA_TEXT_COLOR, _textNyckel);
            SattFarg(hwnd, DWMWA_BORDER_COLOR, _kantNyckel);
        }
        catch
        {
            // Äldre Windows – standardtitelraden används, ingen fara.
        }
    }

    private static void SattFarg(IntPtr hwnd, int attribut, string nyckel)
    {
        if (HittaFarg(nyckel) is not System.Windows.Media.Color c) return;
        int colorref = c.R | (c.G << 8) | (c.B << 16); // COLORREF = 0x00BBGGRR
        DwmSetWindowAttribute(hwnd, attribut, ref colorref, sizeof(int));
    }

    private static System.Windows.Media.Color? HittaFarg(string nyckel)
    {
        if (string.IsNullOrEmpty(nyckel)) return null;
        return System.Windows.Application.Current?.TryFindResource(nyckel) switch
        {
            System.Windows.Media.Color c => c,
            System.Windows.Media.SolidColorBrush b => b.Color,
            _ => null,
        };
    }
}
