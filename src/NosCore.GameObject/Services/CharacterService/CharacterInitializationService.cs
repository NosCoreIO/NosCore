//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Algorithm.MinilandPointService;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.PenaltyService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService
{
    public class CharacterInitializationService : ICharacterInitializationService
    {
        private readonly IMinilandService? _minilandService;
        private readonly IMapInstanceGeneratorService? _mapInstanceGeneratorService;
        private readonly IClock? _clock;
        private readonly IPenaltyService? _penaltyService;
        private readonly IMinilandPointService? _minilandPoints;

        public CharacterInitializationService(
            IMinilandService? minilandService = null,
            IMapInstanceGeneratorService? mapInstanceGeneratorService = null,
            IClock? clock = null,
            IPenaltyService? penaltyService = null,
            IMinilandPointService? minilandPoints = null)
        {
            _minilandService = minilandService;
            _mapInstanceGeneratorService = mapInstanceGeneratorService;
            _clock = clock;
            _penaltyService = penaltyService;
            _minilandPoints = minilandPoints;
        }

        public async Task InitializeAsync(PlayerComponentBundle player)
        {
            if (_minilandService == null || _mapInstanceGeneratorService == null)
            {
                return;
            }

            var miniland = await _minilandService.InitializeAsync(player, _mapInstanceGeneratorService);
            if (_clock != null && _minilandPoints != null
                && miniland.RefreshDailyPoints(_clock.GetCurrentInstant(), _minilandPoints) is > 0 and var earned
                && (_penaltyService == null || await player.MayGainReputationAsync(_penaltyService)))
            {
                player.StartRankingMonthIfDue(_clock.GetCurrentInstant());
                player.Update((ref ReputationComponent record) => record = record with
                {
                    Reputation = record.Reputation + earned,
                    MonthlyReputation = record.MonthlyReputation + earned,
                });
            }
        }
    }
}
