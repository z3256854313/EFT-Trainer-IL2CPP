using SPTarkov.Server.Core.Models.Spt.Mod;

namespace EftTrainer.ServerRepair;

public sealed class RepairModMetadata : IModMetadata
{
	public string ModGuid { get; init; } = "com.local.efttrainer.serverrepair";
	public string Name { get; init; } = "EFT Trainer Repair Overrides";
	public string Author { get; init; } = "z3256854313";
	public List<string>? Contributors { get; init; }
	public SemanticVersioning.Version Version { get; init; } = new(1, 0, 0);
	public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");
	public bool HasPrepatcher { get; init; }
	public List<string>? Incompatibilities { get; init; }
	public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }
	public string? Url { get; init; } = "https://github.com/z3256854313/EFT-Trainer-IL2CPP";
	public string License { get; init; } = "MIT";
}
