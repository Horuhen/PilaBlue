using System.Text.Json.Serialization;
using PilaBlue.Core.Settings;

namespace PilaBlue.Core;

[JsonSourceGenerationOptions(WriteIndented = true, ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(State.DeviceState))]
internal sealed partial class CoreJsonContext : JsonSerializerContext
{
}
