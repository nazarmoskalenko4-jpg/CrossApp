using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;

namespace Core.Storage;

public sealed class FileOrderStore(string path) : IOrderStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Dictionary<string, Order> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _path = Path.GetFullPath(path);
    private bool _loaded;
    private readonly object _sync = new();

    private void EnsureLoaded()
    {
        if (_loaded) return;

        if (!File.Exists(_path))
        {
            _loaded = true;
            return;
        }

        List<OrderDto> dtos;
        try
        {
            var json = File.ReadAllText(_path);
            dtos = JsonSerializer.Deserialize<List<OrderDto>>(json, Options) ?? [];
        }
        catch (JsonException ex)
        {
            throw new DomainException($"Пошкоджений JSON у файлі '{_path}': {ex.Message}", ex);
        }

        _cache.Clear();
        for (var i = 0; i < dtos.Count; i++)
        {
            try
            {
                var order = Order.FromDto(dtos[i]);
                _cache[order.Id] = order;
            }
            catch (ArgumentException ex)
            {
                throw new DomainException($"Невалідний запис #{i + 1} у '{_path}': {ex.Message}", ex);
            }
            catch (DomainException ex)
            {
                throw new DomainException($"Невалідний запис #{i + 1} у '{_path}': {ex.Message}", ex);
            }
        }

        _loaded = true;
    }

    private void Flush()
    {
        var dtos = _cache.Values.Select(o => o.ToDto()).ToList();
        var dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(dtos, Options));
        File.Move(tmp, _path, overwrite: true);
    }

    public IReadOnlyList<Order> List()
    {
        lock (_sync)
        {
            EnsureLoaded();
            return _cache.Values.ToList();
        }
    }

    public Order? GetById(string id)
    {
        lock (_sync)
        {
            EnsureLoaded();
            return _cache.GetValueOrDefault(id);
        }
    }

    public void Add(Order item)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_sync)
        {
            EnsureLoaded();
            if (_cache.ContainsKey(item.Id))
                throw new InvalidOperationException($"Запис з id={item.Id} уже існує.");
            _cache.Add(item.Id, item);
            Flush();
        }
    }

    public void Update(Order item)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_sync)
        {
            EnsureLoaded();
            _cache[item.Id] = item;
            Flush();
        }
    }

    public bool Remove(string id)
    {
        lock (_sync)
        {
            EnsureLoaded();
            if (!_cache.Remove(id)) return false;
            Flush();
            return true;
        }
    }
}
