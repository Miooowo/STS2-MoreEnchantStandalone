using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MoreEnchant.Enchantments;
using MoreEnchant.Standalone.Compat;

namespace MoreEnchant.Patches;

/// <summary>幽暗烛火：允许打出原本不可打出的诅咒牌（放开 IsPlayable）。</summary>
[HarmonyPatch(typeof(CardModel), MethodType.Getter)]
[HarmonyPatch("IsPlayable")]
internal static class DarkCandleIsPlayablePatch
{
	[HarmonyPostfix]
	private static void Postfix(CardModel __instance, ref bool __result)
	{
		if (__result)
			return;
		if (!DarkCandleIsPlayablePatch_Helpers.HasDarkCandle(__instance))
			return;
		if (__instance.Owner == null)
			return;

		__result = true;
	}
}

/// <summary>幽暗烛火：放开带 reason 的 CanPlay 判定中由 Unplayable 关键词引起的阻止，不覆盖其他卡牌的 reason/preventer。</summary>
[HarmonyPatch(
	typeof(CardModel),
	nameof(CardModel.CanPlay),
	new[] { typeof(UnplayableReason), typeof(AbstractModel) },
	new[] { ArgumentType.Out, ArgumentType.Out })]
internal static class DarkCandleCanPlayWithReasonPatch
{
	[HarmonyPostfix]
	private static void Postfix(CardModel __instance, ref bool __result, ref UnplayableReason reason)
	{
		if (__result)
			return;
		if (__instance.Owner?.PlayerCombatState == null)
			return;
		if ((__instance.CombatState ?? __instance.Owner.Creature?.CombatState) == null)
			return;
		if (!DarkCandleIsPlayablePatch_Helpers.HasDarkCandle(__instance))
			return;
		if (!reason.HasFlag(UnplayableReason.HasUnplayableKeyword))
			return;

		reason &= ~UnplayableReason.HasUnplayableKeyword;
		__result = reason == UnplayableReason.None;
	}
}

internal static class DarkCandleIsPlayablePatch_Helpers
{
	internal static bool HasDarkCandle(CardModel card)
	{
		if (card.Enchantment is DarkCandleEnchantment)
			return true;

		if (!MultiEnchantmentCompat.IsAvailable())
			return false;

		var supportType = System.Type.GetType("MultiEnchantmentMod.MultiEnchantmentSupport, MultiEnchantmentMod", throwOnError: false);
		var getEnchantments = supportType?.GetMethod("GetEnchantments", new[] { typeof(CardModel) });
		if (getEnchantments == null)
			return false;

		try
		{
			if (getEnchantments.Invoke(null, new object[] { card }) is not System.Collections.IEnumerable all)
				return false;
			foreach (var enchantment in all)
			{
				if (enchantment is DarkCandleEnchantment)
					return true;
			}
		}
		catch
		{
			// optional compat, ignore failures
		}

		return false;
	}
}
