using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;

namespace MoreEnchant.Standalone;

/// <summary>
/// 附魔图标资源缺失或损坏时吞掉加载异常，改用兜底贴图，
/// 避免卡组检视 / 卡牌预览因单个附魔图标失败而整页空白。
/// </summary>
[HarmonyPatch(typeof(EnchantmentModel), "get_Icon")]
internal static class EnchantmentIconLoadFallbackPatch
{
	private static readonly FieldInfo IconPathCacheField =
		AccessTools.Field(typeof(EnchantmentModel), "_iconPath")!;

	private static readonly string ModFallbackPath =
		ImageHelper.GetImagePath("enchantments/enchanted_book.png");

	private static readonly HashSet<string> LoggedPaths = new(StringComparer.OrdinalIgnoreCase);

	[HarmonyFinalizer]
	private static Exception? Finalizer(
		EnchantmentModel __instance,
		ref CompressedTexture2D __result,
		Exception? __exception)
	{
		if (__exception == null)
			return null;

		var failedPath = "";
		try
		{
			failedPath = __instance.IconPath ?? "";
		}
		catch
		{
			// IconPath 本身也可能因缓存异常而失败，忽略。
		}

		if (LoggedPaths.Add(failedPath))
		{
			GD.PushWarning(
				$"[MoreEnchantStandalone] Enchantment icon failed to load ({__instance.Id}): {failedPath}. " +
				$"Using fallback. ({__exception.GetType().Name}: {__exception.Message})");
		}

		var fallbackPath = ResolveFallbackPath();
		try
		{
			IconPathCacheField.SetValue(__instance, fallbackPath);
			__result = ResourceLoader.Load<CompressedTexture2D>(fallbackPath)
			           ?? throw new InvalidOperationException($"ResourceLoader returned null for {fallbackPath}");
		}
		catch (Exception fallbackEx)
		{
			GD.PushWarning(
				$"[MoreEnchantStandalone] Fallback enchantment icon also failed: {fallbackPath} ({fallbackEx.Message})");
			__result = null!;
		}

		return null;
	}

	internal static string ResolveFallbackPath()
	{
		if (ResourceLoader.Exists(ModFallbackPath, string.Empty))
			return ModFallbackPath;
		return EnchantmentModel.MissingIconPath;
	}

	/// <summary>随机附魔池用：图标路径已指向不存在资源时跳过，减少把损坏附魔打到牌上的概率。</summary>
	internal static bool HasResolvableIconPath(EnchantmentModel template)
	{
		try
		{
			var path = template.IconPath;
			if (string.IsNullOrEmpty(path))
				return false;
			if (path == EnchantmentModel.MissingIconPath)
				return true;
			return ResourceLoader.Exists(path, string.Empty);
		}
		catch
		{
			return false;
		}
	}
}
