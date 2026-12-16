//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Algorithm.BankService;
using NosCore.Algorithm.DignityService;
using NosCore.Algorithm.ReputationService;
using NosCore.Algorithm.SkillPointService;
using NosCore.Data.Enumerations.I18N;
using NosCore.Core.Configuration;
using NosCore.Core.I18N;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MateService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Packets.ServerPackets.UI;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Components;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.GameObject.Services.ShopService;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.GameObject.Services.SkillService;
using PostedPacket = NosCore.GameObject.InterChannelCommunication.Messages.PostedPacket;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerBundleExtensions
{

    // Back on their feet where they fell, either with full HP and MP or with one of each. In a run with lives,
    // livesLeft moves the mission window's life marker; the client ignores it while that window is closed.
    public static async Task ReviveInPlaceAsync(this PlayerComponentBundle player, int percent, int livesLeft = 0)
    {
        await player.OnMapAsync(() =>
        {
            player.Mp = Math.Max(1, player.MaxMp * percent / 100);
            player.Update((ref HealthComponent health) =>
            {
                health.Hp = Math.Max(1, health.MaxHp * percent / 100);
                health.IsAlive = true;
            });
            return Task.CompletedTask;
        });
        await player.TeleportAsync(player.PositionX, player.PositionY);
        if (player.MapInstance is { } mapInstance)
        {
            await mapInstance.SendPacketAsync(new RevivePacket
            {
                VisualType = VisualType.Player,
                VisualId = player.VisualId,
                Data = livesLeft,
            });
        }

        await player.SendPacketAsync(player.GenerateStat());
    }

    public static async Task ReviveAsync(this PlayerComponentBundle player, bool fully)
    {
        await player.OnMapAsync(() =>
        {
            player.Mp = fully ? player.MaxMp : 1;
            player.Update((ref HealthComponent health) =>
            {
                health.Hp = fully ? health.MaxHp : 1;
                health.IsAlive = true;
            });
            return Task.CompletedTask;
        });
        if (player.MapInstance is { } mapInstance)
        {
            await mapInstance.SendPacketAsync(new RevivePacket
            {
                VisualType = VisualType.Player,
                VisualId = player.VisualId,
                Data = 0,
            });
        }

        await player.SendPacketAsync(player.GenerateStat());
    }

    // An emptied stack is gone from the inventory, and the client then needs the slot cleared.
    public static Task UseUpOneAsync(this PlayerComponentBundle player, InventoryItemInstance item)
    {
        var left = player.InventoryService.RemoveItemAmountFromInventory(1, item.ItemInstanceId);
        return player.SendPacketAsync(left.GeneratePocketChange(item.Type.ToPocketType(), item.Slot));
    }

    // The healed amount floats over the character for everyone on the map; MP has no such number.
    // Each team mate still standing gets teamHp the same way. The mates healed are returned so
    // the caller can redraw their bars.
    public static async Task<IReadOnlyList<Mate>> HealAsync(this PlayerComponentBundle player, int hp, int mp,
        int teamHp = 0)
    {
        var healed = Math.Max(Math.Min(player.MaxHp - player.Hp, hp), 0);
        var restored = Math.Max(Math.Min(player.MaxMp - player.Mp, mp), 0);
        var mates = teamHp <= 0
            ? []
            : player.Mates.Values
                .Where(m => m.IsTeamMember && m.Entity is { Hp: > 0 } entity && entity.Hp < entity.MaxHp)
                .ToList();
        if (healed == 0 && restored == 0 && mates.Count == 0)
        {
            return [];
        }

        player.Hp += healed;
        player.Mp += restored;
        if (healed > 0)
        {
            await player.MapInstance.SendPacketAsync(new RcPacket
            {
                VisualType = VisualType.Player,
                VisualId = player.VisualId,
                HealAmount = healed,
                Unknown = 0
            });
        }

        foreach (var mate in mates)
        {
            var entity = mate.Entity.GetValueOrDefault();
            var mateHealed = Math.Min(entity.MaxHp - entity.Hp, teamHp);
            entity.Hp += mateHealed;
            await player.MapInstance.SendPacketAsync(new RcPacket
            {
                VisualType = VisualType.Npc,
                VisualId = mate.MateTransportId,
                HealAmount = mateHealed,
                Unknown = 0
            });
        }

        await player.SendPacketAsync(player.GenerateStat());
        return mates;
    }

    // Attacking keeps a player on their feet for a while; being hit does not.
    private static readonly Duration SitLockAfterAttack = Duration.FromSeconds(3);

    public static bool CanSitDown(this PlayerComponentBundle player, Instant now) =>
        now - player.LastAttack >= SitLockAfterAttack;

    private static readonly Duration CombatWindow = Duration.FromSeconds(20);

    public static bool IsInCombat(this PlayerComponentBundle player, Instant now) =>
        now - player.LastAttack < CombatWindow || now - player.LastDamaged < CombatWindow;

    public static Task RestAsync(this PlayerComponentBundle player)
    {
        if (player.IsSitting)
        {
            return player.StandUpAsync();
        }

        player.IsSitting = true;
        return player.MapInstance.SendPacketAsync(player.GenerateRest());
    }

    public static async Task StandUpAsync(this PlayerComponentBundle player)
    {
        player.IsSitting = false;

        // Cleared here as well as on the tick, or standing and sitting back down within one
        // tick would keep the meal.
        var digestion = player.Digestion;
        await digestion.Lock.WaitAsync();
        try
        {
            digestion.Food.Clear();
        }
        finally
        {
            digestion.Lock.Release();
        }

        await player.MapInstance.SendPacketAsync(player.GenerateRest());
    }

    public static BubblePacket GenerateBubble(this PlayerComponentBundle player, string message) => new()
    {
        CharacterId = player.VisualId,
        Message = message
    };

    // The bubble is only relayed while it lasts; one that stops being relayed fades in the client.
    public static BubblePacket? GenerateActiveBubble(this PlayerComponentBundle player, Instant now) =>
        player.SpeechBubble is { } message && player.SpeechBubbleExpiresAt > now
            ? player.GenerateBubble(message)
            : null;

    public static TalkPacket GenerateTalk(this PlayerComponentBundle player, string message)
    {
        return new TalkPacket
        {
            CharacterId = player.VisualId,
            Message = message
        };
    }

    public static async Task SetGoldAsync(this PlayerComponentBundle player, long gold, IItemCatalog itemCatalog)
    {
        player.Gold = gold;
        await player.SendPacketAsync(player.GenerateGold());
        if (itemCatalog.GetItemWithEffect(ItemEffectType.Gold) is { } goldItem)
        {
            await player.SendPacketAsync(player.GenerateGoldReceived(gold, goldItem.Name[player.AccountLanguage]));
        }
    }

    public static async Task SetReputationAsync(this PlayerComponentBundle player, long reputation)
    {
        var delta = reputation - player.Reputation;
        player.Reputation = reputation;
        await player.SendPacketAsync(player.GenerateFd());
        if (delta != 0)
        {
            await player.SendPacketAsync(player.GenerateSayi(delta > 0 ? SayColorType.Green : SayColorType.Red,
                delta > 0 ? Game18NConstString.ReputationIncreased : Game18NConstString.ReputationReduced, 4, Math.Abs(delta)));
        }
        await player.MapInstance.SendPacketAsync(player.GenerateIn(""));
    }

    /// <summary>
    /// Builds the player's map appearance packet, including faction and visible equipment.
    /// </summary>
    public static InPacket GenerateIn(this PlayerComponentBundle player, string prefix)
    {
        var fairy = player.InventoryService.LoadBySlotAndType(EquipmentType.Fairy, NoscorePocketType.Wear)?.ItemInstance as WearableInstance;
        return new InPacket
        {
            VisualType = VisualType.Player,
            Name = prefix + player.Name,
            VisualId = player.VisualId,
            PositionX = player.PositionX,
            PositionY = player.PositionY,
            Direction = player.Direction,
            InCharacterSubPacket = new InCharacterSubPacket
            {
                Authority = player.Authority >= AuthorityType.Administrator ? AuthorityType.Administrator : AuthorityType.User,
                Gender = player.Gender,
                HairStyle = player.HairStyle,
                HairColor = player.ShownHairColor,
                Class = player.Class,
                Equipment = player.GetEquipmentSubPacket(),
                InAliveSubPacket = new InAliveSubPacket
                {
                    Hp = player.MaxHp > 0 ? (int)(player.Hp / (float)player.MaxHp * 100) : 100,
                    Mp = player.MaxMp > 0 ? (int)(player.Mp / (float)player.MaxMp * 100) : 100
                },
                IsSitting = player.IsSitting,
                // A raid team is no party: officially its members come in with no group (-1), and
                // a group id here labels each of them "In party".
                GroupId = player.Group.Count == 1 || player.Group.Type != GroupType.Group ? null : player.Group.GroupId,
                Fairy = (byte)(fairy == null ? 0 : 4),
                FairyElement = (byte)(fairy?.Item.Element ?? 0),
                FairyBooster = false,
                FairyMorph = (byte)(fairy?.Item.Morph ?? 0),
                ShowInEffect = false,
                Morph = player.ShownMorph,
                WeaponUpgradeRareSubPacket = player.GetWeaponUpgradeRareSubPacket(),
                ArmorUpgradeRareSubPacket = player.GetArmorUpgradeRareSubPacket(),
                FamilySubPacket = player.Family is { } family
                    ? new FamilySubPacket { FamilyId = family.FamilyId, FamilyRank = player.FamilyRank() }
                    : null,
                FamilyName = player.Family?.Name,
                ReputIco = (short)GetIcon(player),
                Invisible = player.Invisible,
                MorphUpgrade = player.UseSp ? player.MorphUpgrade : (byte)0,
                Faction = player.MapInstance is { IsAct4: true } ? player.Faction switch
                {
                    FactionType.Angel => InFactionType.Angel,
                    FactionType.Demon => InFactionType.Demon,
                    _ => InFactionType.None,
                } : InFactionType.None,
                MorphUpgrade2 = player.UseSp ? (byte)player.MorphDesign : (byte)0,
                Level = player.Level,
                FamilyLevel = player.Family?.FamilyLevel ?? 0,
                FamilyIcons = new List<byte> { 0, 0, 0 },
                ArenaWinner = false,
                Compliment = (short)(player.Authority >= AuthorityType.Moderator ? 500 : player.Compliment),
                Size = player.Size,
                HeroLevel = player.HeroLevel,
                Title = player.VisibleTitle
            }
        };
    }

    public static BankRankType GetBankRank(this PlayerComponentBundle player, IBankService bankService) =>
        player.HasBankVip ? BankRankType.Vip : bankService.GetRank(player.ReputIcon);

    public static long GetBankWithdrawalFee(this PlayerComponentBundle player, IBankService bankService) =>
        player.HasBankVip ? 0 : bankService.GetWithdrawalFee(player.ReputIcon);

    // The dignity a failed or abandoned instance costs, less the armour shells' reduction.
    public static short DignityPenalty(this PlayerComponentBundle player, IDignityService dignityService,
        IEquipmentStatsService equipmentStatsService) =>
        player.ReducedDignityLoss(dignityService.GetDignityLoss(player.Level), equipmentStatsService);

    // The dignity a death on a normal map costs, less the armour shells' reduction.
    public static short DeathDignityPenalty(this PlayerComponentBundle player, IDignityService dignityService,
        IEquipmentStatsService equipmentStatsService) =>
        player.ReducedDignityLoss(dignityService.GetDeathDignityLoss(player.Level), equipmentStatsService);

    private static short ReducedDignityLoss(this PlayerComponentBundle player, short loss,
        IEquipmentStatsService equipmentStatsService)
    {
        var reduction = Math.Clamp(equipmentStatsService.Resolve(player).DignityLossReduction, 0, 100);
        return (short)(loss * (100 - reduction) / 100);
    }

    // Type 85 subtypes 21 and 22 on worn gear change the reputation a PvP death costs by a percentage.
    public static long PvpDeathReputationLoss(this PlayerComponentBundle player, IReputationService reputationService,
        IEquipmentStatsService equipmentStatsService)
    {
        var change = equipmentStatsService.Resolve(player).BCards.Sum(card => card.Effect() switch
        {
            BCardEffect.OnDeathIncreaseRepLost => card.FirstData,
            BCardEffect.OnDeathReduceRepLost => -card.FirstData,
            _ => 0,
        });
        return reputationService.GetPvpDeathLoss(player.Reputation, player.Level) * Math.Max(0, 100 + change) / 100;
    }

    // Dignity never drops below the floor of the lowest band.
    public static async Task LoseDignityAsync(this PlayerComponentBundle player, IDignityService dignityService, short amount)
    {
        var (_, floor) = dignityService.GetDignity(DignityType.Failed);
        var lost = (short)Math.Min(amount, Math.Max(0, player.Dignity - floor));
        if (lost == 0)
        {
            return;
        }

        player.Dignity -= lost;
        await player.SendPacketAsync(new SayiPacket
        {
            VisualType = VisualType.Player,
            VisualId = player.CharacterId,
            Type = SayColorType.Red,
            Message = Game18NConstString.DignityReduced,
            ArgumentType = 4,
            Game18NArguments = { -lost }
        });
        await player.SendPacketAsync(player.GenerateFd());
    }

    // The client is sent a gain in the same colour as a loss.
    public static async Task GainDignityAsync(this PlayerComponentBundle player, short amount)
    {
        if (player.Ladders.MaxDignity is not { } maximum)
        {
            return;
        }

        var gained = (short)Math.Min(amount, Math.Max(0, maximum - player.Dignity));
        if (gained == 0)
        {
            return;
        }

        player.Dignity += gained;
        await player.SendPacketAsync(player.GenerateSayi(SayColorType.Red, Game18NConstString.DignityIncreased, 4, gained));
        await player.SendPacketAsync(player.GenerateFd());
    }

    // Unlike a gain, a restore is not announced; only the bar moves.
    public static async Task RestoreDignityAsync(this PlayerComponentBundle player)
    {
        if (player.Ladders.MaxDignity is not { } maximum)
        {
            return;
        }

        player.Dignity = Math.Max(player.Dignity, maximum);
        await player.SendPacketAsync(player.GenerateFd());
    }

    // The right-click info card for a player: class, level, family, worn gear, faction and PvP stats.
    public static TcInfoPacket GenerateReqInfo(this PlayerComponentBundle player,
        IGameLanguageLocalizer localizer, RegionType viewerLanguage)
    {
        var inv = player.InventoryService;
        var weapon = (inv.LoadBySlotAndType(EquipmentType.MainWeapon, NoscorePocketType.Wear)
            ?.ItemInstance) as WearableInstance;
        var secondary = (inv.LoadBySlotAndType(EquipmentType.SecondaryWeapon, NoscorePocketType.Wear)
            ?.ItemInstance) as WearableInstance;
        var armor = (inv.LoadBySlotAndType(EquipmentType.Armor, NoscorePocketType.Wear)
            ?.ItemInstance) as WearableInstance;
        var fairy = (inv.LoadBySlotAndType(EquipmentType.Fairy, NoscorePocketType.Wear)
            ?.ItemInstance) as WearableInstance;

        return new TcInfoPacket
        {
            Level = player.Level,
            Name = player.Name,
            Element = (ElementType)(fairy?.Item?.Element ?? 0),
            ElementRate = (fairy?.ElementRate ?? 0) + (fairy?.Item?.ElementRate ?? 0),
            Class = player.Class,
            Gender = player.Gender,
            FamilyId = player.Family?.FamilyId,
            FamilyName = player.GenerateFamilyTag(localizer, viewerLanguage),
            ReputationIco = (ExtendedReputationType)player.ReputIcon,
            DignityIco = player.DignityIcon,
            HaveWeapon = weapon != null,
            WeaponRare = weapon?.Rare ?? 0,
            WeaponUpgrade = weapon?.Upgrade ?? 0,
            HaveSecondary = secondary != null,
            SecondaryRare = secondary?.Rare ?? 0,
            SecondaryUpgrade = secondary?.Upgrade ?? 0,
            HaveArmor = armor != null,
            ArmorRare = armor?.Rare ?? 0,
            ArmorUpgrade = armor?.Upgrade ?? 0,
            Act4Kill = player.Act4Kill,
            Act4Dead = player.Act4Dead,
            Reputation = player.Reputation,
            Morph = player.UseSp ? player.Morph : 0,
            TalentWin = player.TalentWin,
            TalentLose = player.TalentLose,
            TalentSurrender = player.TalentSurrender,
            MasterPoints = player.MasterPoints,
            Compliments = player.Compliment,
            Act4Points = player.Act4Points,
            IsPvpPrimary = false,
            IsPvpSecondary = false,
            IsPvpArmor = false,
            HeroLevel = player.HeroLevel,
            Biography = player.Biography,
        };
    }

    public static AtPacket GenerateAt(this PlayerComponentBundle player, short mapId, int music, MapType mapType)
    {
        return new AtPacket
        {
            CharacterId = player.VisualId,
            MapId = mapId,
            PositionX = player.PositionX,
            PositionY = player.PositionY,
            Direction = player.Direction,
            Unknown1 = 0,
            Music = music,
            MapType = mapType
        };
    }

    public static CInfoPacket GenerateCInfo(this PlayerComponentBundle player, IGameLanguageLocalizer localizer)
    {
        return new CInfoPacket
        {
            Name = player.Authority == AuthorityType.Moderator
                ? $"[{localizer[LanguageKey.SUPPORT, player.AccountLanguage]}]" + player.Name : player.Name,
            Unknown1 = null,
            FamilyId = player.Family?.FamilyId,
            FamilyRank = player.FamilyRank(),
            FamilyName = player.Family?.Name,
            CharacterId = player.VisualId,
            Authority = player.Authority,
            Gender = player.Gender,
            HairStyle = player.HairStyle,
            HairColor = player.ShownHairColor,
            Class = player.Class,
            Icon = GetIcon(player),
            Compliment = (short)(player.Authority == AuthorityType.Moderator ? 500 : player.Compliment),
            // c_info's morph is a short, too small for a monster look; the c_mode sent after it shows that.
            Morph = player.InMonsterForm ? (short)0 : (short)player.ShownMorph,
            Invisible = false,
            FamilyLevel = player.Family?.FamilyLevel ?? 0,
            MorphUpgrade = player.UseSp ? player.MorphUpgrade : (byte)0,
            ArenaWinner = false
        };
    }

    // The icon slot carries one of the two ladders: the reputation icon while dignity is
    // untouched, and the negated dignity icon once it drops into a penalty band.
    private static ExtendedReputationType GetIcon(PlayerComponentBundle player)
    {
        var dignity = player.DignityIcon;
        return dignity == DignityType.Default
            ? (ExtendedReputationType)player.ReputIcon
            : (ExtendedReputationType)(-(int)dignity);
    }

    // The character window shows what combat uses, worn gear and active effects included. Combat
    // keeps a debuffed attack or defence below zero, but the window stops each at 0.
    public static ScPacket GenerateSc(this PlayerComponentBundle player, IBattleStatsProvider battleStatsProvider)
    {
        var stats = battleStatsProvider.GetStats(player);
        var (mainType, secondaryType) = player.Class switch
        {
            CharacterClassType.Archer => (AttackType.Ranged, AttackType.Melee),
            CharacterClassType.Mage => (AttackType.Magical, AttackType.Ranged),
            _ => (AttackType.Melee, AttackType.Ranged),
        };
        return new ScPacket
        {
            Type = mainType,
            MainWeaponUpgrade = (byte)stats.MeleeUpgrade,
            MinHit = Math.Max(0, stats.MinHit),
            MaxHit = Math.Max(0, stats.MaxHit),
            HitRate = stats.HitRate,
            CriticalHitRate = (short)stats.CriticalChance,
            CriticalHitMultiplier = stats.CriticalRate,
            Type2 = secondaryType,
            SecondaryWeaponUpgrade = (short)stats.RangedUpgrade,
            SecondaryMinHit = (short)Math.Max(0, stats.MinDistance),
            SecondaryMaxHit = (short)Math.Max(0, stats.MaxDistance),
            SecondaryHitRate = (short)stats.DistanceRate,
            SecondaryCriticalHitRate = (short)stats.DistanceCriticalChance,
            SecondaryCriticalHitMultiplier = (short)stats.DistanceCriticalRate,
            ArmorUpgrade = (byte)stats.DefenceUpgrade,
            Defence = (short)Math.Max(0, stats.Defence),
            DefenceRate = (short)stats.DefenceDodge,
            DistanceDefence = (short)Math.Max(0, stats.DistanceDefence),
            DistanceDefenceRate = (short)stats.DistanceDefenceDodge,
            MagicalDefence = (short)Math.Max(0, stats.MagicDefence),
            FireResistance = (short)stats.FireResistance,
            WaterResistance = (short)stats.WaterResistance,
            LightResistance = (short)stats.LightResistance,
            DarkResistance = (short)stats.DarkResistance,
        };
    }

    public static IconPacket GenerateIcon(this PlayerComponentBundle player, byte iconType, short iconParameter)
    {
        return new IconPacket
        {
            VisualType = VisualType.Player,
            VisualId = player.VisualId,
            IconParameter = iconParameter,
            IconType = iconType
        };
    }

    public static void LoadExpensions(this PlayerComponentBundle player)
    {
        var expension = (byte)player.StaticBonusList.Sum(s => s.StaticBonusType switch
        {
            StaticBonusType.BackPack => 12,
            StaticBonusType.InventoryTicketUpgrade => 60,
            StaticBonusType.MedalOfErenia => 8,
            StaticBonusType.AdventurersMedal => 4,
            _ => 0,
        });

        player.InventoryService.Expensions[NoscorePocketType.Main] = expension;
        player.InventoryService.Expensions[NoscorePocketType.Equipment] = expension;
        player.InventoryService.Expensions[NoscorePocketType.Etc] = expension;
    }

    public static void AddSpPoints(this PlayerComponentBundle player, int spPointToAdd, IOptions<WorldConfiguration> worldConfiguration)
    {
        var newValue = player.SpPoint + spPointToAdd;
        player.SpPoint = newValue > worldConfiguration.Value.MaxSpPoints
            ? worldConfiguration.Value.MaxSpPoints : newValue;
    }

    // Basic points come back in full each UTC day; additional points are never refilled.
    public static bool RefillSpPointsIfDue(this PlayerComponentBundle player, Instant now, IOptions<WorldConfiguration> worldConfiguration)
    {
        if (player.SpPointsRefilledAt.InUtc().Date >= now.InUtc().Date)
        {
            return false;
        }

        player.SpPointsRefilledAt = now;
        if (player.SpPoint >= worldConfiguration.Value.MaxSpPoints)
        {
            return false;
        }

        player.SpPoint = worldConfiguration.Value.MaxSpPoints;
        return true;
    }

    public static void AddAdditionalSpPoints(this PlayerComponentBundle player, int spPointToAdd, IOptions<WorldConfiguration> worldConfiguration)
    {
        var newValue = player.SpAdditionPoint + spPointToAdd;
        player.SpAdditionPoint = newValue > worldConfiguration.Value.MaxAdditionalSpPoints
            ? worldConfiguration.Value.MaxAdditionalSpPoints : newValue;
    }

    public static Task SendGoldAsync(this PlayerComponentBundle player) => player.SendPacketAsync(player.GenerateGold());

    // For callers that send their packets as one batch.
    public static GoldPacket TakeGold(this PlayerComponentBundle player, long gold)
    {
        player.Gold -= gold;
        return player.GenerateGold();
    }

    public static Task SpendGoldAsync(this PlayerComponentBundle player, long gold) =>
        gold > 0 ? player.SendPacketAsync(player.TakeGold(gold)) : Task.CompletedTask;

    public static async Task<bool> CanPayAsync(this PlayerComponentBundle player, long gold, IPacket? refusal = null)
    {
        if (player.Gold >= gold)
        {
            return true;
        }

        await player.SendPacketAsync(refusal ?? player.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughGold));
        return false;
    }

    public static async Task<bool> TrySpendGoldAsync(this PlayerComponentBundle player, long gold, IPacket? refusal = null)
    {
        if (!await player.CanPayAsync(gold, refusal))
        {
            return false;
        }

        await player.SpendGoldAsync(gold);
        return true;
    }

    // Passives and specialist card skills are free; only the class skills spend CP.
    public static int RemainingSkillPoints(this PlayerComponentBundle characterEntity, ISkillPointService skillPointService)
        => skillPointService.GetSkillPoints(characterEntity.Class, characterEntity.JobLevel)
           - characterEntity.Skills.Values
               .Where(s => s.Skill != null && !s.Skill.IsPassive() && !s.Skill.IsSpecialist())
               .Sum(s => s.Skill.CpCost);

    public static async Task SendFinfoAsync(this PlayerComponentBundle visualEntity, IFriendHub friendHttpClient,
        IPubSubHub pubSubHub, ISerializer packetSerializer, bool isConnected)
    {
        var friendlist = await friendHttpClient.GetFriendsAsync(visualEntity.VisualId);
        await Task.WhenAll(friendlist.Select(async friend =>
        {
            // Each packet is posted on its own: one post carries a single line to the receiver.
            foreach (var packet in FriendStatusPackets(visualEntity, friend.CharacterId, isConnected))
            {
                await pubSubHub.SendMessageAsync(new PostedPacket
                {
                    Packet = packetSerializer.Serialize(new[] { packet }),
                    ReceiverType = ReceiverType.OnlySomeone,
                    SenderCharacter = new Data.WebApi.Character { Id = visualEntity.VisualId, Name = visualEntity.Name },
                    ReceiverCharacter = new Data.WebApi.Character
                    {
                        Id = friend.CharacterId,
                        Name = friend.CharacterName
                    }
                });
            }
        }));
    }

    private static IEnumerable<IPacket> FriendStatusPackets(PlayerComponentBundle visualEntity, long friendId, bool isConnected)
    {
        if (isConnected)
        {
            yield return new Sayi2Packet
            {
                VisualType = VisualType.Player,
                VisualId = friendId,
                Type = SayColorType.Yellow,
                Message = Game18NConstString.IsOnline,
                ArgumentType = 1,
                Game18NArguments = { visualEntity.Name }
            };
        }

        yield return new FinfoPacket
        {
            FriendList = new List<FinfoSubPackets?>
            {
                new()
                {
                    CharacterId = visualEntity.VisualId,
                    IsConnected = isConnected,
                    CharacterName = visualEntity.Name
                }
            }
        };
    }

    public static void JoinGroup(this PlayerComponentBundle characterEntity, Group group)
    {
        characterEntity.Group = group;
        group.JoinGroup(characterEntity);
    }

    public static async Task LeaveGroupAsync(this PlayerComponentBundle characterEntity,
        ISessionGroupFactory sessionGroupFactory, ISessionRegistry sessionRegistry)
    {
        characterEntity.Group.LeaveGroup(characterEntity);

        var leaving = characterEntity.VisualId;
        foreach (var memberId in characterEntity.Group.Keys
                     .Where(s => s.Item1 == VisualType.Player && s.Item2 != leaving).Select(s => s.Item2).ToList())
        {
            // Asked by id: a member leaving the world at the same moment has no entity left.
            if (!sessionRegistry.TryGetCharacter(s => s.VisualId == memberId, out var groupMember))
            {
                continue;
            }

            await groupMember.SendPacketAsync(groupMember.GeneratePinit());
        }

        characterEntity.Group = new Group(GroupType.Group, sessionGroupFactory);
        characterEntity.Group.JoinGroup(characterEntity);
    }

    public static async Task CloseShopAsync(this PlayerComponentBundle characterEntity)
    {
        if (characterEntity.Shop is { } shop)
        {
            using (await shop.Lock.AcquireAsync())
            {
                CloseShop(characterEntity, shop);
            }
        }

        await SendShopClosedAsync(characterEntity);
    }

    public static Task AnswerRequestAsync(this PlayerComponentBundle owner, ClientSession requester) =>
        owner.Shop is { IsClosed: false } shop
            ? requester.SendPacketAsync(owner.GenerateNInv(shop, 0, 0))
            : Task.CompletedTask;

    internal static void CloseShop(this PlayerComponentBundle characterEntity, Shop shop)
    {
        shop.IsClosed = true;
        if (ReferenceEquals(characterEntity.Shop, shop))
        {
            characterEntity.Shop = null;
        }
    }

    internal static async Task SendShopClosedAsync(this PlayerComponentBundle characterEntity)
    {
        await characterEntity.MapInstance.SendPacketAsync(characterEntity.GenerateShop(characterEntity.AccountLanguage));
        await characterEntity.MapInstance.SendPacketAsync(characterEntity.GeneratePFlag());

        characterEntity.IsSitting = false;
        await characterEntity.SendPacketAsync(characterEntity.GenerateCond());
        await characterEntity.MapInstance.SendPacketAsync(characterEntity.GenerateRest());
    }
}

public static class ClientSessionMailExtensions
{
    public static async Task GenerateMailAsync(this ClientSession session, IEnumerable<MailData> mails)
    {
        var playerName = session.Character.Name;
        foreach (var mail in mails)
        {
            await session.SendPacketAsync(mail.GeneratePost(mail.BoxOf(playerName)));
        }
    }
}
