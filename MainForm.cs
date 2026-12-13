// SvgView - hlavní okno aplikace.
// Rychlé prohlížení SVG souborů s plným vzhledem (výplně i čáry),
// zoomem, posunem a přetažením souboru do okna. Bez webového prohlížeče.
using System.Text.RegularExpressions;
using Microsoft.Win32;
using SkiaSharp;
using Svg.Skia;

namespace SvgView;

public class MainForm : Form
{
    // --- Ovládací prvky ---
    private readonly Panel _panel;                    // posuvný panel kolem obrázku
    private readonly PictureBox _obraz;               // zobrazení vykresleného obrázku
    private readonly ToolStripButton _tlOtevrit;
    private readonly ToolStripButton _tlPrizpusobit;
    private readonly ToolStripButton _tlZoomOut;
    private readonly ToolStripButton _tlZoomIn;
    private readonly ToolStripButton _tlJednaKJedne;
    private readonly ToolStripButton _tlJenObrysy;
    private readonly ToolStripButton _tlVychozi;
    private readonly ToolStripLabel _popisStavu;

    // --- Stav prohlížeče ---
    private SKSvg? _svg;                    // načtený SVG dokument
    private SKPicture? _obrazek;            // vykreslitelný obrázek (SKPicture)
    private SKRect _okraje = SKRect.Empty;  // hraniční obdélník kresby
    private float _zoom = 1f;               // aktuální zvětšení (1 = 100 %)
    private string _cesta = "";             // cesta k otevřenému souboru
    private bool _jenObrysy = false;        // režim zobrazení pouze obrysů
    private bool _taham = false;            // probíhá táhnutí myší (posun)
    private Point _zacatekTahu;

    public MainForm(string? pocatecniSoubor)
    {
        Text = "SvgView";
        Width = 1000;
        Height = 700;
        MinimumSize = new Size(360, 240);

        // --- Horní lišta s nástroji ---
        var panelNastroju = new ToolStrip { Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden };
        _tlOtevrit = new ToolStripButton("Otevřít");
        _tlPrizpusobit = new ToolStripButton("Přizpůsobit");
        _tlZoomOut = new ToolStripButton("−");
        _tlZoomIn = new ToolStripButton("+");
        _tlJednaKJedne = new ToolStripButton("1:1");
        _tlJenObrysy = new ToolStripButton("Jen obrysy") { CheckOnClick = true };
        _tlVychozi = new ToolStripButton("Nastavit jako výchozí");
        _popisStavu = new ToolStripLabel("Přetáhni sem soubor .svg");

        panelNastroju.Items.AddRange(new ToolStripItem[]
        {
            _tlOtevrit, _tlPrizpusobit, new ToolStripSeparator(),
            _tlZoomOut, _tlZoomIn, _tlJednaKJedne, new ToolStripSeparator(),
            _tlJenObrysy, _tlVychozi, new ToolStripSeparator(), _popisStavu
        });

        // --- Posuvný panel s obrázkem ---
        _panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.Gainsboro };
        _obraz = new PictureBox { SizeMode = PictureBoxSizeMode.AutoSize, BackColor = Color.White };
        _panel.Controls.Add(_obraz);

        Controls.Add(_panel);
        Controls.Add(panelNastroju);

        // --- Události tlačítek ---
        _tlOtevrit.Click += (_, _) => ZobrazDialogOtevrit();
        _tlPrizpusobit.Click += (_, _) => PrizpusobitOknu();
        _tlZoomIn.Click += (_, _) => NastavZoom(_zoom * 1.25f);
        _tlZoomOut.Click += (_, _) => NastavZoom(_zoom / 1.25f);
        _tlJednaKJedne.Click += (_, _) => NastavZoom(1f);
        _tlJenObrysy.CheckedChanged += (_, _) => { _jenObrysy = _tlJenObrysy.Checked; ZnovuNacist(); };
        _tlVychozi.Click += (_, _) => ZaregistrujJakoVychozi();

        // --- Události zoomu, posunu a přetažení ---
        _panel.MouseWheel += PriKoleckuMysi;
        _obraz.MouseDown += PriStiskuMysi;
        _obraz.MouseMove += PriPohybuMysi;
        _obraz.MouseUp += (_, _) => UkonciTah();

        AllowDrop = true;
        DragEnter += PriPretazeniVstup;
        DragDrop += PriPretazeniSouboru;

        KeyPreview = true;
        KeyDown += PriKlavesnici;

        // --- Po zobrazení okna otevři soubor z argumentu příkazové řádky ---
        if (pocatecniSoubor != null)
        {
            Shown += (_, _) => OtevriSoubor(pocatecniSoubor);
        }
    }

    // Otevře SVG soubor ze zadané cesty.
    private void OtevriSoubor(string cesta)
    {
        if (!File.Exists(cesta))
        {
            MessageBox.Show("Soubor nebyl nalezen:\n" + cesta, "SvgView",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        _cesta = cesta;
        ZnovuNacist();
        Text = "SvgView - " + Path.GetFileName(cesta);
    }

    // Znovu načte aktuální soubor (i po přepnutí režimu „jen obrysy").
    private void ZnovuNacist()
    {
        try
        {
            _svg?.Dispose();
            _svg = new SKSvg();

            if (_jenObrysy)
            {
                // Režim „jen obrysy": načti upravený text SVG bez výplní
                string text = File.ReadAllText(_cesta);
                _svg.FromSvg(PrevedNaObrysy(text));
                _svg.RebuildFromModel();
            }
            else
            {
                _svg.Load(_cesta);
            }

            _obrazek = _svg.Picture;
            _okraje = _obrazek?.CullRect ?? SKRect.Empty;

            if (_obrazek == null)
            {
                MessageBox.Show("Soubor se nepodařilo načíst jako SVG.", "SvgView",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            PrizpusobitOknu();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Chyba při načítání SVG:\n" + ex.Message, "SvgView",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // Přizpůsobí zvětšení tak, aby se celý obrázek vešel do okna.
    private void PrizpusobitOknu()
    {
        if (_obrazek == null || _okraje.Width <= 0 || _okraje.Height <= 0) return;

        float sirka = Math.Max(10, _panel.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
        float vyska = Math.Max(10, _panel.ClientSize.Height - SystemInformation.HorizontalScrollBarHeight);

        float m = Math.Min(sirka / _okraje.Width, vyska / _okraje.Height);
        NastavZoom(m);
    }

    // Nastaví zvětšení a překreslí obrázek.
    private void NastavZoom(float zoom)
    {
        _zoom = Math.Clamp(zoom, 0.05f, 64f);
        Vykresli();
        _popisStavu.Text = $"{_zoom * 100:0.#} %";
    }

    // Vykreslí SVG do bitmapy s aktuálním zvětšením a zobrazí ji.
    private void Vykresli()
    {
        if (_obrazek == null) { _obraz.Image = null; return; }

        try
        {
            using var ms = new MemoryStream();
            _obrazek.ToImage(ms, SKColors.White, SKEncodedImageFormat.Png, 100, _zoom, _zoom,
                SKColorType.Bgra8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
            ms.Position = 0;

            var stare = _obraz.Image;
            _obraz.Image = new Bitmap(ms);
            stare?.Dispose();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Nepodařilo se vykreslit SVG:\n" + ex.Message, "SvgView",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // Zoom kolečkem myši.
    private void PriKoleckuMysi(object? sender, MouseEventArgs e)
    {
        if (_obrazek == null) return;
        float faktor = e.Delta > 0 ? 1.15f : 1f / 1.15f;
        NastavZoom(_zoom * faktor);
    }

    // Posun obrázku táhnutím levým tlačítkem myši.
    private void PriStiskuMysi(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _taham = true;
            _zacatekTahu = e.Location;
            Cursor = Cursors.SizeAll;
        }
    }

    private void PriPohybuMysi(object? sender, MouseEventArgs e)
    {
        if (!_taham) return;
        int dx = e.X - _zacatekTahu.X;
        int dy = e.Y - _zacatekTahu.Y;
        _panel.AutoScrollPosition = new Point(
            Math.Max(0, -_panel.AutoScrollPosition.X - dx),
            Math.Max(0, -_panel.AutoScrollPosition.Y - dy));
    }

    private void UkonciTah()
    {
        _taham = false;
        Cursor = Cursors.Default;
    }

    // Přetažení souboru do okna.
    private void PriPretazeniVstup(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
            e.Effect = DragDropEffects.Copy;
    }

    private void PriPretazeniSouboru(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] soubory && soubory.Length > 0)
            OtevriSoubor(soubory[0]);
    }

    // Klávesové zkratky.
    private void PriKlavesnici(object? sender, KeyEventArgs e)
    {
        if (!e.Control) return;
        switch (e.KeyCode)
        {
            case Keys.O: ZobrazDialogOtevrit(); e.Handled = true; break;
            case Keys.D0: PrizpusobitOknu(); e.Handled = true; break;
            case Keys.Add: NastavZoom(_zoom * 1.25f); e.Handled = true; break;
            case Keys.Subtract: NastavZoom(_zoom / 1.25f); e.Handled = true; break;
            case Keys.D1: NastavZoom(1f); e.Handled = true; break;
        }
    }

    // Dialog pro výběr souboru.
    private void ZobrazDialogOtevrit()
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "SVG obrázky (*.svg;*.svgz)|*.svg;*.svgz|Všechny soubory (*.*)|*.*",
            Title = "Otevřít SVG"
        };
        if (dialog.ShowDialog() == DialogResult.OK)
            OtevriSoubor(dialog.FileName);
    }

    // Zaregistruje aplikaci pro přípony .svg/.svgz a otevře nastavení výchozích aplikací.
    private void ZaregistrujJakoVychozi()
    {
        try
        {
            string exe = Application.ExecutablePath;
            const string progId = "SvgView.svg";

            using (var klic = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + progId))
            {
                klic.SetValue("", "SVG obrázek (SvgView)");
                using var ikona = klic.CreateSubKey("DefaultIcon");
                ikona.SetValue("", "\"" + exe + "\",0");
                using var prikaz = klic.CreateSubKey(@"shell\open\command");
                prikaz.SetValue("", "\"" + exe + "\" \"%1\"");
            }

            foreach (string pripona in new[] { ".svg", ".svgz" })
            {
                using var klic = Registry.CurrentUser.CreateSubKey(
                    @"Software\Classes\" + pripona + @"\OpenWithProgids");
                klic.SetValue(progId, "");
            }

            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:defaultapps")
            {
                UseShellExecute = true
            });

            MessageBox.Show(
                "SvgView je zaregistrovaný.\n\nV nastavení Výchozí aplikace vyber u přípony .svg položku SvgView.",
                "SvgView", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Registraci se nepodařilo dokončit:\n" + ex.Message, "SvgView",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // Heuristika pro režim „jen obrysy": nahradí výplně za žádné.
    private static string PrevedNaObrysy(string xml)
    {
        string vysledek = Regex.Replace(xml,
            @"fill\s*=\s*""(?!none\b)[^""]*""",
            "fill=\"none\"",
            RegexOptions.IgnoreCase);
        vysledek = Regex.Replace(vysledek,
            @"(fill\s*:\s*)[^;""']+",
            "$1none",
            RegexOptions.IgnoreCase);

        // Textovym elementum pridej obrys, aby po odstraneni vyplne zustaly viditelne
        vysledek = Regex.Replace(vysledek,
            @"<(text|tspan|textPath)\b(?![^>]*\bstroke\s*=)",
            "<$1 stroke=\"#000000\" stroke-width=\"0.5\"",
            RegexOptions.IgnoreCase);

        return vysledek;
    }
}
