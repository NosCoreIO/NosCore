//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Networking;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Ecs;

// How a player looks to everyone, themselves included. Each packet that shows any part of it takes that part from
// here, so a player who changes in front of someone and one who is met afterwards look the same.
public readonly struct PlayerLook(PlayerComponentBundle player)
{
    private const short StaffCompliment = 500;

    private readonly WearableInstance? _fairy = player.WornFairy;

    // Packet traces show a leopard without its upgrade, unlike a bear.
    private bool ShowsSpecialist => player.UseSp && !player.IsSealed && player.Stance != SpecialistStance.Leopard;

    public string Name => player.NamePrefix + player.Name;

    public GenderType Gender => player.Gender;

    public HairStyleType HairStyle => player.HairStyle;

    public HairColorType HairColor => player.ShownHairColor;

    public HairColorType OwnHairColor => player.HatInvisible ? player.HairColor : HairColor;

    public CharacterClassType Class => player.Class;

    public InEquipmentSubPacket Equipment => player.GetEquipmentSubPacket();

    public UpgradeRareSubPacket Weapon => player.GetWeaponUpgradeRareSubPacket();

    public UpgradeRareSubPacket Armor => player.GetArmorUpgradeRareSubPacket();

    public byte Size => player.Size;

    public int Morph => player.ShownMorph;

    public byte MorphUpgrade => ShowsSpecialist ? player.MorphUpgrade : (byte)0;

    public short MorphDesign => ShowsSpecialist ? player.MorphDesign : (short)0;

    public short WingSkinMorph => player.WingSkinMorph;

    public int FairyMoveType => _fairy == null ? 0 : 4;

    public ElementType FairyElement => _fairy?.Item.Element ?? ElementType.Neutral;

    public int FairyElementRate => (_fairy?.ElementRate ?? 0) + (_fairy?.Item.ElementRate ?? 0);

    public int ShownFairyElementRate => _fairy == null ? 0 : Math.Max(0, FairyElementRate + player.FairyElementFromCards());

    public int FairyMorph => _fairy == null ? 0 : _fairy.Item.Morph + (player.HasFairyBooster() ? 5 : 0);

    // The client reads the authority as flags: GameMaster's bit makes a name a staff one, and Root's number lacks it.
    public AuthorityType Authority =>
        player.Authority >= AuthorityType.GameMaster ? AuthorityType.GameMaster : AuthorityType.User;

    public ExtendedReputationType Icon => player.ShownIcon;

    public short Compliment => player.Authority >= AuthorityType.Moderator ? StaffCompliment : (short)player.Compliment;

    public bool Invisible => player.Invisible;

    // A raid team has its own marks and never shows as a party.
    private long? PartyId => player.Group is { Type: GroupType.Group, Count: > 1 } party ? party.GroupId : null;

    // What someone who starts seeing the player is sent. A hidden player is flagged so that nobody draws them, and
    // their family badge, effects and shop wait until they are revealed.
    public IEnumerable<IPacket> Introduce(Instant now, bool withoutSummonCircle = false) =>
        [.. Appear(withoutSummonCircle), .. player.Invisible ? [] : OnceVisible(now)];

    public IEnumerable<IPacket> OnceVisible(Instant now) =>
        [player.GenerateGidx(), .. player.GenerateMarks(now), .. player.GenerateShopSign()];

    // For what only an `in` carries, to everyone else who already sees the player. Their clients keep what was drawn on
    // the player before, and play the summon circle unless told not to.
    public Task ShowAgainAsync() => player is { MapInstance: { } map, Channel: { } channel }
        ? map.SendPacketsAsync(Appear(withoutSummonCircle: true), new EveryoneBut(channel.Id))
        : Task.CompletedTask;

    private IEnumerable<IPacket> Appear(bool withoutSummonCircle) => player.Camouflage == CamouflageType.Shown
        ? [Draw(withoutSummonCircle)]
        : [Draw(withoutSummonCircle), player.GenerateInvisible()];

    private InPacket Draw(bool withoutSummonCircle)
    {
        return new InPacket
        {
            VisualType = VisualType.Player,
            Name = Name,
            VisualId = player.VisualId,
            PositionX = player.PositionX,
            PositionY = player.PositionY,
            Direction = player.Direction,
            InCharacterSubPacket = new InCharacterSubPacket
            {
                Authority = Authority,
                Gender = Gender,
                HairStyle = HairStyle,
                HairColor = HairColor,
                Class = Class,
                Equipment = Equipment,
                InAliveSubPacket = new InAliveSubPacket
                {
                    Hp = player.MaxHp > 0 ? (int)(player.Hp / (float)player.MaxHp * 100) : 100,
                    Mp = player.MaxMp > 0 ? (int)(player.Mp / (float)player.MaxMp * 100) : 100
                },
                IsSitting = player.IsSitting,
                GroupId = PartyId,
                Fairy = (byte)FairyMoveType,
                FairyElement = (byte)FairyElement,
                FairyBooster = false,
                FairyMorph = (byte)FairyMorph,
                HideSummonCircle = withoutSummonCircle,
                Morph = Morph,
                WeaponUpgradeRareSubPacket = Weapon,
                ArmorUpgradeRareSubPacket = Armor,
                FamilySubPacket = player.Family is { } family
                    ? new FamilySubPacket { FamilyId = family.FamilyId, FamilyRank = player.FamilyRank() }
                    : null,
                FamilyName = player.Family?.Name,
                ReputIco = (short)Icon,
                Invisible = Invisible,
                MorphUpgrade = MorphUpgrade,
                Faction = player.ShownFaction(player.Faction),
                MorphUpgrade2 = (byte)MorphDesign,
                Level = player.Level,
                FamilyLevel = player.Family?.FamilyLevel ?? 0,
                FamilyIcons = new List<byte> { 0, 0, 0 },
                ArenaWinner = false,
                Compliment = Compliment,
                Size = Size,
                HeroLevel = player.HeroLevel,
                Title = player.VisibleTitle
            }
        };
    }
}
