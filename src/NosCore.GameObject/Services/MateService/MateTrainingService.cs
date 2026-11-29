//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.MateService
{
    public sealed class MateTrainingService(IMinilandRegistry minilandRegistry, ISessionRegistry sessionRegistry,
        IRandomProvider random) : IMateTrainingService, ISingletonService
    {
        // The highest upgrade any equipment reaches.
        public const byte MaxTrainingLevel = 10;

        // The item descriptions only promise "a certain chance"; this is a guess until the game is measured.
        public const int TrainingChance = 10;

        private const short TrainerDistance = 2;

        public Task<bool> SummonTrainerAsync(PlayerComponentBundle owner, NpcMonsterDto trainer)
        {
            if (minilandRegistry.GetByMapInstanceId(owner.MapInstanceId) is not { } miniland || miniland.OwnerId != owner.CharacterId)
            {
                return Task.FromResult(false);
            }

            return owner.OnMapAsync(async () =>
            {
                var map = owner.MapInstance;
                var (x, y) = BesideOwner(map, owner);
                var monster = map.SpawnMonster(trainer, x, y, false);
                monster.World.AddComponent(monster.Entity, new TrainingDummyComponent());
                await map.SendPacketAsync(monster.GenerateIn());
                return true;
            });
        }

        // Off the owner's own cell, where the owner's sprite would hide it.
        private static (short X, short Y) BesideOwner(MapInstance map, PlayerComponentBundle owner)
        {
            (short X, short Y)[] cells =
            [
                ((short)(owner.PositionX + TrainerDistance), owner.PositionY),
                ((short)(owner.PositionX - TrainerDistance), owner.PositionY),
                (owner.PositionX, (short)(owner.PositionY + TrainerDistance)),
                (owner.PositionX, (short)(owner.PositionY - TrainerDistance)),
            ];
            foreach (var cell in cells)
            {
                if (map.Map.IsWalkable(cell.X, cell.Y))
                {
                    return cell;
                }
            }

            return (owner.PositionX, owner.PositionY);
        }

        public Task TrainAsync(IAliveEntity attacker, IAliveEntity target) => (attacker, target) switch
        {
            (MateComponentBundle pet, MonsterComponentBundle trainer) when IsTrainer(trainer) => RaiseAsync(pet, true),
            (MonsterComponentBundle trainer, MateComponentBundle pet) when IsTrainer(trainer) => RaiseAsync(pet, false),
            _ => Task.CompletedTask
        };

        private static bool IsTrainer(MonsterComponentBundle monster) =>
            monster.World.HasComponent<TrainingDummyComponent>(monster.Entity);

        private async Task RaiseAsync(MateComponentBundle pet, bool attack)
        {
            var mate = pet.Mate;
            if (mate.MateType != MateType.Pet || (attack ? mate.Attack : mate.Defence) >= MaxTrainingLevel
                || random.Next(0, 100) >= TrainingChance
                || !sessionRegistry.TryGetCharacter(s => s.CharacterId == pet.OwnerId, out var owner))
            {
                return;
            }

            if (attack)
            {
                mate.Attack++;
            }
            else
            {
                mate.Defence++;
            }

            await owner.SendPacketAsync(mate.GenerateScp(owner.AccountLanguage));
            await owner.SendPacketAsync(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = attack ? Game18NConstString.PetAttackLevelIncreased : Game18NConstString.PetDefenceLevelIncreased,
                ArgumentType = 8,
                Game18NArguments = { mate.VNum }
            });
        }
    }
}
