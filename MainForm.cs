// SvgView - hlavní okno aplikace.
// Rychlé prohlížení SVG souborů s plným vzhledem (výplně i čáry),
// plynulým zoomem kolem kurzoru, posunem a přetažením souboru do okna.
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using SkiaSharp;
using Svg.Skia;

namespace SvgView;

public class MainForm : Form
{
    // --- Ovládací prvky ---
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
    private PointF _pan = PointF.Empty;     // posun kresby na obrazovce (pixely)
    private string _cesta = "";             // cesta k otevřenému souboru
    private bool _jenObrysy = false;        // režim zobrazení pouze obrysů
    private bool _taham = false;            // probíhá táhnutí myší (posun)
    private Point _zacatekTahu;

    public MainForm(string? pocatecniSoubor)
    {
        // Plynulejší překreslování (bez blikání)
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);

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

        // --- Zobrazovací plocha (bez AutoScroll, posun řídíme sami) ---
        _obraz = new PictureBox { Dock = DockStyle.Fill, BackColor = Color.White, SizeMode = PictureBoxSizeMode.Normal };

        Controls.Add(_obraz);
        Controls.Add(panelNastroju);

        // --- Události tlačítek ---
        _tlOtevrit.Click += (_, _) => ZobrazDialogOtevrit();
        _tlPrizpusobit.Click += (_, _) => PrizpusobitOknu();
        _tlZoomIn.Click += (_, _) => ZoomKolemStredu(1.25f);
        _tlZoomOut.Click += (_, _) => ZoomKolemStredu(1f / 1.25f);
        _tlJednaKJedne.Click += (_, _) => NastavZoom(1f);
        _tlJenObrysy.CheckedChanged += (_, _) => { _jenObrysy = _tlJenObrysy.Checked; NactiSvg(false); };
        _tlVychozi.Click += (_, _) => ZaregistrujJakoVychozi();

        // --- Události zoomu, posunu a přetažení ---
        _obraz.MouseWheel += PriKoleckuMysi;
        _obraz.MouseDown += PriStiskuMysi;
        _obraz.MouseMove += PriPohybuMysi;
        _obraz.MouseUp += (_, _) => UkonciTah();
        Resize += (_, _) => Vykresli();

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
        NactiSvg(true);
        Text = "SvgView - " + Path.GetFileName(cesta);
    }

    // Načte SVG ze souboru. prizpusobit=true -> přizpůsobit oknu; false -> zachovat aktuální zoom.
    private void NactiSvg(bool prizpusobit)
    {
        try
        {
            _svg?.Dispose();
            _svg = new SKSvg();
            _svg.Wireframe = _jenObrysy;   // nativní režim obrysů (včetně textu)
            _svg.Load(_cesta);

            _obrazek = _svg.Picture;
            _okraje = _obrazek?.CullRect ?? SKRect.Empty;

            if (_obrazek == null)
            {
                MessageBox.Show("Soubor se nepodařilo načíst jako SVG.", "SvgView",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (prizpusobit) PrizpusobitOknu();
            else Vykresli();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Chyba při načítání SVG:\n" + ex.Message, "SvgView",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // Přizpůsobí zvětšení tak, aby se celý obrázek vešel do okna (vycentrovaný).
    private void PrizpusobitOknu()
    {
        if (_obrazek == null || _okraje.Width <= 0 || _okraje.Height <= 0) return;

        float w = _obraz.ClientSize.Width;
        float h = _obraz.ClientSize.Height;
        _zoom = Math.Min(w / _okraje.Width, h / _okraje.Height);

        _pan = new PointF(
            (w - _okraje.Width * _zoom) / 2f,
            (h - _okraje.Height * _zoom) / 2f);

        Vykresli();
        _popisStavu.Text = $"{_zoom * 100:0.#} %";
    }

    // Nastaví zvětšení (bez posouvání) a překreslí.
    private void NastavZoom(float zoom)
    {
        _zoom = Math.Clamp(zoom, 0.05f, 64f);
        Vykresli();
        _popisStavu.Text = $"{_zoom * 100:0.#} %";
    }

    // Zvětší/zmenší kolem středu okna.
    private void ZoomKolemStredu(float faktor)
    {
        var stred = new Point(_obraz.ClientSize.Width / 2, _obraz.ClientSize.Height / 2);
        NastavZoomKolemBodu(_zoom * faktor, stred);
    }

    // Nastaví nové zvětšení tak, aby bod kresby pod zadaným bodem okna zůstal na místě.
    private void NastavZoomKolemBodu(float novyZoom, Point bodOkna)
    {
        if (_obrazek == null) return;

        float staryZoom = _zoom;

        // Obrazové souřadnice bodu pod kurzorem (v souřadnicích SVG kresby)
        float obrazX = (bodOkna.X - _pan.X) / staryZoom + _okraje.Left;
        float obrazY = (bodOkna.Y - _pan.Y) / staryZoom + _okraje.Top;

        _zoom = Math.Clamp(novyZoom, 0.05f, 64f);

        // Posun tak, aby obrazový bod zůstal pod kurzorem
        _pan = new PointF(
            bodOkna.X - (obrazX - _okraje.Left) * _zoom,
            bodOkna.Y - (obrazY - _okraje.Top) * _zoom);

        Vykresli();
        _popisStavu.Text = $"{_zoom * 100:0.#} %";
    }

    // Vykreslí SVG do bitmapy velikosti okna s aktuálním zvětšením a posunem.
    private void Vykresli()
    {
        if (_svg == null || _obrazek == null) { _obraz.Image = null; return; }

        int w = _obraz.ClientSize.Width;
        int h = _obraz.ClientSize.Height;
        if (w <= 0 || h <= 0) return;

        try
        {
            var info = new SKImageInfo(w, h);
            using var skBitmap = new SKBitmap(info);
            using var canvas = new SKCanvas(skBitmap);
            canvas.Clear(SKColors.White);
            canvas.Translate(_pan.X, _pan.Y);
            canvas.Scale(_zoom, _zoom);
            canvas.Translate(-_okraje.Left, -_okraje.Top);
            _svg.Draw(canvas);   // Draw respektuje nastavený režim Wireframe

            var stare = _obraz.Image;
            _obraz.Image = SkBitmapNaBitmap(skBitmap);
            stare?.Dispose();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Nepodařilo se vykreslit SVG:\n" + ex.Message, "SvgView",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // Rychlá konverze SKBitmap -> System.Drawing.Bitmap (bez PNG kódování).
    private static Bitmap SkBitmapNaBitmap(SKBitmap sk)
    {
        var bmp = new Bitmap(sk.Width, sk.Height, PixelFormat.Format32bppPArgb);
        var data = bmp.LockBits(new Rectangle(0, 0, sk.Width, sk.Height),
            ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try
        {
            using var pix = sk.PeekPixels();
            int velikost = sk.Width * sk.Height * 4;
            var buffer = new byte[velikost];
            Marshal.Copy(pix.GetPixels(), buffer, 0, velikost);
            Marshal.Copy(buffer, 0, data.Scan0, velikost);
        }
        finally
        {
            bmp.UnlockBits(data);
        }
        return bmp;
    }

    // Zoom kolečkem myši (kolem kurzoru).
    private void PriKoleckuMysi(object? sender, MouseEventArgs e)
    {
        if (_obrazek == null) return;
        float faktor = e.Delta > 0 ? 1.15f : 1f / 1.15f;
        var bod = _obraz.PointToClient(Cursor.Position);
        NastavZoomKolemBodu(_zoom * faktor, bod);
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
        _pan.X += e.X - _zacatekTahu.X;
        _pan.Y += e.Y - _zacatekTahu.Y;
        _zacatekTahu = e.Location;
        Vykresli();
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
            case Keys.Add: ZoomKolemStredu(1.25f); e.Handled = true; break;
            case Keys.Subtract: ZoomKolemStredu(1f / 1.25f); e.Handled = true; break;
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
}
