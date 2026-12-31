using BepInEx.Logging;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;

namespace TrainerIL2CPP;

internal static class GetItemContextMenuPatch
{
	private static string _lastDecisionSignature = string.Empty;

	public static void Apply(ManualLogSource logger)
	{
		try
		{
			var harmony = new Harmony("com.local.efttrainer.il2cpp.getitemcontextmenu");
			harmony.PatchAll(typeof(GetItemContextMenuPatch));
			logger.LogInfo(
				"Get Item native menu patches: " +
				string.Join(
					", ",
					harmony.GetPatchedMethods().Select(method => method.FullDescription())));
		}
		catch (Exception exception)
		{
			logger.LogError("Get Item context-menu patch failed: " + exception);
		}
	}

	[HarmonyPatch(
		typeof(ItemUiContext),
		nameof(ItemUiContext.GetItemContextInteractions))]
	[HarmonyPostfix]
	private static void GetItemContextInteractionsPostfix(
		ItemUiContext __instance,
		ItemContext itemContext,
		ContextInteractions<EItemInfoButton> __result)
	{
		var item = itemContext?.Item;
		if (item == null || itemContext == null || __instance == null || __result == null)
		{
			return;
		}

		if (!TrainerPlugin.Settings.GetItemMenuEnabled.Value)
		{
			LogDecisionOnce("disabled", "Get Item interaction skipped: feature is disabled.");
			return;
		}

		if (item.QuestItem || item.Template?.QuestItem == true)
		{
			LogDecisionOnce(
				"quest:" + item.Id,
				$"Get Item interaction skipped for quest/story item {item.Id} ({item.TemplateId}).");
			return;
		}

		if (!TrainerBehaviour.IsGetItemAvailable(item))
		{
			var world = Singleton<GameWorld>.Instance;
			LogDecisionOnce(
				"world:" + (world?.GetType().FullName ?? "null"),
				$"Get Item interaction skipped in world {world?.GetType().FullName ?? "null"}.");
			return;
		}

		if (__result._dynamicInteractions == null)
		{
			__result._dynamicInteractions =
				new Il2CppSystem.Collections.Generic.Dictionary<
					string,
					DynamicContextInteraction>();
		}

		var interactionId = "trainer_get_item_" + item.Id;
		__result._dynamicInteractions[interactionId] =
			new DynamicContextInteraction(
				interactionId,
				"Get Item",
				(Il2CppSystem.Action)(() =>
					TrainerBehaviour.Instance?.HandleDynamicGetItemClicked(
						__instance,
						item)),
				null,
				null,
				null!);

		TrainerBehaviour.Instance?.RegisterDynamicGetItemMenu(__instance, item);
		var worldType = Singleton<GameWorld>.Instance?.GetType().Name ?? "null";
		LogDecisionOnce(
			"injected:" + item.Id + ":" + worldType,
			$"Get Item interaction injected for {item.Id} ({item.TemplateId}) in world={worldType}.");
	}

	private static void LogDecisionOnce(string signature, string message)
	{
		if (string.Equals(_lastDecisionSignature, signature, StringComparison.Ordinal))
			return;
		_lastDecisionSignature = signature;
		TrainerPlugin.Logger.LogInfo(message);
	}

	[HarmonyPatch(
		typeof(InteractionButtonsContainer),
		"CreateDynamicContextButton")]
	[HarmonyPostfix]
	private static void CreateDynamicContextButtonPostfix(
		InteractionButtonsContainer __instance,
		DynamicContextInteraction interaction)
	{
		if (__instance == null ||
			interaction == null ||
			!interaction.Id.StartsWith(
				"trainer_get_item_",
				StringComparison.Ordinal))
		{
			return;
		}

		var container = __instance._buttonsContainer;
		if (container == null || container.childCount == 0)
			return;

		var button = container
			.GetChild(container.childCount - 1)
			.GetComponent<SimpleContextMenuButton>();
		TrainerBehaviour.Instance?.RegisterDynamicGetItemButton(button);
	}
}
