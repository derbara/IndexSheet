using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using IndexSheet.Core;

namespace IndexSheet.App;

public sealed class MainWindow : Window // главное окно приложения, которое отображает список файлов, настройки листа, предпросмотр и панель инструментов с кнопками для управления проектом
{
    SheetProject _project;
    readonly SheetRenderer _renderer = new();
    readonly ListBox _list = new() { Height = 220 };
    readonly StackPanel _settings = new() { Spacing = 4 };
    readonly Image _image = new() { Stretch = Stretch.None };
    readonly LayoutTransformControl _zoom = new();
    readonly ScrollViewer _scroll = new() { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    readonly TextBlock _status = new() { Margin = new(8), TextWrapping = TextWrapping.Wrap };
    static readonly string ThemeFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "indexsheet-theme.txt");
    int _version, _page;
    readonly History _history = new();

    public MainWindow(SheetProject project) // конструктор главного окна, который инициализирует элементы управления, панель инструментов, обработчики событий и привязывает проект к окну
    {
        _project = project;
        Title = "Индекс-картинка"; Width = 1100; Height = 750;
        _zoom.Child = _image; _scroll.Content = _zoom;

        var bar = new WrapPanel { Margin = new(4) };
        void Button(string text, Action action)
        {
            var b = new Button { Content = text, Margin = new(2) };
            b.Click += (_, _) => Safe(action);
            bar.Children.Add(b);
        }
        Button("Файлы", AddFiles); Button("Папка", AddFolder); Button("Заменить всё", () => { _project.Files.Clear(); AddFiles(); _project.NotifyChanged(); });
        Button("Убрать", Remove); Button("▲", () => Move(-1)); Button("▼", () => Move(1));
        Button("Открыть JSON", LoadState); Button("Сохранить JSON", SaveState);
        Button("Экспорт", Export); Button("В буфер", Copy);
        Button("−", () => SetZoom(_project.Zoom / 1.25)); Button("+", () => SetZoom(_project.Zoom * 1.25));
        Button("100%", () => SetZoom(1)); Button("Вписать", Fit);
        Button("Тема", () => SetTheme(RequestedThemeVariant != ThemeVariant.Dark)); Button("Справка", Help);
        Button("↶", () => Restore(_history.Undo())); Button("↷", () => Restore(_history.Redo()));
        Button("◀ стр.", () => Turn(-1)); Button("стр. ▶", () => Turn(1));
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DropEvent, (_, e) => Safe(() => _project.AddPaths((e.Data.GetFiles() ?? []).Select(f => f.TryGetLocalPath()).OfType<string>())));

        var side = new ScrollViewer { Width = 270, Content = new StackPanel { Margin = new(8), Spacing = 8, Children = { _list, _settings } } };
        var root = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top); DockPanel.SetDock(_status, Dock.Bottom); DockPanel.SetDock(side, Dock.Left);
        root.Children.AddRange([bar, _status, side, _scroll]);
        Content = root;

        _list.KeyDown += (_, e) => { if (e.Key is Key.Delete or Key.Back) Safe(Remove); };
        KeyDown += OnKey;
        if (File.Exists(ThemeFile)) SetTheme(File.ReadAllText(ThemeFile) == "dark");
        Attach(project);
    }

    void Attach(SheetProject project) // привязка проекта к окну, установка обработчика события изменения проекта, запись состояния в историю и обновление интерфейса
    {
        _project = project;
        _project.Changed += (_, _) => { _history.Record(_project.ToJson()); Refresh(); };
        _history.Record(_project.ToJson());
        BuildSettings();
        SetZoom(project.Zoom);
        Refresh();
    }

    void BuildSettings() // построение интерфейса настроек листа на основе текущего состояния проекта, создание элементов управления для каждого параметра и привязка их к соответствующим свойствам проекта
    {
        _settings.Children.Clear();
        var s = _project.Settings;
        void Row(string label, Control control) { _settings.Children.Add(new TextBlock { Text = label }); _settings.Children.Add(control); }
        void Number(string label, int value, int min, int max, Action<int> set)
        {
            var n = new NumericUpDown { Minimum = min, Maximum = max, Value = value, FormatString = "0" };
            n.ValueChanged += (_, _) => { if (n.Value is { } v) { set((int)v); _project.NotifyChanged(); } };
            Row(label, n);
        }
        void Choice<T>(string label, T value, Action<T> set) where T : struct, Enum
        {
            var box = new ComboBox { ItemsSource = Enum.GetValues<T>(), SelectedItem = value, HorizontalAlignment = HorizontalAlignment.Stretch };
            box.SelectionChanged += (_, _) => { if (box.SelectedItem is T v) set(v); };
            Row(label, box);
        }
        Choice("Сортировка", _project.Sort, v => { _project.Sort = v; _project.ApplySort(); });
        Choice("Раскладка (колонки / ряды)", s.Mode, v => { s.Mode = v; _project.NotifyChanged(); });
        Number("Число колонок / рядов", s.Count, 1, 50, v => s.Count = v);
        Number("Ширина ячейки", s.CellWidth, 16, 2000, v => s.CellWidth = v);
        Number("Высота ячейки", s.CellHeight, 16, 2000, v => s.CellHeight = v);
        Number("Отступ от края", s.Margin, 0, 500, v => s.Margin = v);
        Number("Между картинками", s.Gap, 0, 500, v => s.Gap = v);
        Number("Ширина результата (0 = авто)", s.OutputWidth, 0, 10000, v => s.OutputWidth = v);
        Number("Высота результата (0 = авто)", s.OutputHeight, 0, 10000, v => s.OutputHeight = v);
        Number("На странице (0 = все)", s.PerPage, 0, 1000, v => s.PerPage = v);
        void Check(string label, bool value, Action<bool> set)
        {
            var box = new CheckBox { Content = label, IsChecked = value };
            box.IsCheckedChanged += (_, _) => { set(box.IsChecked == true); _project.NotifyChanged(); };
            _settings.Children.Add(box);
        }
        Check("Подписи с именами файлов", s.Captions, v => s.Captions = v);
        Check("Рамки ячеек", s.Borders, v => s.Borders = v);
        var title = new TextBox { Text = s.Title };
        title.LostFocus += (_, _) => { s.Title = title.Text ?? ""; _project.NotifyChanged(); };
        Row("Заголовок листа", title);
        var bg = new TextBox { Text = s.Background };
        bg.LostFocus += (_, _) => { s.Background = bg.Text ?? "#FFFFFF"; _project.NotifyChanged(); };
        Row("Фон (#RRGGBB)", bg);
    }

    async void Refresh() // обновление интерфейса, включая список файлов, предпросмотр и статус, с использованием версии для предотвращения конфликтов при асинхронных операциях и рендеринга изображения на основе текущего состояния проекта
    {
        int version = ++_version;
        _list.ItemsSource = _project.Files.Select(Path.GetFileName).ToList();
        if (_project.Files.Count == 0) { _image.Source = null; _status.Text = "Добавьте изображения (Cmd+O). F1 — справка"; return; }
        try
        {
            await Task.Delay(250);
            if (version != _version) return;
            var project = _project;
            int page = _page = Math.Clamp(_page, 0, project.PageCount - 1);
            var bytes = await Task.Run(() => { using var img = _renderer.Render(project, page); return img.ToByteArray(ImageMagick.MagickFormat.Png); });
            if (version != _version) return;
            var bitmap = new Bitmap(new MemoryStream(bytes));
            _image.Source = bitmap;
            _status.Text = $"Страница {page + 1} из {project.PageCount}; изображений: {project.Files.Count}; результат {bitmap.PixelSize.Width}×{bitmap.PixelSize.Height}";
        }
        catch (Exception e) { if (version == _version) _status.Text = "Ошибка: " + e.Message; }
    }

    void Safe(Action action) { try { action(); } catch (Exception e) { _status.Text = "Ошибка: " + e.Message; } } // безопасное выполнение действия с обработкой исключений и выводом сообщения об ошибке в статусную строку

    async void AddFiles() // открытие диалога выбора файлов и добавление выбранных файлов в проект, с использованием метода Safe для обработки исключений
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = true });
        Safe(() => _project.AddPaths(files.Select(f => f.TryGetLocalPath()).OfType<string>()));
    }
    async void AddFolder() // открытие диалога выбора папки и добавление всех файлов из выбранной папки в проект, с использованием метода Safe для обработки исключений
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions());
        Safe(() => _project.AddPaths(folders.Select(f => f.TryGetLocalPath()).OfType<string>()));
    }
    void Remove() // удаление выбранного файла из проекта и уведомление об изменении проекта, с использованием метода Safe для обработки исключений
    {
        int i = _list.SelectedIndex;
        if (i < 0) return;
        _project.Files.RemoveAt(i); _project.NotifyChanged();
    }
    void Move(int delta) // перемещение выбранного файла в списке на указанное количество позиций (delta может быть отрицательным для перемещения вверх), с использованием метода Safe для обработки исключений
    {
        int i = _list.SelectedIndex;
        if (!_project.Move(i, delta)) return;
        BuildSettings(); _list.SelectedIndex = i + delta;
    }
    async Task<string?> PickSave(string name) => // открытие диалога сохранения файла с предложенным именем и возврат выбранного пути, если пользователь подтвердил сохранение
        (await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { SuggestedFileName = name }))?.TryGetLocalPath();
    async void SaveState() { if (await PickSave("state.json") is { } path) Safe(() => _project.Save(path)); }
    async void LoadState()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions());
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path) Safe(() => Attach(SheetProject.Load(path)));
    }
    // формат определяется расширением: .png .jpg .tiff .webp
    async void Export()
    {
        if (await PickSave("index.png") is { } path) Safe(() => { _renderer.Export(_project, path); _status.Text = "Сохранено: " + path; });
    }
    void Copy() { _renderer.CopyToClipboard(_project, _page); _status.Text = "Скопировано в буфер"; }

    void Turn(int delta) { _page = Math.Clamp(_page + delta, 0, _project.PageCount - 1); Refresh(); } // переход на следующую или предыдущую страницу в проекте и обновление интерфейса
    void Restore(string? state) { if (state != null) Attach(SheetProject.FromJson(state)); } // восстановление состояния проекта из строки JSON и привязка его к окну, если состояние не равно null

    void SetZoom(double value) // установка масштаба предпросмотра с ограничением диапазона от 0.05 до 8 и применение трансформации масштаба к элементу _zoom
    {
        _project.Zoom = Math.Clamp(value, 0.05, 8);
        _zoom.LayoutTransform = new ScaleTransform(_project.Zoom, _project.Zoom);
    }
    void Fit() // автоматическая подгонка масштаба предпросмотра под размер окна с сохранением пропорций, если изображение загружено
    {
        if (_image.Source is { } src)
            SetZoom(Math.Min(_scroll.Bounds.Width / src.Size.Width, _scroll.Bounds.Height / src.Size.Height));
    }
    void SetTheme(bool dark) // установка темы приложения (темная или светлая) и сохранение выбранной темы в файл ThemeFile
    {
        RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        Safe(() => File.WriteAllText(ThemeFile, dark ? "dark" : "light"));
    }

    void OnKey(object? sender, KeyEventArgs e) // обработка нажатий клавиш для выполнения соответствующих действий, включая сочетания клавиш с Ctrl/Cmd и Shift, а также вызов справки при нажатии F1
    {
        if (e.Key == Key.F1) { Help(); return; }
        if ((e.KeyModifiers & (KeyModifiers.Meta | KeyModifiers.Control)) == 0) return;
        Action? action = e.Key switch
        {
            Key.Z => () => Restore(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? _history.Redo() : _history.Undo()),
            Key.PageUp => () => Turn(-1), Key.PageDown => () => Turn(1),
            Key.O => AddFiles, Key.D => AddFolder, Key.S => SaveState, Key.L => LoadState, Key.E => Export,
            Key.C when e.KeyModifiers.HasFlag(KeyModifiers.Shift) => Copy,
            Key.OemPlus or Key.Add => () => SetZoom(_project.Zoom * 1.25),
            Key.OemMinus or Key.Subtract => () => SetZoom(_project.Zoom / 1.25),
            Key.D0 => Fit,
            _ => null
        };
        if (action != null) { e.Handled = true; Safe(action); }
    }

    void Help() => new Window // окно справки, которое отображает текст с описанием сочетаний клавиш и параметров командной строки, с возможностью прокрутки и выбора текста
    {
        Title = "Справка", Width = 520, Height = 480,
        Content = new ScrollViewer { Content = new SelectableTextBlock { Margin = new(12), Text =
            "Cmd/Ctrl + O файлы, D папка, L открыть JSON, S сохранить JSON, E экспорт,\nZ отмена, Shift+Z повтор, PageUp/PageDown страницы,\nShift+C в буфер, + / − масштаб, 0 вписать\nDelete — убрать файл, F1 — справка\nПрокрутка — навигация по предпросмотру\n\n" + CommandLine.Usage } }
    }.Show(this);
}
