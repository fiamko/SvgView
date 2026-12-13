// SvgView - vstupní bod aplikace (rychlý prohlížeč SVG)
namespace SvgView;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        // Inicializace Windows Forms (DPI, vizuální styly, písma)
        ApplicationConfiguration.Initialize();

        // První argument příkazové řádky = cesta k SVG souboru (volitelně)
        string? soubor = args.Length > 0 ? args[0] : null;

        Application.Run(new MainForm(soubor));
    }
}
