//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Algorithm.BankService;
using NosCore.Algorithm.DignityService;
using NosCore.Algorithm.ReputationService;
using NosCore.Algorithm.ExperienceService;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Algorithm.SkillPointService;
using NosCore.Data.Enumerations.I18N;
using NosCore.Algorithm.JobExperienceService;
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
using NosCore.Networking.SessionGroup.ChannelMatcher;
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
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Dao.Interfaces;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.GameObject.Services.SkillService;
using PostedPacket = NosCore.GameObject.InterChannelCommunication.Messages.PostedPacket;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerBundleExtensions
{
    public const short WornEffectInterval = 5000;

    // The worn amulet's effect replays on its wearer for as long as it stays on.
    public static void RefreshWornEffect(this PlayerComponentBundle player) =>
        player.Effect = player.InventoryService.LoadBySlotAndType((short)EquipmentType.Amulet, NoscorePocketType.Wear)
            ?.ItemInstance.Item.WornEffect ?? 0;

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

    public static async Task SetLevelAsync(this PlayerComponentBundle player, byte level,
        IExperienceService experienceService, IJobExperienceService jobExperienceService,
        IHeroExperienceService heroExperienceService, ISpExperienceService spExperienceService, ISkillPointService skillPointService, ISessionRegistry sessionRegistry,
        IGameLanguageLocalizer localizer)
    {
        player.Level = level;
        player.LevelXp = 0;
        player.Hp = player.MaxHp;
        player.Mp = player.MaxMp;

        await player.SendPacketAsync(player.GenerateStat());
        await player.SendPacketAsync(player.GenerateStatInfo());
        await player.SendPacketAsync(player.GenerateLev(experienceService, jobExperienceService, heroExperienceService, spExperienceService, skillPointService));

        var visualId = player.VisualId;
        var authority = player.Authority;
        var supportPrefix = authority == AuthorityType.Moderator
            ? localizer[LanguageKey.SUPPORT, player.AccountLanguage] : string.Empty;
        var inPacket = player.GenerateIn(supportPrefix);
        var eff6 = player.GenerateEff(6);
        var eff198 = player.GenerateEff(198);

        var mapInstance = player.MapInstance;
        var mapSessions = sessionRegistry.GetCharacters(s => s.MapInstance == mapInstance).ToList();
        await Task.WhenAll(mapSessions.Select(async s =>
        {
            if (s.VisualId != visualId)
            {
                await s.SendPacketAsync(inPacket);
            }
            await s.SendPacketAsync(eff6);
            await s.SendPacketAsync(eff198);
        }));

        var group = player.Group;
        if (group != null)
        {
            foreach (var member in group.Keys)
            {
                if (member.Item1 != VisualType.Player)
                {
                    continue;
                }

                if (sessionRegistry.TryGetCharacter(s => s.VisualId == member.Item2, out var groupMember))
                {
                    await groupMember.SendPacketAsync(groupMember.GeneratePinit());
                }
            }
            await player.SendPacketAsync(player.GeneratePinit());
        }

        await player.SendPacketAsync(new MsgiPacket
        {
            Type = MessageType.Default,
            Message = Game18NConstString.LevelIncreased
        });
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
                GroupId = player.Group.Count == 1 ? null : player.Group.GroupId,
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

    public static LevPacket GenerateLev(this PlayerComponentBundle player,
        IExperienceService experienceService,
        IJobExperienceService jobExperienceService,
        IHeroExperienceService heroExperienceService, ISpExperienceService spExperienceService,
        ISkillPointService skillPointService)
    {
        // While transformed the job slots carry the worn specialist card's level instead.
        var sp = player.UseSp
            ? player.InventoryService.LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)?.ItemInstance as SpecialistInstance
            : null;
        return new LevPacket
        {
            Level = player.Level,
            LevelXp = player.LevelXp,
            JobLevel = sp?.SpLevel ?? player.JobLevel,
            JobLevelXp = sp == null ? player.JobLevelXp : sp.Xp ?? 0,
            XpLoad = experienceService.GetExperience(player.Level),
            JobXpLoad = sp == null
                ? jobExperienceService.GetJobExperience(player.Class, player.JobLevel)
                : spExperienceService.GetSpExperience(sp.SpLevel, isSecondarySp: false),
            Reputation = player.Reputation,
            SkillCp = player.RemainingSkillPoints(skillPointService),
            HeroXp = player.HeroLevelXp,
            HeroLevel = player.HeroLevel,
            HeroXpLoad = player.HeroLevel == 0 ? 0 : heroExperienceService.GetHeroExperience(player.HeroLevel)
        };
    }

    // The dignity a death or a failed instance costs, less the armour shells' reduction.
    public static short DignityPenalty(this PlayerComponentBundle player, IDignityService dignityService,
        IEquipmentStatsService equipmentStatsService)
    {
        var reduction = Math.Clamp(equipmentStatsService.Resolve(player).DignityLossReduction, 0, 100);
        return (short)(dignityService.GetDignityLoss(player.Level) * (100 - reduction) / 100);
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

    public static async Task SetJobLevelAsync(this PlayerComponentBundle characterEntity, byte jobLevel,
        IExperienceService experienceService, IJobExperienceService jobExperienceService, IHeroExperienceService heroExperienceService, ISpExperienceService spExperienceService, ISkillPointService skillPointService)
    {
        characterEntity.JobLevel = (byte)((characterEntity.Class == CharacterClassType.Adventurer) && (jobLevel > PlayerComponentBundle.AdventurerMaxJobLevel) ? PlayerComponentBundle.AdventurerMaxJobLevel : jobLevel);
        characterEntity.JobLevelXp = 0;
        await characterEntity.SendPacketAsync(characterEntity.GenerateLev(experienceService, jobExperienceService, heroExperienceService, spExperienceService, skillPointService));
        await characterEntity.SendPacketAsync(new MsgiPacket
        {
            Type = MessageType.Default,
            Message = Game18NConstString.JobLevelIncreased
        });
    }

    public static async Task SetHeroLevelAsync(this PlayerComponentBundle characterEntity, byte level,
        IExperienceService experienceService, IJobExperienceService jobExperienceService, IHeroExperienceService heroExperienceService, ISpExperienceService spExperienceService, ISkillPointService skillPointService)
    {
        characterEntity.HeroLevel = level;
        characterEntity.HeroLevelXp = 0;
        await characterEntity.SendPacketAsync(characterEntity.GenerateStat());
        await characterEntity.SendPacketAsync(characterEntity.GenerateStatInfo());
        await characterEntity.SendPacketAsync(characterEntity.GenerateLev(experienceService, jobExperienceService, heroExperienceService, spExperienceService, skillPointService));
        await characterEntity.SendPacketAsync(new MsgiPacket
        {
            Type = MessageType.Default,
            Message = Game18NConstString.HeroLevelIncreased
        });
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

    private static void CloseShop(PlayerComponentBundle characterEntity, Shop shop)
    {
        shop.IsClosed = true;
        if (ReferenceEquals(characterEntity.Shop, shop))
        {
            characterEntity.Shop = null;
        }
    }

    private static async Task SendShopClosedAsync(PlayerComponentBundle characterEntity)
    {
        await characterEntity.MapInstance.SendPacketAsync(characterEntity.GenerateShop(characterEntity.AccountLanguage));
        await characterEntity.MapInstance.SendPacketAsync(characterEntity.GeneratePFlag());

        characterEntity.IsSitting = false;
        await characterEntity.SendPacketAsync(characterEntity.GenerateCond());
        await characterEntity.MapInstance.SendPacketAsync(characterEntity.GenerateRest());
    }

    public static async Task BuyAsync(this PlayerComponentBundle characterEntity, Shop shop, short slot, short amount,
        Microsoft.Extensions.Options.IOptions<NosCore.Core.Configuration.WorldConfiguration> worldConfiguration,
        IItemGenerationService itemProvider, IDignityService dignityService,
        IShellOptionService? shellOptionService = null,
        IDao<IItemInstanceDto?, Guid>? itemInstanceDao = null)
    {
        if (amount <= 0)
        {
            return;
        }

        var item = shop.ShopItems.Values.FirstOrDefault(it => it.Slot == slot);
        if (item == null)
        {
            return;
        }

        var itemPrice = item.Price ?? item.ItemInstance.Item.Price;
        if (itemPrice < 0 || itemPrice > long.MaxValue / amount)
        {
            return;
        }
        var price = itemPrice * amount;

        var itemReputPrice = item.Price == null ? item.ItemInstance.Item.ReputPrice : 0;
        if (itemReputPrice < 0 || itemReputPrice > long.MaxValue / amount)
        {
            return;
        }
        var reputprice = itemReputPrice * amount;

        var percent = shop.OwnerCharacter == null ? dignityService.GetShopPriceMultiplier(characterEntity.DignityIcon,
            characterEntity.MapInstance.IsAct4) : 1;
        if (amount > item.Amount)
        {
            return;
        }

        if ((reputprice == 0) && !await characterEntity.CanPayAsync((long)(price * percent),
                new SMemoiPacket { Type = SMemoType.FailNpc, Message = Game18NConstString.NotEnoughGold5 }))
        {
            return;
        }

        if (reputprice > characterEntity.Reputation)
        {
            await characterEntity.SendPacketAsync(new SMemoiPacket
            {
                Type = SMemoType.FailNpc,
                Message = Game18NConstString.ReputationNotHighEnough
            });
            return;
        }

        if (shop.OwnerCharacter is { } owner)
        {
            await BuyFromPlayerShopAsync(characterEntity, shop, owner, slot, amount, (long)(price * percent), price,
                worldConfiguration, shellOptionService, itemInstanceDao);
            return;
        }

        var bought = item.ItemInstance.Item.Type is NoscorePocketType.Main or NoscorePocketType.Etc
            ? [itemProvider.Create(item.ItemInstance.ItemVNum, amount)]
            : Enumerable.Range(0, amount).Select(_ => itemProvider.Create(item.ItemInstance.ItemVNum, 1)).ToList();
        var inv = characterEntity.InventoryService.AddItemsToPocket(bought
            .Select(it => InventoryItemInstance.Create(it, characterEntity.CharacterId)).ToList());

        if (inv?.Count > 0)
        {
            inv.ForEach(it => it.CharacterId = characterEntity.CharacterId);
            if (reputprice == 0)
            {
                await characterEntity.SpendGoldAsync((long)(price * percent));
            }
            else
            {
                characterEntity.Reputation -= reputprice;
                await characterEntity.SendPacketAsync(characterEntity.GenerateFd());
                await characterEntity.SendPacketAsync(characterEntity.GenerateSayi(SayColorType.Red, Game18NConstString.ReputationReduced,
                    4, reputprice));
            }

            await characterEntity.SendPacketsAsync(inv.Select(invItem => invItem.GeneratePocketChange(invItem.Type.ToPocketType(), invItem.Slot)));
            await characterEntity.SendPacketAsync(new SMemoiPacket
            {
                Type = SMemoType.SuccessNpc,
                Message = Game18NConstString.TradeSuccessfull
            });
        }
        else
        {
            await characterEntity.SendPacketAsync(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.NotEnoughSpace
            });
        }
    }

    private static async Task BuyFromPlayerShopAsync(PlayerComponentBundle buyer, Shop shop, PlayerComponentBundle owner, short slot, short amount,
        long cost, long sellAmount, Microsoft.Extensions.Options.IOptions<NosCore.Core.Configuration.WorldConfiguration> worldConfiguration,
        IShellOptionService? shellOptionService, IDao<IItemInstanceDto?, Guid>? itemInstanceDao)
    {
        if (owner.CharacterId == buyer.CharacterId)
        {
            return;
        }

        IPacket? failure = null;
        var sold = false;
        var closed = false;
        InventoryItemInstance? sellerSlot = null;
        NoscorePocketType sellerType = default;
        short sellerSlotIndex = 0;
        SellListSubPacket? soldLine = null;
        List<InventoryItemInstance>? delivered = null;
        IItemInstance? persisted = null;
        using (await shop.Lock.AcquireAsync())
        {
            var item = shop.ShopItems.Values.FirstOrDefault(it => it.Slot == slot);
            if (shop.IsClosed || item?.ItemInstance == null || amount > item.Amount)
            {
                return;
            }

            if (cost > buyer.Gold)
            {
                failure = new SMemoiPacket { Type = SMemoType.FailNpc, Message = Game18NConstString.NotEnoughGold5 };
            }
            else if (sellAmount + owner.Gold > worldConfiguration.Value.MaxGoldAmount)
            {
                failure = new SMemoiPacket { Type = SMemoType.FailPlayer, Message = Game18NConstString.TradeFailedMaxMoney };
            }
            else if (!owner.InventoryService.TryGetValue(item.ItemInstance.Id, out var live)
                || live.ItemInstance == null || live.ItemInstance.ItemVNum != item.ItemInstance.ItemVNum
                || live.ItemInstance.Amount < amount)
            {
                return;
            }
            else
            {
                // The buyer gets a copy under a new id: an instance id belongs to exactly one inventory.
                var copy = (IItemInstance)live.ItemInstance.Clone();
                copy.Id = Guid.NewGuid();
                copy.Amount = amount;
                if (copy is WearableInstance wearable)
                {
                    // Options are stored per instance id; the copy gets its own rows below.
                    wearable.EquipmentOptions = null;
                    if ((shellOptionService != null) && (itemInstanceDao != null))
                    {
                        var carried = false;
                        try
                        {
                            carried = (await itemInstanceDao.TryInsertOrUpdateAsync(copy) != null)
                                && await shellOptionService.CopyAsync(live.ItemInstance.Id, copy.Id);
                        }
                        catch
                        {
                            _ = await itemInstanceDao.TryDeleteAsync(copy.Id);
                            throw;
                        }

                        if (!carried)
                        {
                            _ = await itemInstanceDao.TryDeleteAsync(copy.Id);
                            return;
                        }

                        persisted = copy;
                    }
                }

                // The owner's bag can change while the copy is written, so the amount is taken only if still held.
                if (!owner.InventoryService.TryConsume(live, amount))
                {
                    if (persisted != null && itemInstanceDao != null)
                    {
                        _ = await itemInstanceDao.TryDeleteAsync(persisted.Id);
                    }

                    return;
                }

                buyer.Gold -= cost;
                var wholeStack = !owner.InventoryService.ContainsKey(live.ItemInstanceId);
                delivered = buyer.InventoryService.AddItemToPocket(
                    InventoryItemInstance.Create(copy, buyer.CharacterId));
                if (delivered is not { Count: > 0 })
                {
                    owner.InventoryService.RestoreConsumed(live, amount);
                    buyer.Gold += cost;
                    if (persisted != null && itemInstanceDao != null)
                    {
                        _ = await itemInstanceDao.TryDeleteAsync(persisted.Id);
                    }

                    failure = new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.NotEnoughSpace };
                }
                else
                {
                    owner.Gold += sellAmount;
                    shop.Sell += sellAmount;
                    item.Amount = (short)((item.Amount ?? 0) - amount);
                    soldLine = new SellListSubPacket { Slot = item.Slot, Amount = amount, SellAmount = item.Amount ?? 0 };
                    if (item.Amount <= 0)
                    {
                        shop.ShopItems.TryRemove(item.Slot, out _);
                    }

                    sellerSlot = wholeStack ? null : live;
                    sellerType = live.Type;
                    sellerSlotIndex = live.Slot;
                    sold = true;
                    if (shop.ShopItems.IsEmpty)
                    {
                        CloseShop(owner, shop);
                        closed = true;
                    }
                }
            }
        }

        if (failure != null)
        {
            await buyer.SendPacketAsync(failure);
            return;
        }

        if (!sold || delivered == null)
        {
            return;
        }

        await owner.SendPacketAsync(sellerSlot.GeneratePocketChange(sellerType.ToPocketType(), sellerSlotIndex));
        await owner.SendPacketAsync(owner.GenerateGold());
        await owner.SendPacketAsync(new SellListPacket { ValueSold = shop.Sell, SellListSubPacket = [soldLine] });
        if (closed)
        {
            await SendShopClosedAsync(owner);
        }
        else
        {
            await buyer.SendPacketAsync(owner.GenerateNInv(shop, 1, 0));
        }

        await buyer.SendPacketsAsync(delivered.Select(invItem => invItem.GeneratePocketChange(invItem.Type.ToPocketType(), invItem.Slot)));
        await buyer.SendPacketAsync(new SMemoiPacket
        {
            Type = SMemoType.SuccessNpc,
            Message = Game18NConstString.TradeSuccessfull
        });
        await buyer.SendPacketAsync(buyer.GenerateGold());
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

    public static async Task ChangeClassAsync(this ClientSession session, CharacterClassType classType,
        IOptions<WorldConfiguration> worldConfiguration,
        IExperienceService experienceService, IJobExperienceService jobExperienceService, IHeroExperienceService heroExperienceService, ISpExperienceService spExperienceService, ISkillPointService skillPointService,
        IItemGenerationService itemProvider, Services.SkillService.ISkillService skillService)
    {
        var character = session.Character;
        var inventoryService = character.InventoryService;
        var characterId = character.CharacterId;
        var mapInstance = character.MapInstance;
        var group = character.Group;

        if (inventoryService.Any(s => s.Value.Type == NoscorePocketType.Wear))
        {
            await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.RemoveEquipment));
            return;
        }

        character = session.Character;
        character.JobLevel = 1;
        character.JobLevelXp = 0;
        await session.SendPacketAsync(new NpInfoPacket());
        await session.SendPacketAsync(new PclearPacket());

        if (classType == CharacterClassType.Adventurer)
        {
            character = session.Character;
            var currentHairStyle = character.HairStyle;
            character.HairStyle = currentHairStyle > HairStyleType.HairStyleB ? 0 : currentHairStyle;
        }

        character = session.Character;
        character.Class = classType;
        character.Hp = character.MaxHp;
        character.Mp = character.MaxMp;

        // The old class's skills are no longer usable and the new one's are not there yet:
        // without this you change job and keep the previous bar, full of icons the client
        // refuses to cast because they do not belong to the class.
        character.Skills.Clear();

        // Emptying the list is not enough - the rows behind it survive, and the next login loads
        // them straight back on top of the new class's. LearnClassSkillsAsync then grants what
        // the job level allows, and the change has just put that back to 1, so it starts from
        // the first skill.
        await skillService.ForgetUnlearnableSkillsAsync(character);
        await skillService.LearnClassSkillsAsync(character);

        var itemsToAdd = worldConfiguration.Value.BasicEquipments.TryGetValue(classType.ToString(), out var byOrigin)
            && byOrigin.TryGetValue(StarterOrigin.CreateAndUpgrade, out var pack)
            ? pack
            : new List<BasicEquipment>();

        foreach (var itemToAdd in itemsToAdd)
        {
            var inv = inventoryService.AddItemToPocket(
                InventoryItemInstance.Create(itemProvider.Create(itemToAdd.VNum, itemToAdd.Amount), characterId),
                itemToAdd.NoscorePocketType);
            if (inv != null)
            {
                await session.SendPacketsAsync(
                    inv.Select(invItem => invItem.GeneratePocketChange(invItem.Type.ToPocketType(), invItem.Slot)));
            }
        }

        character = session.Character;
        var titPacket = character.GenerateTit();
        var statPacket = character.GenerateStat();
        var eqPacket = character.GenerateEq();
        var effPacket8 = character.GenerateEff(8);
        var condPacket = character.GenerateCond();
        var levPacket = character.GenerateLev(experienceService, jobExperienceService, heroExperienceService, spExperienceService, skillPointService);
        var cmodePacket = character.GenerateCMode();
        var msgiPacket = new MsgiPacket
        {
            Type = MessageType.Default,
            Message = Game18NConstString.ClassChanged
        };

        await session.SendPacketAsync(titPacket);
        await session.SendPacketAsync(statPacket);
        await mapInstance.SendPacketAsync(eqPacket);
        await mapInstance.SendPacketAsync(effPacket8);
        await session.SendPacketAsync(condPacket);
        await session.SendPacketAsync(levPacket);
        await session.SendPacketAsync(cmodePacket);
        await session.SendPacketAsync(msgiPacket);

        character = session.Character;
        character.QuicklistEntries = new List<QuicklistEntryDto>
        {
            new()
            {
                Id = Guid.NewGuid(),
                CharacterId = characterId,
                QuickListIndex = 0,
                Slot = 9,
                Type = 1,
                IconType = 3,
                IconVNum = 1
            }
        };

        character = session.Character;
        var channelId = session.ConnectedChannel.Id;
        var inPacket = character.GenerateIn("");
        var pidxPacket = group.GeneratePidx(character);
        var effPacket6 = character.GenerateEff(6);
        var effPacket198 = character.GenerateEff(198);

        await mapInstance.SendPacketAsync(inPacket, new EveryoneBut(channelId));
        await mapInstance.SendPacketAsync(pidxPacket);
        await mapInstance.SendPacketAsync(effPacket6);
        await mapInstance.SendPacketAsync(effPacket198);
    }
}
