using System.Text.Json;
using System.Text.Json.Nodes;
using BepInEx.Logging;

namespace TrainerIL2CPP;

internal static class RepairDatabasePatcher
{
	private const string GlobalsRelativePath = @"SPT_Runtime\SPT_Data\database\globals.json";
	private const string ItemsRelativePath = @"SPT_Runtime\SPT_Data\database\templates\items.json";
	private const string StateRelativePath = @"SPT_Runtime\user\sptSettings\trainer-repair-originals.json";

	private static readonly JsonSerializerOptions StateJsonOptions = new()
	{
		WriteIndented = true
	};

	internal static bool ApplyFromSettings(ManualLogSource logger, bool logWhenUnchanged = false)
	{
		try
		{
			var gameRoot = ResolveGameRoot()
				?? throw new DirectoryNotFoundException("无法定位 EscapeFromTarkov 安装目录。");
			return ApplyToGameRoot(
				gameRoot,
				TrainerPlugin.Settings.ArmorLosslessRepair.Value,
				TrainerPlugin.Settings.FirearmLosslessRepair.Value,
				logger,
				logWhenUnchanged);
		}
		catch (Exception exception)
		{
			logger.LogError("无损修复数据库更新失败：" + exception);
			return false;
		}
	}

	internal static bool ApplyToGameRoot(
		string gameRoot,
		bool armorEnabled,
		bool firearmEnabled,
		ManualLogSource logger,
		bool logWhenUnchanged = false)
	{
		var globalsPath = Path.Combine(gameRoot, GlobalsRelativePath);
		var itemsPath = Path.Combine(gameRoot, ItemsRelativePath);
		var statePath = Path.Combine(gameRoot, StateRelativePath);
		var state = LoadState(statePath);
		var changed = false;

		if (armorEnabled || state.Armor.Count > 0)
		{
			if (File.Exists(globalsPath))
				changed |= SyncArmor(globalsPath, state, armorEnabled, logger);
			else if (armorEnabled)
				throw new FileNotFoundException("未找到 globals.json。", globalsPath);
			else
				logger.LogWarning("未找到 globals.json，无法恢复护甲维修降级原始值。");
		}

		if (firearmEnabled || state.Firearms.Count > 0)
		{
			if (File.Exists(itemsPath))
				changed |= SyncFirearms(itemsPath, state, firearmEnabled, logger);
			else if (firearmEnabled)
				throw new FileNotFoundException("未找到 items.json。", itemsPath);
			else
				logger.LogWarning("未找到 items.json，无法恢复枪械维修降级原始值。");
		}

		SaveOrDeleteState(statePath, state);
		if (!changed && logWhenUnchanged)
			logger.LogInfo("无损修复数据库参数无需更改。");
		return true;
	}

	private static bool SyncArmor(
		string path,
		RepairOverrideState state,
		bool enabled,
		ManualLogSource logger)
	{
		var root = JsonNode.Parse(File.ReadAllText(path))?.AsObject()
			?? throw new InvalidDataException("globals.json 不是有效的 JSON 对象。");
		var materials = root["config"]?["ArmorMaterials"]?.AsObject()
			?? throw new InvalidDataException("globals.json 缺少 config.ArmorMaterials。");
		var changed = false;

		foreach (var pair in materials)
		{
			if (pair.Value is not JsonObject material)
				continue;

			if (enabled)
			{
				if (!state.Armor.ContainsKey(pair.Key))
				{
					state.Armor[pair.Key] = new RepairDegradationValues
					{
						Min = ReadNumber(material, "MinRepairDegradation"),
						Max = ReadNumber(material, "MaxRepairDegradation")
					};
				}

				changed |= SetNumber(material, "MinRepairDegradation", 0d);
				changed |= SetNumber(material, "MaxRepairDegradation", 0d);
			}
			else if (state.Armor.Remove(pair.Key, out var original))
			{
				changed |= RestoreNumber(material, "MinRepairDegradation", original.Min);
				changed |= RestoreNumber(material, "MaxRepairDegradation", original.Max);
			}
		}

		if (changed)
		{
			WriteJsonAtomically(path, root.ToJsonString());
			logger.LogInfo(
				enabled
					? "护甲无损修复已写入 globals.json：MinRepairDegradation 和 MaxRepairDegradation 已清零。请重启 SPT 服务端生效。"
					: "护甲无损修复已关闭：globals.json 的原始维修降级参数已恢复。请重启 SPT 服务端生效。");
		}

		return changed;
	}

	private static bool SyncFirearms(
		string path,
		RepairOverrideState state,
		bool enabled,
		ManualLogSource logger)
	{
		var items = JsonNode.Parse(File.ReadAllText(path))?.AsObject()
			?? throw new InvalidDataException("items.json 不是有效的 JSON 对象。");
		var changed = false;

		foreach (var pair in items)
		{
			if (pair.Value is not JsonObject template ||
				template["_props"] is not JsonObject props ||
				!props.ContainsKey("weapFireType"))
			{
				continue;
			}

			if (enabled)
			{
				if (!state.Firearms.ContainsKey(pair.Key))
				{
					state.Firearms[pair.Key] = new RepairDegradationValues
					{
						Min = ReadNumber(props, "MinRepairDegradation"),
						Max = ReadNumber(props, "MaxRepairDegradation")
					};
				}

				changed |= SetNumber(props, "MinRepairDegradation", 0d);
				changed |= SetNumber(props, "MaxRepairDegradation", 0d);
			}
			else if (state.Firearms.Remove(pair.Key, out var original))
			{
				changed |= RestoreNumber(props, "MinRepairDegradation", original.Min);
				changed |= RestoreNumber(props, "MaxRepairDegradation", original.Max);
			}
		}

		if (changed)
		{
			WriteJsonAtomically(path, items.ToJsonString());
			logger.LogInfo(
				enabled
					? $"枪械无损修复已写入 items.json：{state.Firearms.Count} 个枪械模板的 MinRepairDegradation 和 MaxRepairDegradation 已清零。请重启 SPT 服务端生效。"
					: "枪械无损修复已关闭：items.json 的原始枪械维修降级参数已恢复。请重启 SPT 服务端生效。");
		}

		return changed;
	}

	private static double? ReadNumber(JsonObject obj, string name)
	{
		return obj[name] is JsonValue value && value.TryGetValue<double>(out var number)
			? number
			: null;
	}

	private static bool SetNumber(JsonObject obj, string name, double value)
	{
		var current = ReadNumber(obj, name);
		if (current.HasValue && Math.Abs(current.Value - value) < 0.0000001d)
			return false;
		if (!current.HasValue && !obj.ContainsKey(name))
			return false;

		obj[name] = JsonValue.Create(value);
		return true;
	}

	private static bool RestoreNumber(JsonObject obj, string name, double? value)
	{
		if (!value.HasValue || !obj.ContainsKey(name))
			return false;

		var current = ReadNumber(obj, name);
		if (current.HasValue && Math.Abs(current.Value - value.Value) < 0.0000001d)
			return false;

		obj[name] = JsonValue.Create(value.Value);
		return true;
	}

	private static RepairOverrideState LoadState(string path)
	{
		if (!File.Exists(path))
			return new RepairOverrideState();

		var state = JsonSerializer.Deserialize<RepairOverrideState>(
					File.ReadAllText(path),
					StateJsonOptions)
				?? throw new InvalidDataException("维修降级原始值文件内容无效。");
		state.Armor = new Dictionary<string, RepairDegradationValues>(
			state.Armor,
			StringComparer.OrdinalIgnoreCase);
		state.Firearms = new Dictionary<string, RepairDegradationValues>(
			state.Firearms,
			StringComparer.OrdinalIgnoreCase);
		return state;
	}

	private static void SaveOrDeleteState(string path, RepairOverrideState state)
	{
		if (state.Armor.Count == 0 && state.Firearms.Count == 0)
		{
			if (File.Exists(path))
				File.Delete(path);
			return;
		}

		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		WriteJsonAtomically(path, JsonSerializer.Serialize(state, StateJsonOptions));
	}

	private static void WriteJsonAtomically(string path, string json)
	{
		var temporaryPath = path + ".trainer-tmp";
		try
		{
			File.WriteAllText(temporaryPath, json, new System.Text.UTF8Encoding(false));
			File.Move(temporaryPath, path, overwrite: true);
		}
		catch
		{
			if (File.Exists(temporaryPath))
				File.Delete(temporaryPath);
			throw;
		}
	}

	private static string? ResolveGameRoot()
	{
		var processPath = Environment.ProcessPath;
		if (!string.IsNullOrWhiteSpace(processPath))
		{
			var directory = Path.GetDirectoryName(processPath);
			if (!string.IsNullOrWhiteSpace(directory) &&
				File.Exists(Path.Combine(directory, "EscapeFromTarkov.exe")))
			{
				return directory;
			}
		}

		var current = new DirectoryInfo(AppContext.BaseDirectory);
		while (current != null)
		{
			if (File.Exists(Path.Combine(current.FullName, "EscapeFromTarkov.exe")))
				return current.FullName;
			current = current.Parent;
		}

		return null;
	}

	private sealed class RepairOverrideState
	{
		public Dictionary<string, RepairDegradationValues> Armor { get; set; } =
			new(StringComparer.OrdinalIgnoreCase);
		public Dictionary<string, RepairDegradationValues> Firearms { get; set; } =
			new(StringComparer.OrdinalIgnoreCase);
	}

	private sealed class RepairDegradationValues
	{
		public double? Min { get; set; }
		public double? Max { get; set; }
	}
}
