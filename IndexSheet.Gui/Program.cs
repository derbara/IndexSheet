using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using IndexSheet.App;
using IndexSheet.Core;

try // основной метод программы, который обрабатывает параметры командной строки и запускает приложение или выполняет экспорт/копирование в буфер обмена
{
    var cli = CommandLine.Parse(args);
    if (cli.Help) { Console.WriteLine(CommandLine.Usage); return 0; }
    if (cli.Output != null || cli.Copy)
    {
        var renderer = new SheetRenderer();
        if (cli.Output != null) renderer.Export(cli.Project, cli.Output);
        if (cli.Copy) renderer.CopyToClipboard(cli.Project);
        Console.WriteLine("Готово");
        return 0;
    }
    return AppBuilder.Configure(() => new SheetApp(cli.Project)).UsePlatformDetect().StartWithClassicDesktopLifetime([]);
}
catch (Exception e) { Console.Error.WriteLine("Ошибка: " + e.Message); return 1; } // обработка исключений и вывод сообщения об ошибке в консоль

sealed class SheetApp(SheetProject project) : Application // класс приложения Avalonia, который инициализирует тему и создает главное окно с переданным проектом
{
    public override void Initialize() => Styles.Add(new FluentTheme());
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) desktop.MainWindow = new MainWindow(project);
        base.OnFrameworkInitializationCompleted();
    }
}
