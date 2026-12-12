# IndexSheet — индекс-картинка из набора изображений

C# / .NET 10, Avalonia (macOS, Windows, Linux), Magick.NET (png, jpeg, tiff, heic и др.).

- `IndexSheet.Core` — переиспользуемая библиотека: модель, раскладки, рендер, JSON, разбор аргументов.
- `IndexSheet.Gui` — окно и командная строка.

## Запуск
    dotnet run --project IndexSheet.Gui
    dotnet run --project IndexSheet.Gui -- ~/Pictures/test --cols 4
    dotnet run --project IndexSheet.Gui -- ~/Pictures/test --rows 2 --bg "#202020" --out index.jpg
    dotnet run --project IndexSheet.Gui -- --state state.json --copy

Дополнительно: подписи, рамки, заголовок, страницы, drag-and-drop, отмена и повтор.

F1 — справка (на MacBook: fn+F1).

## Проверка перед сдачей
Добавить папку; сменить сортировку и раскладку; масштаб; сохранить и открыть JSON; экспорт; вставить из буфера в «Просмотр».

## Командная строка 
# справка
dotnet run --project IndexSheet.Gui -- --help

# лист из 4 колонок без открытия окна
dotnet run --project IndexSheet.Gui -- ~/Pictures/test --cols 4 --captions --out index.png

# сохранить настройки и тут же сделать картинку
dotnet run --project IndexSheet.Gui -- ~/Pictures/test --rows 2 --save-state state.json --out rows.jpg

# повторить по сохранённому состоянию
dotnet run --project IndexSheet.Gui -- --state state.json --out again.png

# открыть окно с уже загруженными картинками
dotnet run --project IndexSheet.Gui -- ~/Pictures/test