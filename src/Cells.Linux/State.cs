using System.Text.Json.Serialization;
using Cells.Core;

namespace Cells;

// What the Plasma widget reads. Everything the list shows is here, so the widget keeps no data of its own.
sealed record State(string Version, string Exe, string Report, string? LastPoll, int LowAlert, bool FullAlert, int PollSeconds, int Blocked, List<StateDevice> Devices);

sealed record StateDevice(string Key, string Name, string Detected, DeviceKind Kind, int Level, bool Charging, string? Detail,
    bool Online, long LastSeen, int Channel, bool OnCard, bool Hidden);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(State))]
[JsonSerializable(typeof(string[]))]
sealed partial class StateJson : JsonSerializerContext;
