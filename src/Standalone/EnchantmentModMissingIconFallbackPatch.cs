using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;

namespace MoreEnchant.Standalone;

/// <summary>
/// 附魔 <see cref="EnchantmentModel.IconPath"/> 兜底：
/// <list type="bullet">
/// <item>自定义图标路径在资源中不存在时，先改为原版 missing，避免 AssetCache 永久标记失败并拖垮卡组 UI。</item>
/// <item>本模组 <see cref="ModEnchantmentTemplate"/> 若仍落到 missing，且语言为简体中文（<c>zhs</c>），再改为模组内附魔书图标
/// （源资源 <c>images/enchantments/enchanted_book.gif</c>，Godot 无法导入 GIF，故使用同目录导出的 <c>enchanted_book.png</c>）。</item>
/// </list>
/// </summary>
[HarmonyPatch(typeof(EnchantmentModel), "get_IconPath")]
internal static class EnchantmentModMissingIconFallbackPatch
{
	private const string SimplifiedChineseLanguageCode = "zhs";

	private static readonly FieldInfo IconPathCacheField =
		AccessTools.Field(typeof(EnchantmentModel), "_iconPath")!;

	private static readonly string FallbackPath =
		ImageHelper.GetImagePath("enchantments/enchanted_book.png");

	[HarmonyPostfix]
	private static void Postfix(EnchantmentModel __instance, ref string __result)
	{
		if (!string.IsNullOrEmpty(__result)
		    && __result != EnchantmentModel.MissingIconPath
		    && !ResourceLoader.Exists(__result, string.Empty))
		{
			__result = EnchantmentModel.MissingIconPath;
			IconPathCacheField.SetValue(__instance, __result);
		}

		if (__result != EnchantmentModel.MissingIconPath)
			return;
		if (LocManager.Instance == null || LocManager.Instance.Language != SimplifiedChineseLanguageCode)
			return;
		if (!typeof(ModEnchantmentTemplate).IsAssignableFrom(__instance.GetType()))
			return;
		if (!ResourceLoader.Exists(FallbackPath, string.Empty))
			return;
		__result = FallbackPath;
		IconPathCacheField.SetValue(__instance, FallbackPath);
	}
}
