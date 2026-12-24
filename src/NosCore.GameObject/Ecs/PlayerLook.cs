//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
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

    // What someone who starts seeing the player is sent. A hidden player is flagged so that nobody draws them, and
    // their family badge and effects wait until they are revealed.
    public IEnumerable<IPacket> Introduce(Instant now, bool fromAnotherMap = false)
    {
        yield return player.GenerateIn(fromAnotherMap);
        if (player.Camouflage != CamouflageType.Shown)
        {
            yield return player.GenerateInvisible();
        }

        if (player.Invisible)
        {
            yield break;
        }

        foreach (var packet in OnceVisible(now))
        {
            yield return packet;
        }
    }

    public IEnumerable<IPacket> OnceVisible(Instant now) =>
        [player.GenerateGidx(), .. player.GenerateLastingEffects(now), .. player.GenerateShadows(now)];
}
