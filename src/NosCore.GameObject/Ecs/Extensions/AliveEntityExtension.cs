//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Packets;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Movement;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Ecs.Extensions
{
    public static class AliveEntityExtension
    {
        public static Task ChangeDirAsync(this IAliveEntity aliveEntity, byte direction)
        {
            aliveEntity.Direction = direction;
            return aliveEntity.MapInstance.SendPacketAsync(
                aliveEntity.GenerateChangeDir());
        }

        public static DirPacket GenerateChangeDir(this IAliveEntity namedEntity)
        {
            return new DirPacket
            {
                VisualType = namedEntity.VisualType,
                VisualId = namedEntity.VisualId,
                Direction = namedEntity.Direction
            };
        }

        public static RequestNpcPacket GenerateNpcReq(this IAliveEntity namedEntity, long dialog)
        {
            return new RequestNpcPacket
            {
                Type = namedEntity.VisualType,
                TargetId = namedEntity.VisualId,
                Data = dialog
            };
        }

        public static PinitSubPacket GenerateSubPinit(this PlayerComponentBundle player, int groupPosition)
        {
            return new PinitSubPacket
            {
                VisualType = player.VisualType,
                VisualId = player.VisualId,
                GroupPosition = groupPosition,
                Level = player.Level,
                Name = player.Name,
                Gender = player.Gender,
                Race = player.Race,
                Morph = player.Morph,
                HeroLevel = player.HeroLevel
            };
        }

        // Every member of a pidx line in a packet trace carries 1 here, in a group or alone.
        public static PidxSubPacket GenerateSubPidx(this IAliveEntity playableEntity)
        {
            return new PidxSubPacket
            {
                IsGrouped = true,
                VisualId = playableEntity.VisualId
            };
        }

        public static StPacket GenerateStatInfo(this IAliveEntity aliveEntity)
        {
            return new StPacket
            {
                Type = aliveEntity.VisualType,
                VisualId = aliveEntity.VisualId,
                Level = aliveEntity.Level,
                HeroLvl = aliveEntity.HeroLevel,
                HpPercentage = BarPercentages.SelectedHp(aliveEntity.Hp, aliveEntity.MaxHp),
                MpPercentage = BarPercentages.Mp(aliveEntity.Mp, aliveEntity.MaxMp),
                CurrentHp = aliveEntity.Hp,
                CurrentMp = aliveEntity.Mp,
                MaxHp = aliveEntity.MaxHp,
                MaxMp = aliveEntity.MaxMp,
                Buffs = aliveEntity.ShownBuffs()
            };
        }

        private static readonly Duration WanderPause = Duration.FromSeconds(1);

        public static Task MoveAsync(this INonPlayableEntity nonPlayableEntity, IHeuristic distanceCalculator, IClock clock, IRandomProvider random)
        {
            if (!nonPlayableEntity.IsAlive)
            {
                return Task.CompletedTask;
            }

            if (!nonPlayableEntity.IsMoving || nonPlayableEntity.Speed <= 0 || nonPlayableEntity.IsLed())
            {
                return Task.CompletedTask;
            }

            // An idle walker weighs a step once a second and takes it on a coin flip.
            var now = clock.GetCurrentInstant();
            if (now - nonPlayableEntity.LastMove < WanderPause)
            {
                return Task.CompletedTask;
            }

            nonPlayableEntity.LastMove = now;
            if (random.Next(0, 2) == 0)
            {
                return Task.CompletedTask;
            }

            var mapX = nonPlayableEntity.PositionX;
            var mapY = nonPlayableEntity.PositionY;
            var (homeX, homeY) = nonPlayableEntity.MapInstance.Kind.WalkersStayNearHome
                ? (nonPlayableEntity.FirstX, nonPlayableEntity.FirstY)
                : (mapX, mapY);
            if (!nonPlayableEntity.MapInstance.Map.TryWanderStep(ref mapX, ref mapY, homeX, homeY, random))
            {
                return Task.CompletedTask;
            }

            var distance = (int)distanceCalculator.GetDistance((nonPlayableEntity.PositionX, nonPlayableEntity.PositionY), (mapX, mapY));
            var value = 1000d * distance / (2 * nonPlayableEntity.Speed);
            // Started from the tick, the arrival must not inherit the tick's hold on the map's
            // executor: it would run alongside the tick if the delay ended before the tick did.
            if (ExecutionContext.IsFlowSuppressed())
            {
                _ = ArriveAsync(nonPlayableEntity, nonPlayableEntity.MapInstance, mapX, mapY, TimeSpan.FromMilliseconds(value));
            }
            else
            {
                using (ExecutionContext.SuppressFlow())
                {
                    _ = ArriveAsync(nonPlayableEntity, nonPlayableEntity.MapInstance, mapX, mapY, TimeSpan.FromMilliseconds(value));
                }
            }

            nonPlayableEntity.LastMove = clock.GetCurrentInstant().Plus(Duration.FromMilliseconds(value));
            return nonPlayableEntity.MapInstance.SendPacketAsync(
                nonPlayableEntity.GenerateMove(mapX, mapY));
        }

        // The walk is announced at once and the position follows when it would have been
        // reached. The write goes through the map's executor, and a map torn down or an entity
        // gone in between simply ends the walk.
        private static async Task ArriveAsync(INonPlayableEntity entity, MapInstance mapInstance, short x, short y,
            TimeSpan delay)
        {
            try
            {
                await Task.Delay(delay, mapInstance.Time);
                await mapInstance.Executor.RunAsync(() =>
                {
                    entity.PositionX = x;
                    entity.PositionY = y;
                    return Task.CompletedTask;
                });
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }

        public static CondPacket GenerateCond<T>(this T aliveEntity) where T : IAliveEntity
        {
            return new CondPacket
            {
                VisualType = aliveEntity.VisualType,
                VisualId = aliveEntity.VisualId,
                NoAttack = aliveEntity.NoAttack || aliveEntity.BearsEffect(BCardEffect.SpecialAttackNoAttack),
                NoMove = aliveEntity.NoMove || aliveEntity.BearsEffect(BCardEffect.MoveMovementImpossible),
                Speed = aliveEntity.Speed
            };
        }

        private static bool BearsEffect(this IAliveEntity aliveEntity, BCardEffect effect) =>
            aliveEntity.BuffState()?.Values.Any(buff => buff.BCards.Any(b => b.Effect() == effect)) ?? false;

        public static SayPacket GenerateSay(this IAliveEntity aliveEntity, string? message, SayColorType type)
        {
            return new SayPacket
            {
                VisualType = aliveEntity.VisualType,
                VisualId = aliveEntity.VisualId,
                Type = type,
                Message = message
            };
        }

        public static IconPacket GenerateIcon(this IAliveEntity aliveEntity, byte iconType, short iconParameter) => new()
        {
            VisualType = aliveEntity.VisualType,
            VisualId = aliveEntity.VisualId,
            IconParameter = iconParameter,
            IconType = iconType
        };

        public static SayiPacket GenerateSayi(this IAliveEntity aliveEntity, SayColorType type, Game18NConstString message) => new()
        {
            VisualType = aliveEntity.VisualType,
            VisualId = aliveEntity.VisualId,
            Type = type,
            Message = message
        };

        public static SayiPacket GenerateSayi(this IAliveEntity aliveEntity, SayColorType type,
            Game18NConstString message, byte argumentType, params object[] arguments)
        {
            var packet = aliveEntity.GenerateSayi(type, message);
            packet.ArgumentType = argumentType;
            foreach (var argument in arguments)
            {
                packet.Game18NArguments.Add(argument);
            }

            return packet;
        }

        // A refusal read in the middle of the screen and again in the chat.
        public static IPacket[] GenerateRefusal(this IAliveEntity aliveEntity, Game18NConstString message) =>
            [I18NPackets.Msgi(MessageType.Default, message), aliveEntity.GenerateSayi(SayColorType.Red, message)];

        public static IPacket[] GenerateRefusal(this IAliveEntity aliveEntity, Game18NConstString message, byte argumentType,
            params object[] arguments) =>
        [
            I18NPackets.Msgi(MessageType.Default, message, argumentType, arguments),
            aliveEntity.GenerateSayi(SayColorType.Red, message, argumentType, arguments)
        ];

        public static RevivePacket GenerateRevive(this IAliveEntity aliveEntity, int livesLeft = 0) => new()
        {
            VisualType = aliveEntity.VisualType,
            VisualId = aliveEntity.VisualId,
            Data = livesLeft,
        };

        public static RcPacket GenerateRc(this IAliveEntity aliveEntity, int healAmount) => new()
        {
            VisualType = aliveEntity.VisualType,
            VisualId = aliveEntity.VisualId,
            HealAmount = healAmount,
        };

        public static Sayi2Packet GenerateSayi2(this IAliveEntity aliveEntity, SayColorType type,
            Game18NConstString message, byte argumentType, params object[] arguments)
        {
            var packet = new Sayi2Packet
            {
                VisualType = aliveEntity.VisualType,
                VisualId = aliveEntity.VisualId,
                Type = type,
                Message = message,
                ArgumentType = argumentType,
                Game18NArguments = new Game18NArguments(Math.Max(1, arguments.Length))
            };
            foreach (var argument in arguments)
            {
                packet.Game18NArguments.Add(argument);
            }

            return packet;
        }

        // The client prints the arguments as they come, so a bonus reads "<amount> + <bonus> Gold".
        public static Sayi2Packet GenerateGoldReceived(this IAliveEntity aliveEntity, long amount, string goldName, long bonus = 0) =>
            bonus > 0
                ? aliveEntity.GenerateSayi2(SayColorType.Green, Game18NConstString.ItemReceived, 9, amount, "+", bonus, goldName)
                : aliveEntity.GenerateSayi2(SayColorType.Green, Game18NConstString.ItemReceived, 9, amount + bonus, goldName);

        // Every player shop flag carries this value, open or closed: the dialog a click on the shop opens.
        public const int PersonalShopDialog = 501;

        public static ShopPacket GenerateShop(this IAliveEntity visualEntity, RegionType language)
        {
            return new ShopPacket
            {
                VisualType = visualEntity.VisualType,
                VisualId = visualEntity.VisualId,
                IsOpen = visualEntity.Shop != null,
                MenuType = visualEntity.Shop?.MenuType ?? 0,
                ShopType = visualEntity.Shop?.ShopType,
                Name = visualEntity.Shop?.Name[language]
            };
        }

        public static IEnumerable<IPacket> GenerateShopSign(this PlayerComponentBundle player) =>
            player.Shop == null ? [] : [player.GenerateShop(player.AccountLanguage), player.GeneratePFlag()];

        public static UseItemPacket GenerateUseItem(this IAliveEntity aliveEntity, PocketType type, short slot,
            byte mode, short? parameter, PocketType? targetType = null, short? targetSlot = null)
        {
            return new UseItemPacket
            {
                VisualId = aliveEntity.VisualId,
                VisualType = aliveEntity.VisualType,
                Type = type,
                Slot = slot,
                Mode = mode,
                Parameter = parameter,
                TargetType = targetType,
                TargetSlot = targetSlot
            };
        }

        public static PairyPacket GeneratePairy(this PlayerComponentBundle player)
        {
            var look = player.Look;
            return new PairyPacket
            {
                VisualType = VisualType.Player,
                VisualId = player.VisualId,
                FairyMoveType = look.FairyMoveType,
                Element = look.FairyElement,
                ElementRate = look.ShownFairyElementRate,
                Morph = look.FairyMorph
            };
        }

        public static BfdPacket GenerateBfd(int rangeBonus) =>
            new() { RangeBonus = (short)rangeBonus, IsActive = rangeBonus != 0 };

        // Only a Fairy Booster, the one item buff that raises the fairy's element, changes how the fairy looks.
        public static bool HasFairyBooster(this PlayerComponentBundle player) =>
            player.BuffState()?.Values.Any(buff => buff.Static
                && buff.BCards.Any(b => b.Effect() == BCardEffect.IncreaseFairyElement)) == true;

        public static int FairyElementFromCards(this PlayerComponentBundle player) =>
            player.BuffState()?.Values.SelectMany(buff => buff.BCards).Sum(b => b.Effect() switch
            {
                BCardEffect.IncreaseFairyElement => b.FirstData,
                BCardEffect.DecreaseFairyElement => -b.FirstData,
                _ => 0,
            }) ?? 0;

        public static ConcurrentDictionary<short, BuffInstance>? BuffState(this IAliveEntity aliveEntity) =>
            aliveEntity switch
            {
                PlayerComponentBundle { At: var (entity, world) } => world.TryGetComponent<BuffStateComponent>(entity)?.ActiveBuffs,
                MonsterComponentBundle m => m.World.TryGetComponent<BuffStateComponent>(m.Entity)?.ActiveBuffs,
                NpcComponentBundle n => n.World.TryGetComponent<BuffStateComponent>(n.Entity)?.ActiveBuffs,
                MateComponentBundle mate => mate.World.TryGetComponent<BuffStateComponent>(mate.Entity)?.ActiveBuffs,
                _ => null,
            };

        // A client that starts seeing the entity draws the effects of the cards it already bears.
        public static IEnumerable<BfePacket> GenerateLastingEffects(this IAliveEntity aliveEntity, Instant now) =>
            aliveEntity.BuffState()?.Values
                .Where(b => b.HasLastingEffect && b.ExpiresAt > now)
                .Select(b => aliveEntity.GenerateBfe(b.CardId, b.ExpiresAt == Instant.MaxValue ? Duration.Zero : b.ExpiresAt - now))
                .ToList() ?? [];

        // A shadow card (27/5) draws afterimages behind its bearer; its first value is how many, and
        // a count of 0 takes them off.
        public static GuriPacket GenerateSound(this IAliveEntity aliveEntity, uint sound) => new()
        {
            Type = GuriPacketType.AfterSumming,
            Argument = (uint)aliveEntity.VisualType,
            EntityId = aliveEntity.VisualId,
            Value = sound,
            SecondValue = 0,
        };

        public static GuriPacket? GenerateShadow(this IAliveEntity aliveEntity, BuffInstance buff, bool shown) =>
            buff.BCards.FirstOrDefault(b => b.Effect() == BCardEffect.SpecialEffectsShadowAppears) is { } shadow
                ? new GuriPacket
                {
                    Type = GuriPacketType.Shadow,
                    Argument = (uint)aliveEntity.VisualType,
                    EntityId = aliveEntity.VisualId,
                    Value = shown ? (uint)shadow.FirstData : 0,
                    SecondValue = (uint)shadow.SecondData,
                }
                : null;

        public static IEnumerable<GuriPacket> GenerateShadows(this IAliveEntity aliveEntity, Instant now) =>
            aliveEntity.BuffState()?.Values
                .Where(b => b.ExpiresAt > now)
                .Select(b => aliveEntity.GenerateShadow(b, true))
                .OfType<GuriPacket>()
                .ToList() ?? [];

        // What the cards an entity bears draw on it.
        public static IEnumerable<IPacket> GenerateMarks(this IAliveEntity aliveEntity, Instant now) =>
            [.. aliveEntity.GenerateLastingEffects(now), .. aliveEntity.GenerateShadows(now)];

        // No time left ends the effect.
        public static BfePacket GenerateBfe(this IAliveEntity aliveEntity, short cardId, Duration remaining) => new()
        {
            VisualType = aliveEntity.VisualType,
            VisualId = aliveEntity.VisualId,
            CardId = cardId,
            RemainingTime = (short)Math.Clamp((long)remaining.TotalMilliseconds / 100, 0, short.MaxValue),
        };

        // Permanent buffs (a fairy booster) have no icon on another player's bars.
        public static List<PstBuffSubPacket?>? ShownBuffs(this IAliveEntity aliveEntity) =>
            (aliveEntity.BuffState()?.Values ?? []).ShownBuffs();

        public static List<PstBuffSubPacket?>? ShownBuffs(this IEnumerable<BuffInstance> held) =>
            held.Where(b => !b.Static)
                .Select(b => new PstBuffSubPacket { CardId = b.CardId, Level = b.CasterLevel ?? 0 }).ToList<PstBuffSubPacket?>() is { Count: > 0 } buffs
                ? buffs
                : null;

        public static CModePacket GenerateCMode(this IAliveEntity aliveEntity)
        {
            var look = (aliveEntity as PlayerComponentBundle?)?.Look;
            return new CModePacket
            {
                VisualType = aliveEntity.VisualType,
                VisualId = aliveEntity.VisualId,
                Morph = look?.Morph ?? aliveEntity.Morph,
                MorphUpgrade = look?.MorphUpgrade ?? aliveEntity.MorphUpgrade,
                MorphDesign = look?.MorphDesign ?? aliveEntity.MorphDesign,
                MorphBonus = look == null ? null : aliveEntity.MorphBonus,
                Size = look?.Size,
                MorphSkin = look?.WingSkinMorph
            };
        }

        public static CharScPacket GenerateCharSc<T>(this T aliveEntity) where T : IAliveEntity
        {
            return new CharScPacket
            {
                VisualType = aliveEntity.VisualType,
                VisualId = aliveEntity.VisualId,
                Size = aliveEntity.Size
            };
        }

        public static MovePacket GenerateMove<T>(this T aliveEntity) where T : IAliveEntity
        {
            return aliveEntity.GenerateMove(null, null);
        }

        public static MovePacket GenerateMove<T>(this T aliveEntity, short? mapX, short? mapY) where T : IAliveEntity
        {
            return new MovePacket
            {
                VisualEntityId = aliveEntity.VisualId,
                MapX = mapX ?? aliveEntity.PositionX,
                MapY = mapY ?? aliveEntity.PositionY,
                Speed = aliveEntity.Speed,
                VisualType = aliveEntity.VisualType
            };
        }

        public static TpPacket GenerateTp(this IAliveEntity aliveEntity) => new()
        {
            VisualType = aliveEntity.VisualType,
            VisualId = aliveEntity.VisualId,
            X = aliveEntity.PositionX,
            Y = aliveEntity.PositionY,
        };

        public static void PlaceAt(this IAliveEntity aliveEntity, short x, short y)
        {
            aliveEntity.PositionX = x;
            aliveEntity.PositionY = y;
        }

        public static Task TeleportAsync(this IAliveEntity aliveEntity, short x, short y)
        {
            aliveEntity.PlaceAt(x, y);
            return aliveEntity.MapInstance?.SendPacketAsync(aliveEntity.GenerateTp()) ?? Task.CompletedTask;
        }

        public static GuriForcedMovePacket GenerateForcedMove(this IAliveEntity aliveEntity, byte speed, short? chargeSpeed = null) => new()
        {
            VisualType = aliveEntity.VisualType,
            VisualId = aliveEntity.VisualId,
            X = aliveEntity.PositionX,
            Y = aliveEntity.PositionY,
            Unknown6 = speed,
            Unknown8 = chargeSpeed,
            IsPlayer = aliveEntity.VisualType == VisualType.Player,
        };

        public static Task ForceMoveAsync(this IAliveEntity aliveEntity, short x, short y, byte speed, short? chargeSpeed = null)
        {
            aliveEntity.PlaceAt(x, y);
            return aliveEntity.MapInstance?.SendPacketAsync(aliveEntity.GenerateForcedMove(speed, chargeSpeed)) ?? Task.CompletedTask;
        }

        public static EffectPacket GenerateEff(this IAliveEntity aliveEntity, int effectid)
        {
            return new EffectPacket
            {
                EffectType = aliveEntity.VisualType,
                VisualEntityId = aliveEntity.VisualId,
                Id = effectid
            };
        }

        public static SayPacket GenerateSay(this IAliveEntity aliveEntity, SayPacket packet) =>
            aliveEntity.GenerateSay(packet.Message, packet.Type);

        public static RestPacket GenerateRest(this IAliveEntity aliveEntity)
        {
            return new RestPacket
            {
                VisualType = aliveEntity.VisualType,
                VisualId = aliveEntity.VisualId,
                IsSitting = aliveEntity.IsSitting
            };
        }

        public static PflagPacket GeneratePFlag(this IAliveEntity aliveEntity)
        {
            return new PflagPacket
            {
                VisualType = aliveEntity.VisualType,
                VisualId = aliveEntity.VisualId,
                Flag = PersonalShopDialog
            };
        }
    }
}
