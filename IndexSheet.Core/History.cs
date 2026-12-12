namespace IndexSheet.Core;

/// Отмена и повтор на основе снимков состояния.
public sealed class History
{
    readonly List<string> _states = [];
    int _index = -1;

    public void Record(string state) // запись нового состояния в историю, удаление всех состояний после текущего индекса и добавление нового состояния
    {
        if (_index >= 0 && _states[_index] == state) return;
        _states.RemoveRange(_index + 1, _states.Count - _index - 1);
        _states.Add(state);
        _index++;
    }
    public string? Undo() => _index > 0 ? _states[--_index] : null;
    public string? Redo() => _index < _states.Count - 1 ? _states[++_index] : null; // получение следующего состояния после отмены, если оно существует
}
