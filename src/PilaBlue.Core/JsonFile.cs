using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace PilaBlue.Core;

/// <summary>Defensive JSON file access shared by the settings and state stores.</summary>
public static class JsonFile
{
    private static ReadOnlySpan<byte> Utf8Bom => [0xEF, 0xBB, 0xBF];

    /// <summary>
    /// Returns the deserialized value, or <c>null</c> when the file is missing, empty,
    /// larger than <paramref name="maxBytes"/>, unreadable or not valid JSON.
    /// </summary>
    public static T? TryRead<T>(string path, JsonTypeInfo<T> info, int maxBytes)
        where T : class
        => TryRead(path, info, maxBytes, out _);

    /// <summary>Like <see cref="TryRead{T}(string, JsonTypeInfo{T}, int)"/>; <paramref name="accessFailed"/> tells
    /// whether the file exists but could not be read (locked, denied), as opposed to missing or invalid.</summary>
    public static T? TryRead<T>(string path, JsonTypeInfo<T> info, int maxBytes, out bool accessFailed)
        where T : class
    {
        accessFailed = false;
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length == 0 || file.Length > maxBytes) return null;
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length > maxBytes) return null;
            ReadOnlySpan<byte> json = bytes;
            if (json.StartsWith(Utf8Bom)) json = json[3..]; // UTF-8 BOM (Windows PowerShell 5, some editors)
            return JsonSerializer.Deserialize(json, info);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            accessFailed = File.Exists(path);
            return null;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Writes to a temporary sibling file, then renames it over the target.</summary>
    public static void WriteAtomic<T>(string path, T value, JsonTypeInfo<T> info)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = path + ".tmp";
        File.WriteAllBytes(tmp, JsonSerializer.SerializeToUtf8Bytes(value, info));
        File.Move(tmp, path, overwrite: true);
    }
}
