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

        public Task<bool> SummonTrainerAsync(PlayerComponentBundle owner, NpcMonsterDto trainer)
        {
            if (minilandRegistry.GetByMapInstanceId(owner.MapInstanceId) is not { } miniland || miniland.OwnerId != owner.CharacterId)
            {
                return Task.FromResult(false);
            }

            return owner.OnMapAsync(async () =>
            {
                var map = owner.MapInstance;
                var monster = map.SpawnMonster(trainer, owner.PositionX, owner.PositionY, false);
                monster.World.AddComponent(monster.Entity, new TrainingDummyComponent());
                await map.SendPacketAsync(monster.GenerateIn());
                return true;
            });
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
            await owner.SendPacketAsync(new Msgi2Packet
            {
                Type = MessageType.Default,
                Message = attack ? Game18NConstString.PetAttackLevelIncreased : Game18NConstString.PetDefenceLevelIncreased,
                ArgumentType = 1,
                Game18NArguments = { mate.DisplayName(owner.AccountLanguage) }
            });
        }
    }
}
