using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using MoreEnchant.Enchantments;
using MoreEnchant.Standalone;

namespace MoreEnchant.Enchantments.Beta;

/// <summary>恶魔护盾：失去 1 生命；将当前格挡给予自选的一名队友。消耗。仅多人。</summary>
public sealed class DemonShieldShareBlockEnchantment : ModEnchantmentTemplate, IRewardEnchantRarity,
	IBetaGatedRewardEnchantment
{
	private const decimal HpLoss = 1m;

	public EnchantmentRewardRarity RewardRarity => EnchantmentRewardRarity.Uncommon;

	public override bool HasExtraCardText => true;

	protected override IEnumerable<IHoverTip> ExtraHoverTips =>
		new IHoverTip[] { HoverTipFactory.FromKeyword(CardKeyword.Exhaust) };

	public override bool CanEnchant(CardModel card)
	{
		if (!base.CanEnchant(card))
			return false;
		return RunManager.Instance?.NetService?.Type.IsMultiplayer() == true;
	}

	protected override void OnEnchant()
	{
		if (Card != null)
			CardCmd.ApplyKeyword(Card, CardKeyword.Exhaust);
	}

	public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
	{
		var card = Card;
		var player = card?.Owner;
		var self = player?.Creature;
		var cs = self?.CombatState;
		if (card == null || player == null || self == null || cs == null)
			return;

		await CreatureCmd.TriggerAnim(self, "Cast", player.Character.CastAnimDelay);
		await CreatureCmd.Damage(
			choiceContext,
			self,
			HpLoss,
			ValueProp.Unblockable | ValueProp.Unpowered | ValueProp.Move,
			card,
			null);

		// 索引同步依赖列表顺序一致：按 NetId / CombatId 稳定排序，避免各端 GetTeammatesOf 次序不同导致给错人或 checksum 分叉。
		var allies = cs.GetTeammatesOf(self)
			.Where(c => c is { IsAlive: true, IsPlayer: true } && c != self)
			.OrderBy(static c => c.Player?.NetId ?? 0UL)
			.ThenBy(static c => c.CombatId ?? 0u)
			.ToList();
		if (allies.Count == 0)
			return;

		var block = (decimal)self.Block;
		var isMultiplayer = RunManager.Instance?.NetService?.Type.IsMultiplayer() == true;
		var isChoiceOwner = !isMultiplayer || LocalContext.IsMe(player);
		var synchronizer = isMultiplayer ? await WaitForPlayerChoiceSynchronizerAsync() : null;
		if (isMultiplayer && synchronizer == null)
		{
			if (block <= 0m)
				return;
			// 极端情况下同步器缺失时，回退到确定性目标，避免继续出现 checksum 分叉。
			await CreatureCmd.GainBlock(allies[0], block, ValueProp.Move, cardPlay);
			return;
		}

		int? allyIndex;
		if (isMultiplayer)
		{
			var choiceId = synchronizer!.ReserveChoiceId(player);
			if (isChoiceOwner)
			{
				allyIndex = null;
				try
				{
					// 无格挡时也走同步通道发 -1，保证各端 ReserveChoiceId 计数对齐，避免后续选择 ID 错位。
					if (block > 0m)
						allyIndex = await SelectAllyIndexAsync(self, allies, isMultiplayer: true);
				}
				finally
				{
					synchronizer.SyncLocalChoice(player, choiceId, PlayerChoiceResult.FromIndex(allyIndex ?? -1));
				}
			}
			else
			{
				var remoteChoice = await synchronizer.WaitForRemoteChoice(player, choiceId);
				allyIndex = remoteChoice.AsIndexOrNull();
			}
		}
		else
		{
			if (block <= 0m)
				return;
			allyIndex = await SelectAllyIndexAsync(self, allies, isMultiplayer: false);
		}

		if (block <= 0m)
			return;
		if (allyIndex is null || allyIndex < 0 || allyIndex >= allies.Count)
			return;

		var mate = allies[allyIndex.Value];
		await CreatureCmd.GainBlock(mate, block, ValueProp.Move, cardPlay);
	}

	private static async Task<int?> SelectAllyIndexAsync(Creature self, IReadOnlyList<Creature> allies, bool isMultiplayer)
	{
		var tm = NTargetManager.Instance;
		var room = NCombatRoom.Instance;
		if (tm == null || room == null)
			return null;

		var selfNode = room.GetCreatureNode(self);
		var startPos = selfNode != null
			? selfNode.GlobalPosition + Vector2.Down * 60f
			: Vector2.Zero;

		// 与星引擎联动选人一致：固定鼠标点选，避免手柄/导航状态在联机各端不一致。
		_ = isMultiplayer;
		tm.StartTargeting(TargetType.AnyAlly, startPos, TargetMode.ClickMouseToTarget, ShouldCancelDemonShieldTargeting, null);

		Node? picked;
		try
		{
			picked = await tm.SelectionFinished();
		}
		finally
		{
			room.EnableControllerNavigation();
			NRun.Instance?.GlobalUi.MultiplayerPlayerContainer.UnlockNavigation();
		}

		var mate = CreatureFromTargetNode(picked);
		return mate == null ? null : FindCreatureIndex(allies, mate);
	}

	private static async Task<PlayerChoiceSynchronizer?> WaitForPlayerChoiceSynchronizerAsync()
	{
		var runManager = RunManager.Instance;
		if (runManager == null)
			return null;

		for (var i = 0; i < 60; i++)
		{
			if (runManager.PlayerChoiceSynchronizer != null)
				return runManager.PlayerChoiceSynchronizer;
			await Task.Yield();
		}

		return runManager.PlayerChoiceSynchronizer;
	}

	private static int FindCreatureIndex(IReadOnlyList<Creature> allies, Creature target)
	{
		for (var i = 0; i < allies.Count; i++)
		{
			if (ReferenceEquals(allies[i], target))
				return i;
		}

		return -1;
	}

	private static bool ShouldCancelDemonShieldTargeting()
	{
		if (!CombatManager.Instance.IsInProgress)
			return false;
		// 仅本地 UI 状态：联机时各端计数可能不同，误取消会导致与主机目标选择不一致。
		if (RunManager.Instance?.NetService?.Type.IsMultiplayer() == true)
			return false;
		if (NOverlayStack.Instance != null && NOverlayStack.Instance.ScreenCount > 0)
			return true;
		return NCapstoneContainer.Instance?.InUse == true;
	}

	private static Creature? CreatureFromTargetNode(Node? node)
	{
		if (node == null)
			return null;
		if (node is NCreature nc)
			return nc.Entity;
		if (node is NMultiplayerPlayerState nps)
			return nps.Player.Creature;
		return null;
	}
}
