using System.Text.Json;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace EftTrainer.ServerRepair;

[Injectable(InjectionType.Singleton, int.MaxValue, TypePriority = int.MaxValue)]
public sealed class RepairOnLoad(
	ISptLogger<RepairOnLoad> logger,
	GlobalTable globals,
	TemplateTable templates) : IOnLoad
{
	private const string SettingsPath =
		"./user/sptSettings/trainer-repair-config.json";

	public Task OnLoadAsync(CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		try
		{
			if (!File.Exists(SettingsPath))
			{
				logger.Info("[EFT Trainer Repair] 未找到开关配置，本次不修改维修降级参数。");
				return Task.CompletedTask;
			}

			using var document = JsonDocument.Parse(
				File.ReadAllText(SettingsPath));
			var armorEnabled = ReadBoolean(document.RootElement, "Armor");
			var firearmsEnabled = ReadBoolean(document.RootElement, "Firearms");

			if (armorEnabled)
				ApplyArmorOverrides();
			if (firearmsEnabled)
				ApplyFirearmOverrides();

			logger.Info(
				$"[EFT Trainer Repair] 内存覆盖完成：Armor={armorEnabled}, Firearms={firearmsEnabled}。");
		}
		catch (Exception exception)
		{
			logger.Error(
				"[EFT Trainer Repair] 应用内存覆盖失败：" + exception);
		}

		return Task.CompletedTask;
	}

	private void ApplyArmorOverrides()
	{
		var count = 0;
		foreach (var material in globals.Configuration.ArmorMaterials.Values)
		{
			material.MinRepairDegradation = 0d;
			material.MaxRepairDegradation = 0d;
			count++;
		}

		logger.Info(
			$"[EFT Trainer Repair] 已将 {count} 种护甲材质的商人维修降级清零（仅内存）。");
	}

	private void ApplyFirearmOverrides()
	{
		var count = 0;
		foreach (var item in templates.Items.Values)
		{
			var properties = item.Properties;
			if (properties?.WeapFireType == null)
				continue;

			properties.MinRepairDegradation = 0d;
			properties.MaxRepairDegradation = 0d;
			count++;
		}

		logger.Info(
			$"[EFT Trainer Repair] 已将 {count} 个枪械模板的商人维修降级清零（仅内存）。");
	}

	private static bool ReadBoolean(JsonElement root, string propertyName)
	{
		return root.TryGetProperty(propertyName, out var value) &&
			value.ValueKind == JsonValueKind.True;
	}
}
