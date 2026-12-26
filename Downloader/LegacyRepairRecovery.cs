using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EftTrainerDownloader;

internal static class LegacyRepairRecovery
{
	private const string StateRelativePath =
		@"SPT_Runtime\user\sptSettings\trainer-repair-originals.json";
	private const string GlobalsRelativePath =
		@"SPT_Runtime\SPT_Data\database\globals.json";
	private const string ItemsRelativePath =
		@"SPT_Runtime\SPT_Data\database\templates\items.json";

	internal static bool TryRestore(string eftRoot, Action<string>? log)
	{
		var statePath = Path.Combine(eftRoot, StateRelativePath);
		if (!File.Exists(statePath))
			return false;

		var root = JsonNode.Parse(File.ReadAllText(statePath))?.AsObject()
			?? throw new InvalidDataException("旧版维修状态文件内容无效。");
		var armor = root["Armor"] as JsonObject;
		var firearms = root["Firearms"] as JsonObject;
		var globalsPath = Path.Combine(eftRoot, GlobalsRelativePath);
		var itemsPath = Path.Combine(eftRoot, ItemsRelativePath);
		var restoredFiles = 0;

		if (armor is { Count: > 0 })
		{
			if (!File.Exists(globalsPath))
				throw new FileNotFoundException("找不到需要恢复的 globals.json。", globalsPath);
			RestoreGlobals(globalsPath, armor);
			restoredFiles++;
		}

		if (firearms is { Count: > 0 })
		{
			if (!File.Exists(itemsPath))
				throw new FileNotFoundException("找不到需要恢复的 items.json。", itemsPath);
			RestoreFirearms(itemsPath, firearms);
			restoredFiles++;
		}

		File.Delete(statePath);
		log?.Invoke(
			$"已恢复 1.20.0 直接改写过的 {restoredFiles} 个数据库文件，并清理旧版状态文件。");
		return true;
	}

	private static void RestoreGlobals(string path, JsonObject armor)
	{
		var root = JsonNode.Parse(File.ReadAllText(path))?.AsObject()
			?? throw new InvalidDataException("globals.json 不是有效的 JSON 对象。");
		var materials = root["config"]?["ArmorMaterials"]?.AsObject()
			?? throw new InvalidDataException("globals.json 缺少 config.ArmorMaterials。");

		foreach (var pair in armor)
		{
			if (pair.Value is not JsonObject saved ||
				materials[pair.Key] is not JsonObject material)
			{
				continue;
			}

			RestoreNumber(material, "MinRepairDegradation", saved["Min"]);
			RestoreNumber(material, "MaxRepairDegradation", saved["Max"]);
		}

		WriteJsonAtomically(
			path,
			SerializeForSpt(root, appendTrailingNewline: false));
	}

	private static void RestoreFirearms(string path, JsonObject firearms)
	{
		var items = JsonNode.Parse(File.ReadAllText(path))?.AsObject()
			?? throw new InvalidDataException("items.json 不是有效的 JSON 对象。");

		foreach (var pair in firearms)
		{
			if (pair.Value is not JsonObject saved ||
				items[pair.Key]?["_props"] is not JsonObject properties)
			{
				continue;
			}

			RestoreNumber(
				properties,
				"MinRepairDegradation",
				saved["Min"]);
			RestoreNumber(
				properties,
				"MaxRepairDegradation",
				saved["Max"]);
		}

		WriteJsonAtomically(
			path,
			SerializeForSpt(items, appendTrailingNewline: true));
	}

	private static bool RestoreNumber(
		JsonObject target,
		string propertyName,
		JsonNode? saved)
	{
		if (saved is not JsonValue value || !value.TryGetValue<double>(out var number))
			return false;
		if (target[propertyName] is JsonValue currentValue &&
			currentValue.TryGetValue<double>(out var current) &&
			Math.Abs(current - number) < 0.0000001d)
		{
			return false;
		}

		target[propertyName] = JsonValue.Create(number);
		return true;
	}

	private static void WriteJsonAtomically(string path, string json)
	{
		var temporaryPath = path + ".trainer-recovery-tmp";
		try
		{
			File.WriteAllText(
				temporaryPath,
				json,
				new UTF8Encoding(false));
			File.Move(temporaryPath, path, overwrite: true);
		}
		catch
		{
			if (File.Exists(temporaryPath))
				File.Delete(temporaryPath);
			throw;
		}
	}

	private static string SerializeForSpt(JsonNode root, bool appendTrailingNewline)
	{
		var json = root.ToJsonString(new JsonSerializerOptions
		{
			WriteIndented = true,
			Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
		}).Replace("\r\n", "\n", StringComparison.Ordinal);
		return appendTrailingNewline ? json + "\n" : json;
	}
}
