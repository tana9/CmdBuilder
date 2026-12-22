using System.IO;
using System.Text.Json;

using CmdBuilder.Application;

namespace CmdBuilder.Infrastructure;

public sealed class JsonSettingsStore(string file) : ISettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public UserSettings Load()
    {
        try
        {
            var settings = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(file)) ?? new();
            // 手で直されて null になっていても動くようにする
            return settings with { RecentFiles = settings.RecentFiles ?? [] };
        }
        catch (Exception ex) when (ex.IsFileError || ex is JsonException) { return new(); }
    }

    public void Save(UserSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, JsonSerializer.Serialize(settings, Options));
        }
        catch (Exception ex) when (ex.IsFileError) { }
    }
}
