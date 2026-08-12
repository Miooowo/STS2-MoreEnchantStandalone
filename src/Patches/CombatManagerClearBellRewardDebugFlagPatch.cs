using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MoreEnchant;

namespace MoreEnchant.Patches;

/// <summary>新战斗开始时清掉未消费的「强制卡牌奖励附魔」调试请求，避免上一场未领奖励时污染下一场。</summary>
[HarmonyPatch(typeof(CombatManager), "StartCombatInternal")]
internal static class CombatManagerClearBellRewardDebugFlagPatch
{
	[HarmonyPrefix]
	private static void Prefix()
	{
		MoreEnchantCombatRewardDebug.ForceNextEncounterCardRewardBellCurse = false;
		MoreEnchantCombatRewardDebug.ForceNextEncounterCardRewardRandomCurse = false;
		MoreEnchantCombatRewardDebug.ForceNextEncounterCardRewardHextechForge = false;
		MoreEnchantCombatRewardDebug.ForceNextEncounterCardRewardHateBridge = false;
		MoreEnchantCombatRewardDebug.ForceNextEncounterCardRewardRandomEnchantOnPickup = false;
	}
}
