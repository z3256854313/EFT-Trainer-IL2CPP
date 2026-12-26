using BepInEx.Logging;
using EFT;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace TrainerIL2CPP;

internal static class QuestObjectivePatch
{
	private const string LegacySkipButtonName = "EFT_Trainer_SkipObjective";
	private const string SkipButtonNamePrefix = "EFT_Trainer_SkipObjective_";
	private static Harmony? _harmony;
	private static readonly List<DefaultUIButton> SkipButtons = [];

	public static void Apply(ManualLogSource logger)
	{
		try
		{
			_harmony = new Harmony(TrainerPlugin.PluginGuid + ".quests");
			var target = AccessTools.Method(typeof(QuestObjectiveView), nameof(QuestObjectiveView.Show));
			var postfix = AccessTools.Method(typeof(QuestObjectivePatch), nameof(Postfix));
			if (target == null || postfix == null)
			{
				logger.LogError("Unable to resolve QuestObjectiveView.Show for quest skipping.");
				return;
			}

			_harmony.Patch(target, postfix: new HarmonyMethod(postfix));
			logger.LogInfo("Quest objective skip patch enabled.");
		}
		catch (Exception exception)
		{
			logger.LogError("Quest skip patch failed: " + exception);
		}
	}

	private static void Postfix(
		QuestController questController,
		Condition condition,
		Quest quest,
		QuestObjectiveView __instance)
	{
		var handoverButton = __instance._handoverButton;
		if (!TrainerPlugin.Settings.QuestSkipEnabled.Value || handoverButton == null)
			return;

		if (__instance.transform.parent == null)
			return;

		var buttonParent = handoverButton.transform.parent;
		var legacySkipButton = buttonParent.Find(LegacySkipButtonName);
		if (legacySkipButton != null)
			UnityEngine.Object.Destroy(legacySkipButton.gameObject);

		var buttonName = SkipButtonNamePrefix + condition.id;
		var existingSkipButton = buttonParent.Find(buttonName);
		if (quest.IsConditionDone(condition))
		{
			if (existingSkipButton != null)
				UnityEngine.Object.Destroy(existingSkipButton.gameObject);
			return;
		}

		var skipButton = existingSkipButton?.GetComponent<DefaultUIButton>();
		if (skipButton == null)
		{
			skipButton = UnityEngine.Object.Instantiate(
				handoverButton,
				buttonParent);
			skipButton.gameObject.name = buttonName;
			if (skipButton.gameObject.GetComponent<LayoutElement>() is { } layout)
				layout.minWidth = 100f;
		}

		skipButton.SetRawText("跳过", 22);
		skipButton.gameObject.SetActive(true);
		skipButton.OnClick.RemoveAllListeners();
		System.Action action = () => SkipObjective(questController, quest, condition, skipButton);
		skipButton.OnClick.AddListener(action);
		if (!SkipButtons.Contains(skipButton))
			SkipButtons.Add(skipButton);
		UpdateVisibility();
	}

	internal static void UpdateVisibility()
	{
		var show = TrainerPlugin.Settings.QuestSkipEnabled.Value &&
			(Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl));
		for (var index = SkipButtons.Count - 1; index >= 0; index--)
		{
			var button = SkipButtons[index];
			if (button == null)
			{
				SkipButtons.RemoveAt(index);
				continue;
			}

			if (button.gameObject.activeSelf != show)
				button.gameObject.SetActive(show);
		}
	}

	private static void SkipObjective(
		QuestController questController,
		Quest quest,
		Condition condition,
		DefaultUIButton button)
	{
		try
		{
			if (quest.ProgressCheckers.TryGetValue(condition, out var progressChecker))
				progressChecker.SetCurrentValueGetter(_ => condition.value);

			TrainerPlugin.Logger.LogInfo($"Skipping quest objective {condition.id} ({condition.value}).");
			questController.CompleteConditionGeneric(quest, condition);

			if (!quest.IsConditionDone(condition))
			{
				quest.CompletedConditions?.Add(condition);
				quest.CheckForStatusChange(
					quest.QuestStatus,
					true,
					false,
					questController.CanFailConditionals,
					true);
			}

			button.gameObject.SetActive(false);
			TrainerPlugin.Logger.LogInfo(
				$"Quest objective {condition.id} completion submitted; " +
				$"localDone={quest.IsConditionDone(condition)}.");
		}
		catch (Exception exception)
		{
			TrainerPlugin.Logger.LogError("Unable to skip quest objective: " + exception);
		}
	}
}
