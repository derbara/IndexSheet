using System.Text.Json;
using System.Text.Json.Serialization;
namespace IndexSheet.Core;

public enum FlowMode { Columns, Rows } // режим заполнения сетки: по колонкам или по рядам
public enum SortMode { Manual, Name, Date, Size } // режим сортировки файлов: вручную, по имени, по дате или по размеру

public sealed class SheetSettings // класс для хранения настроек листа
{
    public FlowMode Mode { get; set; }
    public int Count { get; set; } = 4;
    public int CellWidth { get; set; } = 240;
    public int CellHeight { get; set; } = 180;
    public int Margin { get; set; } = 20;
    public int Gap { get; set; } = 10;
    public string Background { get; set; } = "#FFFFFF";
    public int OutputWidth { get; set; }   // 0 = авто
    public bool Captions { get; set; }
    public bool Borders { get; set; } = true;
    public string Title { get; set; } = "";
    public int PerPage { get; set; }   // 0 = всё на одном листе
    public int OutputHeight { get; set; }  // 0 = авто
}

public sealed class SheetProject // класс для хранения состояния проекта, включая настройки листа и список файлов
{
    static readonly string[] Extensions = [".png", ".jpg", ".jpeg", ".tif", ".tiff", ".heic", ".heif", ".bmp", ".gif", ".webp"];
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public SheetSettings Settings { get; set; } = new();
    public List<string> Files { get; set; } = [];
    public SortMode Sort { get; set; }
    public double Zoom { get; set; } = 1;
    public event EventHandler? Changed;
    public void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);

    public void AddPaths(IEnumerable<string> paths) // добавление файлов из указанных путей (файлов или папок)
    {
        foreach (var path in paths)
        {
            var found = Directory.Exists(path) ? Directory.EnumerateFiles(path).Order() : (IEnumerable<string>)[path];
            Files.AddRange(found.Where(f => File.Exists(f) && Extensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                                .Select(Path.GetFullPath));
        }
        ApplySort();
    }

    public void ApplySort() // сортировка файлов в соответствии с выбранным режимом сортировки
    {
        if (Sort != SortMode.Manual)
            Files = (Sort switch
            {
                SortMode.Date => Files.OrderBy(File.GetLastWriteTime),
                SortMode.Size => Files.OrderBy(f => new FileInfo(f).Exists ? new FileInfo(f).Length : 0),
                _ => Files.OrderBy(Path.GetFileName, StringComparer.CurrentCultureIgnoreCase)
            }).ToList();
        NotifyChanged();
    }

    public bool Move(int index, int delta) // перемещение файла в списке на указанное количество позиций (delta может быть отрицательным для перемещения вверх)
    {
        int target = index + delta;
        if (index < 0 || index >= Files.Count || target < 0 || target >= Files.Count) return false;
        (Files[index], Files[target]) = (Files[target], Files[index]);
        Sort = SortMode.Manual;
        NotifyChanged();
        return true;
    }
// логика для расчета количества страниц на основе количества файлов и настроек листа
    public int PageCount => Settings.PerPage > 0 ? Math.Max(1, (Files.Count + Settings.PerPage - 1) / Settings.PerPage) : 1;
    public string ToJson() => JsonSerializer.Serialize(this, Json);
    public static SheetProject FromJson(string json) => JsonSerializer.Deserialize<SheetProject>(json, Json) ?? throw new InvalidDataException("Пустое состояние");
    public void Save(string path) => File.WriteAllText(path, ToJson());
    public static SheetProject Load(string path) => FromJson(File.ReadAllText(path));
}
