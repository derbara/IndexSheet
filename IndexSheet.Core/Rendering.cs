using System.Diagnostics;
using ImageMagick;
using ImageMagick.Drawing;
namespace IndexSheet.Core;

public abstract class GridLayout(int count) // базовый класс для расчета сетки (количество колонок и рядов) и позиции ячейки в сетке
{
    protected int Count { get; } = Math.Max(1, count);
    public abstract (int Columns, int Rows) Grid(int items);
    public abstract (int Column, int Row) Cell(int index, int columns, int rows);
    public static GridLayout Create(SheetSettings s) => s.Mode == FlowMode.Rows ? new RowsLayout(s.Count) : new ColumnsLayout(s.Count);
}
/// N колонок, заполнение по горизонтали.
public sealed class ColumnsLayout(int n) : GridLayout(n)
{
    public override (int, int) Grid(int items) => (Count, (items + Count - 1) / Count);
    public override (int, int) Cell(int i, int columns, int rows) => (i % columns, i / columns);
}
/// J рядов, заполнение по вертикали.
public sealed class RowsLayout(int j) : GridLayout(j)
{
    public override (int, int) Grid(int items) => ((items + Count - 1) / Count, Count);
    public override (int, int) Cell(int i, int columns, int rows) => (i / rows, i % rows);
}

public interface ISheetRenderer { MagickImage Render(SheetProject project, int page = 0); } // интерфейс для рендеринга листа в изображение

public sealed class SheetRenderer : ISheetRenderer // класс для рендеринга листа в изображение с использованием настроек проекта и списка файлов
{
    public MagickImage Render(SheetProject p, int page = 0) // рендеринг листа в изображение с использованием настроек проекта и списка файлов
    {
        var s = p.Settings;
        var files = (s.PerPage > 0 ? p.Files.Skip(page * s.PerPage).Take(s.PerPage) : p.Files).ToArray();
        if (files.Length == 0) throw new InvalidOperationException("Список изображений пуст");
        int cw = Math.Max(16, s.CellWidth), ch = Math.Max(16, s.CellHeight), m = Math.Max(0, s.Margin), g = Math.Max(0, s.Gap);
        var layout = GridLayout.Create(s);
        var (cols, rows) = layout.Grid(files.Length);
        long width = 2L * m + (long)cols * cw + (long)(cols - 1) * g;
        int caption = s.Captions ? 22 : 0, header = s.Title.Length > 0 ? 40 : 0;
        long height = header + 2L * m + (long)rows * (ch + caption) + (long)(rows - 1) * g;
        if (width * height > 100_000_000) throw new InvalidOperationException("Картинка слишком большая: уменьшите ячейки");

        var background = new MagickColor(s.Background);
        var canvas = new MagickImage(background, (uint)width, (uint)height);
        var ink = background.R + background.G + background.B > 380 ? MagickColors.Black : MagickColors.White;
        if (header > 0) Text(canvas, s.Title, width / 2.0, m + 26, 24, ink);
        for (int i = 0; i < files.Length; i++)
        {
            using var image = new MagickImage(files[i]);
            image.AutoOrient();
            image.Thumbnail((uint)cw, (uint)ch);
            var (c, r) = layout.Cell(i, cols, rows);
            int x = m + c * (cw + g), y = header + m + r * (ch + caption + g);
            canvas.Composite(image, x + (cw - (int)image.Width) / 2, y + (ch - (int)image.Height) / 2, CompositeOperator.Over);
            if (s.Borders)
                new Drawables().StrokeColor(MagickColors.Gray).StrokeWidth(1).FillColor(MagickColors.Transparent)
                    .Rectangle(x, y, x + cw - 1, y + ch + caption - 1).Draw(canvas);
            if (s.Captions)
            {
                var name = Path.GetFileName(files[i]);
                int max = Math.Max(5, cw / 8);
                if (name.Length > max) name = name[..(max - 1)] + "…";
                Text(canvas, name, x + cw / 2.0, y + ch + 15, 13, ink);
            }
        }
        if (s.OutputWidth > 0 || s.OutputHeight > 0)
        {
            // вписываем с сохранением пропорций, остаток заливаем фоном
            uint w = (uint)Math.Max(0, s.OutputWidth), h = (uint)Math.Max(0, s.OutputHeight);
            canvas.Resize(w, h);
            canvas.Extent(w > 0 ? w : canvas.Width, h > 0 ? h : canvas.Height, Gravity.Center, background);
        }
        return canvas;
    }

    static readonly string? Font = new[] // список путей к шрифтам, используемым для рендеринга текста на изображении
    {
        "/System/Library/Fonts/Supplemental/Arial.ttf", @"C:\Windows\Fonts\arial.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
    }.FirstOrDefault(File.Exists);

    static void Text(MagickImage canvas, string text, double x, double y, double size, IMagickColor<byte> color) // рендеринг текста на изображении с использованием указанного шрифта, размера и цвета
    {
        var d = new Drawables().FontPointSize(size).FillColor(color)
            .TextEncoding(System.Text.Encoding.UTF8).TextAlignment(TextAlignment.Center);
        if (Font != null) d.Font(Font);
        d.Text(x, y, text).Draw(canvas);
    }

    /// Несколько страниц сохраняются как name-1.png, name-2.png и т.д.
    public void Export(SheetProject p, string path)
    {
        int pages = p.PageCount;
        for (int page = 0; page < pages; page++)
        {
            var target = pages == 1 ? path : Path.Combine(Path.GetDirectoryName(path) ?? "",
                $"{Path.GetFileNameWithoutExtension(path)}-{page + 1}{Path.GetExtension(path)}");
            using var image = Render(p, page);
            image.Quality = 92;
            image.Write(target);
        }
    }

    public void CopyToClipboard(SheetProject p, int page = 0) // копирование изображения листа в буфер обмена с использованием временного файла и системных команд для разных ОС
    {
        var temp = Path.Combine(Path.GetTempPath(), "indexsheet-clipboard.png");
        using (var image = Render(p, page)) image.Write(temp);
        if (OperatingSystem.IsMacOS())
            Run("osascript", "-e", $"set the clipboard to (read (POSIX file \"{temp}\") as «class PNGf»)");
        else if (OperatingSystem.IsWindows())
            Run("powershell", "-STA", "-NoProfile", "-Command",
                $"Add-Type -AssemblyName System.Windows.Forms,System.Drawing; [Windows.Forms.Clipboard]::SetImage([Drawing.Image]::FromFile('{temp.Replace("'", "''")}'))");
        else
            Run("xclip", "-selection", "clipboard", "-t", "image/png", "-i", temp);
    }

    static void Run(string program, params string[] args) // запуск системной команды с ожиданием завершения и проверкой кода возврата
    {
        using var process = Process.Start(new ProcessStartInfo(program, args))!;
        process.WaitForExit();
        if (process.ExitCode != 0) throw new InvalidOperationException("Не удалось скопировать в буфер");
    }
}
