using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Attributes;
using NosCore.GameObject.Ecs.Components;
using NosCore.Packets.Interfaces;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.Data.Enumerations.Buff;
using System.Threading.Tasks;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Quicklist;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Ecs.Lifecycles;

namespace NosCore.GameObject.Ecs;

[ComponentBundle(
    typeof(EntityIdentityComponent),
    typeof(HealthComponent),
    typeof(ManaComponent),
    typeof(PositionComponent),
    typeof(VisualComponent),
    typeof(AppearanceComponent),
    typeof(ExperienceComponent),
    typeof(GoldComponent),
    typeof(ReputationComponent),
    typeof(SpComponent),
    typeof(NameComponent),
    typeof(CombatComponent),
    typeof(BuffStateComponent),
    typeof(EffectComponent),
    typeof(PlayerComponent),
    typeof(PlayerFlagsComponent),
    typeof(TimingComponent),
    typeof(SpeedComponent),
    typeof(PlayerStateComponent),
    typeof(PlayerNetworkComponent),
    typeof(PlayerContextComponent),
    typeof(PlayerInventoryComponent),
    typeof(PlayerSocialComponent),
    typeof(PlayerMatesComponent),
    typeof(DigestionComponent),
    typeof(ExtraVitalsComponent),
    typeof(PendingDelayComponent),
    typeof(WalkAllowanceComponent),
    typeof(WalkTrailComponent),
    typeof(NpcDialogComponent),
    typeof(ListedTargetsComponent),
    typeof(MinigameSessionComponent),
    typeof(HitListComponent),
    typeof(WayHomeComponent),
    typeof(RunVisitComponent),
    typeof(SkillResetComponent),
    typeof(FactionComponent),
    typeof(SkillComboComponent),
    typeof(WarehouseWindowComponent),
    typeof(ChargeComponent),
    typeof(FishingComponent),
    typeof(StoredDamageComponent),
    typeof(FalconComponent),
    typeof(FollowUpSkillComponent),
    typeof(CardOfferComponent),
    typeof(SunWolfOwnerComponent),
    typeof(SunWolfComponent),
    typeof(SpecialistGaugeComponent),
    typeof(TeleportMarkComponent),
    typeof(EnergyFieldSearchComponent),
    typeof(EntityLocationComponent),
    typeof(Act4RecordComponent),
    typeof(GlacernonStayComponent),
    typeof(LandOfLifeTimeComponent),
    typeof(ArenaRecordComponent),
    typeof(RaidRecordComponent),
    typeof(ArenaScoreComponent),
    typeof(MateSlotsComponent),
    typeof(CharacterRecordComponent),
    typeof(CoupleEffectComponent),
    typeof(RaidTeamMarkComponent)
)]
[RowMapping(typeof(CharacterDto))]
[RowColumn(nameof(CharacterDto.HeroXp), nameof(HeroLevelXp))]
[RowColumn(nameof(CharacterDto.Reput), nameof(Reputation))]
public readonly partial struct PlayerComponentBundle : IAliveEntity
{
    private const int FishLogRows = 100;
    private const byte FishTitleEntryType = 2;


    public HomeCell Home
    {
        get
        {
            WayHomeComponent way = this;
            if (way.HeadedTo is { } destination)
            {
                return destination;
            }

            if (MapInstance is not { Kind.IsOpenWorld: true } map)
            {
                return way.EnteredFrom;
            }

            PositionComponent position = this;
            return new HomeCell(map.Map.MapId, position.PositionX, position.PositionY);
        }
    }

    public short MapId => Home.MapId;
    public short MapX => Home.X;
    public short MapY => Home.Y;

    public LifeState Life => IsAlive ? LifeState.Alive : DownState;

    public bool InExchange => Occupation == OccupationState.Trading;
    public bool InShop => Occupation == OccupationState.KeepingShop;
    public bool InExchangeOrShop => Occupation != OccupationState.Free;

    public int GaugeTokens => GaugePoints / SpecialistGaugeComponent.PointsPerToken;

    // The bits of the mouse aim lock and of the two mate revivals are set while the option is off.
    public double StatOption
    {
        get
        {
            var player = this;
            return Enum.GetValues<GopPacketType>()
                .Where(option => player.GetOption(option) != IsStatBitSetWhileOff(option))
                .Sum(option => 1 << StatOptionBit(option));
        }
    }

    private static bool IsStatBitSetWhileOff(GopPacketType option) => option is GopPacketType.PetAutoRelive
        or GopPacketType.PartnerAutoRelive or GopPacketType.MouseAimLock;

    private static int StatOptionBit(GopPacketType option) => option switch
    {
        GopPacketType.PetAutoRelive => 6,
        GopPacketType.PartnerAutoRelive => 7,
        GopPacketType.GroupSharing => 5,
        >= GopPacketType.ToggleCooldown => (int)option + 1,
        _ => (int)option - 1,
    };

    public RegionType AccountLanguage => Account.Language;

    // IVisualEntity - VisualId and VisualType are generated
    public short VNum => 0;

    public short Race => (short)Class;

    public Guid? CurrentScriptId => Script?.Id;

    public bool HasLeft
    {
        get
        {
            var (entity, world) = At;
            return world != null && !world.IsAlive(entity);
        }
    }

    public ReputationType ReputIcon => Ladders.FromReputation(CharacterId, Reputation);
    public DignityType DignityIcon => Ladders.FromDignity(Dignity);

    // The icon slot carries one of the two ladders: the reputation icon while dignity is
    // untouched, and the negated dignity icon once it drops into a penalty band.
    public ExtendedReputationType ShownIcon => DignityIcon == DignityType.Default
        ? (ExtendedReputationType)ReputIcon
        : (ExtendedReputationType)(-(int)DignityIcon);

    public int ReputIconValue => (int)ReputIcon;

    public StaticBonusDto? BazaarMedal => StaticBonusList.FirstOrDefault(s =>
        s.StaticBonusType is StaticBonusType.BazaarMedalGold or StaticBonusType.BazaarMedalSilver);

    public bool HasBankVip => StaticBonusList.Any(s => s.StaticBonusType == StaticBonusType.CuarryBankVip);

    public bool HasFamilyExperienceBooster =>
        StaticBonusList.Any(s => s.StaticBonusType == StaticBonusType.FamilyExperienceBooster);

    public short VisibleTitle => Titles.FirstOrDefault(s => s.Visible)?.TitleType ?? 0;

    public bool UseSp => Form is FormState.Specialist or FormState.RidingAsSpecialist;
    public bool IsVehicled => Form is FormState.Riding or FormState.RidingAsSpecialist;
    public bool InMonsterForm => Form == FormState.Monster;

    public bool IsSealed => Life == LifeState.Sealed;

    // A mount, a costume scroll's monster or a seal replaces the sprite just as a specialist card does.
    public int ShownMorph => InMonsterForm || IsSealed ? MonsterMorph
        : IsVehicled ? Morph
        : !UseSp ? 0
        : SpecialistStance.LookOf(BorneLines) ?? Morph;

    public SpecialistStance? Stance => SpecialistStance.HeldBy(BorneLines);

    private List<BCardDto> BorneLines => this.BuffState()?.Values.SelectMany(buff => buff.BCards).ToList() ?? [];

    public PlayerLook Look => new(this);

    public WearableInstance? WornFairy => Worn(EquipmentType.Fairy) as WearableInstance;

    public short WingSkinMorph => Worn(EquipmentType.WingSkin)?.Item.Morph ?? 0;

    // A worn wig is drawn in its own colour instead of the hair's.
    public HairColorType ShownHairColor
    {
        get
        {
            var hat = Inventory.LoadBySlotAndType(EquipmentType.Hat, NoscorePocketType.Wear);
            return hat?.ItemInstance.Item.IsColored == true ? (HairColorType)hat.ItemInstance.Design : HairColor;
        }
    }

    public ClPacket GenerateInvisible() => new()
    {
        VisualId = VisualId,
        Camouflage = Camouflage,
        Invisible = Invisible
    };

    public MinipetPacket GenerateMinipet() => new()
    {
        VisualType = VisualType,
        VisualId = VisualId,
        MiniPetVNum = WornVNum(EquipmentType.MiniPet)
    };

    public InEquipmentSubPacket GetEquipmentSubPacket() => new()
    {
        Armor = WornVNum(EquipmentType.Armor),
        CostumeHat = Worn(EquipmentType.CostumeHat)?.LookVNum(),
        CostumeSuit = Worn(EquipmentType.CostumeSuit)?.LookVNum(),
        Fairy = WornVNum(EquipmentType.Fairy),
        Hat = WornVNum(EquipmentType.Hat),
        MainWeapon = WornVNum(EquipmentType.MainWeapon),
        Mask = WornVNum(EquipmentType.Mask),
        SecondaryWeapon = WornVNum(EquipmentType.SecondaryWeapon),
        WeaponSkin = WornVNum(EquipmentType.WeaponSkin),
        WingSkin = WornVNum(EquipmentType.WingSkin),
        MiniPet = WornVNum(EquipmentType.MiniPet)
    };

    public FsPacket GenerateFaction() => new() { Faction = Faction };

    public StatPacket GenerateStat() => new()
    {
        Hp = Hp,
        HpMaximum = MaxHp,
        Mp = Mp,
        MpMaximum = MaxMp,
        Unknown = 0,
        Option = StatOption
    };

    public GoldPacket GenerateGold() => new() { Gold = Gold };

    public FdPacket GenerateFd() => new()
    {
        Reput = Reputation,
        ReputIcon = ReputIcon,
        Dignity = Dignity,
        DignityIcon = DignityIcon
    };

    public TitleInfoPacket GenerateTitInfo() => new()
    {
        VisualId = VisualId,
        EffectiveTitle = Titles.FirstOrDefault(s => s.Active)?.TitleType ?? 0,
        VisualType = VisualType.Player,
        VisibleTitle = VisibleTitle
    };

    public TitlePacket GenerateTitle()
    {
        var data = Titles.Select(s => new TitleSubPacket
        {
            TitleId = TitlePacketId(s.TitleType),
            TitleStatus = (byte)((s.Visible ? 2 : 0) + (s.Active ? 4 : 0) + 1)
        }).ToList() as List<TitleSubPacket?>;
        return new TitlePacket
        {
            Data = data.Any() ? data : null
        };
    }

    // The client numbers titles 0-199 from item 9300 and 200 onwards from item 13000.
    public static short TitlePacketId(short titleVNum) =>
        (short)(titleVNum >= 13000 ? titleVNum - 13000 + 200 : titleVNum - 9300);

    public TitPacket GenerateTit() => new()
    {
        ClassType = Enum.Parse<Game18NConstString>(Class.ToString()),
        Name = Name
    };

    // The fish log (the client's encyclopedia of fish) filled at game start: one row per fish, by the
    // fish item's first DATA value, then the shown title and the title in effect, as titinfo has them.
    public FishPacket GenerateFishLog()
    {
        var titles = GenerateTitInfo();
        var caught = CaughtFish?.Values.ToDictionary(fish => (int)fish.LogIndex) ?? [];
        return new FishPacket
        {
            Type = FishPacketType.Login,
            Rows = Enumerable.Range(0, FishLogRows).Select(index => new FishLogRowSubPacket
            {
                Index = (short)index,
                A = caught.GetValueOrDefault(index)?.Amount ?? 0,
                B = caught.GetValueOrDefault(index)?.BiggestSize ?? 0,
            }).ToList(),
            TitleEntryType = FishTitleEntryType,
            Title = new FishTitleSubPacket { ShownTitleVNum = titles.VisibleTitle, EffectiveTitleVNum = titles.EffectiveTitle }
        };
    }

    // A skin changes the look, not the specialist, so the worn card's own morph keys its quicklist.
    public short QuicklistMorph =>
        !UseSp ? (short)0
        : Worn(EquipmentType.Sp)?.Item.Morph ?? Morph;

    public bool GetOption(GopPacketType option) => option switch
    {
        GopPacketType.ExchangeBlocked => ExchangeBlocked,
        GopPacketType.FriendRequestBlocked => FriendRequestBlocked,
        GopPacketType.FamilyRequestBlocked => FamilyRequestBlocked,
        GopPacketType.WhisperBlocked => WhisperBlocked,
        GopPacketType.GroupRequestBlocked => GroupRequestBlocked,
        GopPacketType.PetAutoRelive => PetAutoRelive,
        GopPacketType.PartnerAutoRelive => PartnerAutoRelive,
        GopPacketType.GroupSharing => GroupSharing,
        GopPacketType.MouseAimLock => MouseAimLock,
        GopPacketType.HeroChatBlocked => HeroChatBlocked,
        GopPacketType.QuickGetUp => QuickGetUp,
        GopPacketType.EmoticonsBlocked => EmoticonsBlocked,
        GopPacketType.HpBlocked => HpBlocked,
        GopPacketType.BuffBlocked => BuffBlocked,
        GopPacketType.MinilandInviteBlocked => MinilandInviteBlocked,
        GopPacketType.HatInVisible => HatInvisible,
        GopPacketType.LockInterface => LockInterface,
        GopPacketType.ToggleCooldown => ToggleCooldown,
        GopPacketType.ToggleHp => ToggleHp,
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null)
    };

    public bool HasDoneRequiredQuest(QuestDto quest)
    {
        var quests = Quests;
        return quest.RequiredQuestId is not { } required
            || quests.Values.Any(q => q.QuestId == required && q.CompletedOn != null);
    }

    public IEnumerable<QSlotPacket> GenerateQuicklist()
    {
        var morph = QuicklistMorph;
        var entries = QuicklistEntries;
        var pktQs = new QSlotPacket[2];
        for (var i = 0; i < pktQs.Length; i++)
        {
            var subpacket = new List<QsetClientSubPacket?>();
            for (var j = 0; j < 30; j++)
            {
                var qi = entries.FirstOrDefault(n =>
                    (n.QuickListIndex == i) && (n.Slot == j) && (n.Morph == morph));

                subpacket.Add(qi == null
                    ? new QsetClientSubPacket { Type = QSetType.Reset }
                    : new QsetClientSubPacket
                    {
                        Type = (QSetType)qi.Type,
                        OriginQuickList = qi.IconType,
                        OriginQuickListSlot = qi.IconVNum
                    });
            }

            pktQs[i] = new QSlotPacket
            {
                Slot = i,
                Data = subpacket
            };
        }

        return pktQs;
    }

    private IItemInstance? Worn(EquipmentType slot) =>
        Inventory.LoadBySlotAndType(slot, NoscorePocketType.Wear)?.ItemInstance;

    private short? WornVNum(EquipmentType slot) => Worn(slot)?.ItemVNum;

    public Task SendPacketAsync(IPacket? packet)
    {
        return LiveSender?.SendPacketAsync(packet) ?? Task.CompletedTask;
    }

    public Task SendPacketsAsync(IEnumerable<IPacket?> packets)
    {
        return LiveSender?.SendPacketsAsync(packets) ?? Task.CompletedTask;
    }

    // A player found just before their entity was taken down has nobody left to send to.
    private IPacketSender? LiveSender => At is var (entity, world) ? world.TryGetComponent<PlayerNetworkComponent>(entity)?.Sender : null;
}
