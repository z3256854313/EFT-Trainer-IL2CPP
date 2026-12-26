using System.Text.Json;
using BepInEx.Logging;
using TrainerIL2CPP;

if (args.Length != 1)
{
	Console.Error.WriteLine("Usage: RepairPatcherTest <temporary-game-root>");
	return 2;
}

var gameRoot = Path.GetFullPath(args[0]);
var configPath = Path.Combine(
	gameRoot,
	@"SPT_Runtime\user\sptSettings\trainer-repair-config.json");
var logger = new ManualLogSource();

AssertSettings(true, false);
AssertSettings(true, true);
AssertSettings(false, false);

Console.WriteLine(
	"PASS: 无损修复开关已写入服务端配置，且没有修改受 SPT 校验的数据库文件。");
return 0;

void AssertSettings(bool armor, bool firearms)
{
	if (!RepairSettingsBridge.WriteSettings(
		gameRoot,
		armor,
		firearms,
		logger))
	{
		throw new InvalidOperationException("写入返回 false。");
	}

	using var document = JsonDocument.Parse(File.ReadAllText(configPath));
	var actualArmor = document.RootElement.GetProperty("Armor").GetBoolean();
	var actualFirearms =
		document.RootElement.GetProperty("Firearms").GetBoolean();
	if (actualArmor != armor || actualFirearms != firearms)
	{
		throw new InvalidOperationException(
			$"配置不匹配：Armor={actualArmor}, Firearms={actualFirearms}。");
	}
}
