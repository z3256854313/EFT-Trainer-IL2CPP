using System.Text.Json.Nodes;
using BepInEx.Logging;

namespace TrainerIL2CPP;

internal static class RepairSettingsBridge
{
	private const string SettingsRelativePath =
		@"SPT_Runtime\user\sptSettings\trainer-repair-config.json";

	internal static bool ApplyFromSettings(ManualLogSource logger)
	{
		try
		{
			var gameRoot = ResolveGameRoot()
				?? throw new DirectoryNotFoundException("无法定位 EscapeFromTarkov 安装目录。");
			return WriteSettings(
				gameRoot,
				TrainerPlugin.Settings.ArmorLosslessRepair.Value,
				TrainerPlugin.Settings.FirearmLosslessRepair.Value,
				logger);
		}
		catch (Exception exception)
		{
			logger.LogError("无损修复服务端配置写入失败：" + exception);
			return false;
		}
	}

	internal static bool WriteSettings(
		string gameRoot,
		bool armorEnabled,
		bool firearmEnabled,
		ManualLogSource logger)
	{
		var path = Path.Combine(gameRoot, SettingsRelativePath);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		var root = new JsonObject
		{
			["Armor"] = armorEnabled,
			["Firearms"] = firearmEnabled
		};
		WriteJsonAtomically(
			path,
			root.ToJsonString(new System.Text.Json.JsonSerializerOptions
			{
				WriteIndented = true
			}));
		logger.LogInfo(
			$"无损修复服务端开关已写入：Armor={armorEnabled}, Firearms={firearmEnabled}。请重启 SPT 服务端生效。");
		return true;
	}

	private static void WriteJsonAtomically(string path, string json)
	{
		var temporaryPath = path + ".trainer-tmp";
		try
		{
			File.WriteAllText(
				temporaryPath,
				json,
				new System.Text.UTF8Encoding(false));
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
}
