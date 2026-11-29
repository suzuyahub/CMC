using System.Text.Json;

namespace CMC;

/// <summary>
/// 取得済み(一度出現した)GIF の記録。%APPDATA%\CMC\collection.json に保存。
/// </summary>
internal sealed class CollectionStore
{
    private sealed class Data
    {
        public List<int> Seen { get; set; } = new();
    }

    private readonly string _path;
    private readonly HashSet<int> _seen = new();

    /// <summary>新しい GIF が図鑑に追加されたとき。</summary>
    public event Action? Changed;

    public CollectionStore()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            AppConfig.AppName);
        _path = Path.Combine(dir, "collection.json");
        Load();
    }

    public bool IsSeen(int id) => _seen.Contains(id);

    /// <summary>新規に取得した場合 true。</summary>
    public bool MarkSeen(int id)
    {
        if (!_seen.Add(id))
        {
            return false;
        }

        Save();
        Changed?.Invoke();
        return true;
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return;
            }

            var data = JsonSerializer.Deserialize<Data>(File.ReadAllText(_path));
            if (data != null)
            {
                foreach (var id in data.Seen)
                {
                    _seen.Add(id);
                }
            }
        }
        catch
        {
            // 壊れていたら空から始める
        }
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var data = new Data { Seen = _seen.OrderBy(i => i).ToList() };
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(data));
            File.Move(tmp, _path, true);
        }
        catch
        {
            // 保存失敗は致命的ではない
        }
    }
}
