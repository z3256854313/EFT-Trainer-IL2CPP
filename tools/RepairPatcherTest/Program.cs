using System.Diagnostics;
using System.Text.Json.Nodes;
using BepInEx.Logging;
using TrainerIL2CPP;

if (args.Length != 2)
{
	Console.Error.WriteLine("Usage: RepairPatcherTest <source-eft-root> <temporary-root>");
	return 2;
}

var sourceRoot = Path.GetFullPath(args[0]);
var temporaryRoot = Path.GetFullPath(args[1]);
var sourceGlobals = Path.Combine(
	sourceRoot,
	@"SPT_Runtime\SPT_Data\database\globals.json");
var sourceItems = Path.Combine(
	sourceRoot,
	@"SPT_Runtime\SPT_Data\database\templates\items.json");
var targetGlobals = Path.Combine(
	temporaryRoot,
	@"SPT_Runtime\SPT_Data\database\globals.json");
var targetItems = Path.Combine(
	temporaryRoot,
	@"SPT_Runtime\SPT_Data\database\templates\items.json");
var statePath = Path.Combine(
	temporaryRoot,
	@"SPT_Runtime\user\sptSettings\trainer-repair-originals.json");

Directory.CreateDirectory(Path.GetDirectoryName(targetGlobals)!);
Directory.CreateDirectory(Path.GetDirectoryName(targetItems)!);
File.Copy(sourceGlobals, targetGlobals, overwrite: true);
File.Copy(sourceItems, targetItems, overwrite: true);

var originalGlobals = JsonNode.Parse(File.ReadAllText(targetGlobals))!;
var originalItems = JsonNode.Parse(File.ReadAllText(targetItems))!;
var logger = new ManualLogSource();

RunAndVerify(
	"护甲开启",
	() => RepairDatabasePatcher.ApplyToGameRoot(
		temporaryRoot,
		armorEnabled: true,
		firearmEnabled: false,
		logger,
		logWhenUnchanged: true));
AssertArmorValues(targetGlobals, expectedZero: true);
AssertJsonEqual(originalItems, targetItems, "仅开启护甲后 items.json");

RunAndVerify(
	"枪械开启",
	() => RepairDatabasePatcher.ApplyToGameRoot(
		temporaryRoot,
		armorEnabled: true,
		firearmEnabled: true,
		logger,
		logWhenUnchanged: true));
AssertArmorValues(targetGlobals, expectedZero: true);
AssertFirearmValues(targetItems, expectedZero: true);
AssertStateCounts(8, 197);

RunAndVerify(
	"仅关闭护甲",
	() => RepairDatabasePatcher.ApplyToGameRoot(
		temporaryRoot,
		armorEnabled: false,
		firearmEnabled: true,
		logger,
		logWhenUnchanged: true));
AssertJsonEqual(originalGlobals, targetGlobals, "护甲关闭后 globals.json");
AssertFirearmValues(targetItems, expectedZero: true);
AssertStateCounts(0, 197);

RunAndVerify(
	"全部关闭",
	() => RepairDatabasePatcher.ApplyToGameRoot(
		temporaryRoot,
		armorEnabled: false,
		firearmEnabled: false,
		logger,
		logWhenUnchanged: true));
AssertJsonEqual(originalGlobals, targetGlobals, "全部关闭后 globals.json");
AssertJsonEqual(originalItems, targetItems, "全部关闭后 items.json");
if (File.Exists(statePath))
	throw new InvalidOperationException("全部关闭后原始值状态文件仍存在。");

Console.WriteLine("PASS: 护甲 8 项、枪械 197 项已清零，并可逐项无损还原。");
return 0;

void RunAndVerify(string name, Func<bool> action)
{
	var stopwatch = Stopwatch.StartNew();
	var result = action();
	stopwatch.Stop();
	if (!result)
		throw new InvalidOperationException($"{name} 返回 false。");
	Console.WriteLine($"{name}: {stopwatch.ElapsedMilliseconds} ms");
}

void AssertArmorValues(string path, bool expectedZero)
{
	var root = JsonNode.Parse(File.ReadAllText(path))!;
	var materials = root["config"]!["ArmorMaterials"]!.AsObject();
	foreach (var pair in materials)
	{
		var material = pair.Value!.AsObject();
		AssertDegradationValue(path, material, pair.Key, "MinRepairDegradation", expectedZero);
		AssertDegradationValue(path, material, pair.Key, "MaxRepairDegradation", expectedZero);
	}
}

void AssertFirearmValues(string path, bool expectedZero)
{
	var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
	var checkedTemplates = 0;
	foreach (var pair in root)
	{
		var props = pair.Value?["_props"]?.AsObject();
		if (props == null || !props.ContainsKey("weapFireType"))
			continue;
		checkedTemplates++;
		AssertDegradationValue(path, props, pair.Key, "MinRepairDegradation", expectedZero);
		AssertDegradationValue(path, props, pair.Key, "MaxRepairDegradation", expectedZero);
	}

	if (checkedTemplates != 197)
		throw new InvalidOperationException($"预期 197 个枪械模板，实际 {checkedTemplates}。");
}

void AssertDegradationValue(
	string path,
	JsonObject obj,
	string templateId,
	string property,
	bool expectedZero)
{
	var value = obj[property]!.GetValue<double>();
	if (expectedZero && Math.Abs(value) > 0.0000001d)
		throw new InvalidOperationException(
			$"{path} 中 {templateId}.{property} 的值不符合预期：{value}。");
}

void AssertJsonEqual(JsonNode expected, string actualPath, string context)
{
	var actual = JsonNode.Parse(File.ReadAllText(actualPath))!;
	if (!JsonNode.DeepEquals(expected, actual))
		throw new InvalidOperationException($"{context} 与原文件语义不一致。");
}

void AssertStateCounts(int armorCount, int firearmCount)
{
	var state = JsonNode.Parse(File.ReadAllText(statePath))!;
	var actualArmor = state["Armor"]!.AsObject().Count;
	var actualFirearms = state["Firearms"]!.AsObject().Count;
	if (actualArmor != armorCount || actualFirearms != firearmCount)
		throw new InvalidOperationException(
			$"状态文件计数不符：Armor={actualArmor}, Firearms={actualFirearms}。");
}
