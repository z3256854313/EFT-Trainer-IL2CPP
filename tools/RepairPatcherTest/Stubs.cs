namespace BepInEx.Logging
{
	internal sealed class ManualLogSource
	{
		internal void LogInfo(string message) => Console.WriteLine("[Info] " + message);
		internal void LogWarning(string message) => Console.WriteLine("[Warning] " + message);
		internal void LogError(string message) => Console.Error.WriteLine("[Error] " + message);
	}
}

namespace TrainerIL2CPP
{
	internal static class TrainerPlugin
	{
		internal static TrainerSettings Settings { get; } = new();
	}

	internal sealed class TrainerSettings
	{
		internal Entry ArmorLosslessRepair { get; } = new();
		internal Entry FirearmLosslessRepair { get; } = new();
	}

	internal sealed class Entry
	{
		internal bool Value { get; set; }
	}
}
