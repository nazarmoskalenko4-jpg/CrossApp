using Core.Abstractions;

namespace Cli;

public class FileSink(string filePath) : INotificationSink
{
    private readonly string _filePath = Path.GetFullPath(filePath);

    public void Notify(string message)
    {
        var dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        File.AppendAllText(_filePath, $"[Sink-File] {message}{Environment.NewLine}");
    }
}
