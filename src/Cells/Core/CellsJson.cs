using System.Text.Json.Serialization;

namespace Cells.Core;

// Generated serializers: the Linux build is compiled ahead of time, where reflection isn't available.
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(List<Device>))]
[JsonSerializable(typeof(Settings))]
sealed partial class CellsJson : JsonSerializerContext;
