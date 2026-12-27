//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Movement;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // What a client draws of the players and creatures around it after the packets it received, one value for each thing
    // that can be seen of them. An `in` draws its subject afresh, so whatever is not said again after it is gone.
    public sealed class MapView
    {
        private const byte AnyDirection = byte.MaxValue;

        private readonly Dictionary<(VisualType Type, long Id), Dictionary<string, object?>> _seen = new();

        private MapView()
        {
        }

        public static MapView Of(IEnumerable<IPacket> received)
        {
            var view = new MapView();
            foreach (var packet in received)
            {
                view.Show(packet);
            }

            return view;
        }

        // A player with the mates that belong to them.
        public IReadOnlyDictionary<string, object?> Of(long characterId) => _seen
            .Where(entity => entity.Key == (VisualType.Player, characterId) || Equals(entity.Value.GetValueOrDefault("Owner"), characterId))
            .SelectMany(entity => entity.Value.Select(value => (Name: entity.Key.Type == VisualType.Player ? value.Key : $"mate {entity.Key.Id} {value.Key}", value.Value)))
            .Where(value => value.Value is not (null or false))
            .ToDictionary(value => value.Name, value => value.Value);

        public IEnumerable<long> MatesOf(long characterId) =>
            _seen.Where(entity => Equals(entity.Value.GetValueOrDefault("Owner"), characterId)).Select(entity => entity.Key.Id);

        public bool Sees(long characterId) => _seen.ContainsKey((VisualType.Player, characterId));

        public IReadOnlyList<long> Players => _seen.Keys.Where(key => key.Type == VisualType.Player).Select(key => key.Id).ToList();

        // Where someone who watched all along sees a player otherwise than someone who came later.
        public IReadOnlyList<string> DifferencesFrom(MapView newcomer, long characterId)
        {
            var watched = Drawn(Of(characterId));
            var met = Drawn(newcomer.Of(characterId));
            return watched.Keys.Union(met.Keys).Order()
                .Where(name => !Equals(watched.GetValueOrDefault(name), met.GetValueOrDefault(name))
                    && watched.GetValueOrDefault(name) is not AnyDirection && met.GetValueOrDefault(name) is not AnyDirection)
                .Select(name => $"{name}: {watched.GetValueOrDefault(name) ?? "nothing"} while watching, {met.GetValueOrDefault(name) ?? "nothing"} on arriving")
                .ToList();
        }

        private static bool DrawnOn(string name) => name.StartsWith("Effect") || name is "Shadows" or "Shop";

        // Nobody sees what a hidden player bears; a newcomer is told of it once they are revealed.
        private static Dictionary<string, object?> Drawn(IReadOnlyDictionary<string, object?> seen) => seen
            .Where(value => !seen.ContainsKey("Camouflage") || !DrawnOn(value.Key))
            .ToDictionary(value => value.Key, value => value.Value);

        private void Show(IPacket packet)
        {
            switch (packet)
            {
                case CMapPacket or MapOutPacket:
                    _seen.Clear();
                    break;
                case InPacket { VisualType: VisualType.Player or VisualType.Npc or VisualType.Monster } entity:
                    // Drawn again, an entity keeps what was drawn on it from other packets.
                    var drawn = Drawn(entity);
                    foreach (var (name, value) in _seen.GetValueOrDefault((entity.VisualType, entity.VisualId), []).Where(earlier => DrawnOn(earlier.Key)))
                    {
                        drawn[name] = value;
                    }

                    _seen[(entity.VisualType, entity.VisualId)] = drawn;
                    break;
                case OutPacket gone:
                    _seen.Remove((gone.VisualType, gone.VisualId));
                    break;
                case EqPacket gear:
                    Change(VisualType.Player, gear.VisualId, seen =>
                    {
                        seen["Authority"] = (byte)gear.Visibility;
                        seen["Gender"] = gear.Gender;
                        seen["HairStyle"] = gear.HairStyle;
                        seen["HairColor"] = gear.Haircolor;
                        seen["Class"] = gear.ClassType;
                        seen["Size"] = gear.Size;
                        Wear(seen, gear.EqSubPacket, gear.WeaponUpgradeRarePacket, gear.ArmorUpgradeRarePacket);
                    });
                    break;
                case CModePacket form:
                    Change(form.VisualType, form.VisualId, seen =>
                    {
                        seen["Morph"] = Number(form.Morph);
                        seen["MorphUpgrade"] = Number(form.MorphUpgrade);
                        seen["MorphDesign"] = Number(form.MorphDesign);
                        seen["Size"] = form.Size ?? seen.GetValueOrDefault("Size");
                    });
                    break;
                case PairyPacket fairy:
                    Change(fairy.VisualType, fairy.VisualId, seen =>
                    {
                        seen["Fairy"] = Number(fairy.FairyMoveType);
                        seen["FairyElement"] = Number((int)fairy.Element);
                        seen["FairyMorph"] = Number(fairy.Morph);
                    });
                    break;
                case ClPacket hiding:
                    Change(VisualType.Player, hiding.VisualId, seen =>
                    {
                        seen["Camouflage"] = hiding.Camouflage == CamouflageType.Shown ? null : hiding.Camouflage;
                        seen["Invisible"] = hiding.Invisible;
                    });
                    break;
                case GidxPacket badge:
                    Change(badge.VisualType, badge.VisualId, seen => Join(seen, badge.FamilyId, badge.FamilyRank, badge.FamilyName, badge.FamilyLevel));
                    break;
                case TitleInfoPacket titles:
                    Change(titles.VisualType, titles.VisualId, seen => seen["Title"] = Number(titles.VisibleTitle));
                    break;
                case CharScPacket size:
                    Change(size.VisualType, size.VisualId, seen => seen["Size"] = size.Size);
                    break;
                case MinipetPacket minipet:
                    Change(minipet.VisualType, minipet.VisualId, seen => seen["MiniPet"] = Item(minipet.MiniPetVNum));
                    break;
                case RestPacket rest:
                    Change(rest.VisualType, rest.VisualId, seen => seen["Sitting"] = rest.IsSitting);
                    break;
                case DirPacket turn:
                    Change(turn.VisualType, turn.VisualId, seen => seen["Direction"] = turn.Direction);
                    break;
                case ShopPacket sign:
                    Change(sign.VisualType, sign.VisualId, seen => seen["Shop"] = sign.IsOpen ? $"{sign.MenuType} {sign.ShopType} {sign.Name}" : null);
                    break;
                case BfePacket effect:
                    Change(effect.VisualType, effect.VisualId, seen => seen[$"Effect of card {effect.CardId}"] = effect.RemainingTime != 0);
                    break;
                case GuriPacket { Type: GuriPacketType.Shadow } shadow:
                    // Read back, the optional SecondArgument takes the entity id and the values move up one place.
                    Change((VisualType)shadow.Argument, shadow.SecondArgument ?? 0, seen => seen["Shadows"] = shadow.EntityId == 0 ? null : shadow.EntityId);
                    break;
                case MovePacket step:
                    Change(step.VisualType, step.VisualEntityId, seen =>
                    {
                        seen["Position"] = (step.MapX, step.MapY);
                        // A client turns whoever walks to face the way they go, which it is not told.
                        seen["Direction"] = AnyDirection;
                    });
                    break;
                case TpPacket jump:
                    Change(jump.VisualType, jump.VisualId, seen => seen["Position"] = (jump.X, jump.Y));
                    break;
                case GuriForcedMovePacket slide:
                    Change(slide.VisualType, slide.VisualId, seen => seen["Position"] = (slide.X, slide.Y));
                    break;
                case ServerComplPacket compliments:
                    Change(VisualType.Player, compliments.VisualId, seen => seen["Compliment"] = (short)compliments.Compliment);
                    break;
                case PidxPacket party:
                    foreach (var member in (party.SubPackets ?? []).OfType<PidxSubPacket>())
                    {
                        Change(VisualType.Player, member.VisualId, seen => seen["Party"] = Party(party.GroupId));
                    }

                    break;
            }
        }

        private static Dictionary<string, object?> Drawn(InPacket entity)
        {
            var seen = new Dictionary<string, object?>
            {
                ["Name"] = entity.Name ?? entity.InNonPlayerSubPacket?.Name,
                ["Position"] = (entity.PositionX, entity.PositionY),
                ["Direction"] = entity.Direction,
            };
            if (entity.InNonPlayerSubPacket is { } creature)
            {
                seen["Owner"] = creature.Owner;
                seen["Sitting"] = creature.IsSitting;
                seen["Morph"] = creature.Morph;
                seen["Title"] = creature.Title;
                seen["Faction"] = creature.Faction;
                seen["Skills"] = (creature.Skill1, creature.Skill2, creature.Skill3);
            }

            if (entity.InCharacterSubPacket is { } player)
            {
                seen["Authority"] = (byte)player.Authority;
                seen["Gender"] = player.Gender;
                seen["HairStyle"] = player.HairStyle;
                seen["HairColor"] = player.HairColor;
                seen["Class"] = player.Class;
                Wear(seen, player.Equipment, player.WeaponUpgradeRareSubPacket, player.ArmorUpgradeRareSubPacket);
                seen["Sitting"] = player.IsSitting;
                seen["Party"] = Party(player.GroupId);
                seen["Fairy"] = Number(player.Fairy);
                seen["FairyElement"] = Number(player.FairyElement);
                seen["FairyMorph"] = Number(player.FairyMorph);
                seen["Morph"] = Number(player.Morph);
                seen["MorphUpgrade"] = Number(player.MorphUpgrade);
                seen["MorphDesign"] = Number(player.MorphUpgrade2);
                Join(seen, player.FamilySubPacket?.FamilyId, player.FamilySubPacket?.FamilyRank, player.FamilyName, player.FamilyLevel);
                seen["Icon"] = player.ReputIco;
                seen["Invisible"] = player.Invisible;
                seen["Faction"] = player.Faction;
                seen["Compliment"] = player.Compliment;
                seen["Size"] = player.Size;
                seen["Title"] = Number(player.Title);
            }

            return seen;
        }

        private static void Wear(Dictionary<string, object?> seen, InEquipmentSubPacket? gear, UpgradeRareSubPacket? weapon, UpgradeRareSubPacket? armor)
        {
            seen["Hat"] = Item(gear?.Hat);
            seen["Armor"] = Item(gear?.Armor);
            seen["MainWeapon"] = Item(gear?.MainWeapon);
            seen["SecondaryWeapon"] = Item(gear?.SecondaryWeapon);
            seen["Mask"] = Item(gear?.Mask);
            seen["FairyItem"] = Item(gear?.Fairy);
            seen["CostumeSuit"] = Item(gear?.CostumeSuit);
            seen["CostumeHat"] = Item(gear?.CostumeHat);
            seen["WeaponSkin"] = Item(gear?.WeaponSkin);
            seen["WingSkin"] = Item(gear?.WingSkin);
            seen["MiniPet"] = Item(gear?.MiniPet);
            seen["WeaponGrade"] = (weapon?.Upgrade, weapon?.Rare);
            seen["ArmorGrade"] = (armor?.Upgrade, armor?.Rare);
        }

        private static void Join(Dictionary<string, object?> seen, long? familyId, Game18NConstString? rank, string? name, byte level)
        {
            var hasFamily = familyId is > 0;
            seen["Family"] = hasFamily ? (familyId, rank, name, level) : null;
        }

        private void Change(VisualType type, long id, Action<Dictionary<string, object?>> change)
        {
            // Who has not been drawn has nothing to change.
            if (_seen.TryGetValue((type, id), out var seen))
            {
                change(seen);
            }
        }

        private static object? Number(int value) => value == 0 ? null : value;

        private static object? Item(short? vnum) => vnum is null or <= 0 ? null : vnum;

        private static object? Party(long? groupId) => groupId is null or <= 0 ? null : groupId;
    }
}
