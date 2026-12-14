namespace IndexSheet.Core;
//превращает текст из терминала в готовый SheetProject
public sealed record CommandLine(SheetProject Project, string? Output, bool Copy, bool Help) // класс для хранения параметров командной строки, включая проект, путь к выходному файлу, флаг копирования в буфер обмена и флаг помощи
{
    public const string Usage = """
        IndexSheet [файлы/папки] [параметры]
          --state f.json     загрузить состояние
          --cols N | --rows N
          --cell 240x180     размер ячейки
          --size 1920x1080   размер результата (0 = авто)
          --margin N  --gap N  --bg "#RRGGBB"
          --sort manual|name|date|size
          --out f.png        экспорт без окна
          --copy             копировать в буфер без окна
          --save-state f.json
          --captions  --no-border
          --title "Текст"   --per-page N
          --help
        """;

    public static CommandLine Parse(string[] args) //класс для разбора параметров командной строки и создания объекта CommandLine с соответствующими свойствами
    {
        int at = Array.IndexOf(args, "--state");
        var p = at >= 0 && at + 1 < args.Length ? SheetProject.Load(args[at + 1]) : new SheetProject();
        var s = p.Settings;
        var paths = new List<string>();
        string? output = null, save = null;
        bool copy = false, help = false;
        for (int i = 0; i < args.Length; i++)
        {
            string Next() => ++i < args.Length ? args[i] : throw new ArgumentException($"Нет значения для {args[i - 1]}");
            (int, int) Pair()
            {
                var parts = Next().ToLowerInvariant().Split('x');
                if (parts.Length != 2) throw new ArgumentException("Размер задаётся как ШxВ");
                return (int.Parse(parts[0]), int.Parse(parts[1]));
            }
            switch (args[i])
            {
                case "--state": Next(); break;
                case "--cols": s.Mode = FlowMode.Columns; s.Count = int.Parse(Next()); break;
                case "--rows": s.Mode = FlowMode.Rows; s.Count = int.Parse(Next()); break;
                case "--cell": (s.CellWidth, s.CellHeight) = Pair(); break;
                case "--size": (s.OutputWidth, s.OutputHeight) = Pair(); break;
                case "--margin": s.Margin = int.Parse(Next()); break;
                case "--gap": s.Gap = int.Parse(Next()); break;
                case "--bg": s.Background = Next(); break;
                case "--sort": p.Sort = Enum.Parse<SortMode>(Next(), true); break;
                case "--out": output = Next(); break;
                case "--save-state": save = Next(); break;
                case "--copy": copy = true; break;
                case "--captions": s.Captions = true; break;
                case "--no-border": s.Borders = false; break;
                case "--title": s.Title = Next(); break;
                case "--per-page": s.PerPage = int.Parse(Next()); break;
                case "--help" or "-h": help = true; break;
                default:
                    if (args[i].StartsWith('-')) throw new ArgumentException($"Неизвестный параметр {args[i]}");
                    paths.Add(args[i]); break;
            }
        }
        p.AddPaths(paths);
        if (save != null) p.Save(save);
        return new(p, output, copy, help);
    }
}
