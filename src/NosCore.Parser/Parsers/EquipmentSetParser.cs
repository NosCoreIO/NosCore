//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Shared.I18N;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public class EquipmentSetParser(IDao<ItemDto, short> itemDao, IDao<EquipmentSetDto, short> setDao,
        IDao<EquipmentSetPieceDto, short> pieceDao, IDao<BCardDto, int> bCardDao,
        ILogger<EquipmentSetParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertEquipmentSetsAsync();

        public async Task InsertEquipmentSetsAsync()
        {
            var items = (await itemDao.LoadAllAsync()).Select(i => i.VNum).ToHashSet();
            // A slot left with no piece would let the rest of the set count on its own.
            var sets = EquipmentSets.All
                .Select((set, index) => (Id: (short)(index + 1), set.Effects, set.Recovery, set.Splash,
                    Pieces: set.Pieces.Select(slot => slot.Where(items.Contains).ToList()).ToList()))
                .Where(set => set.Pieces.All(slot => slot.Count > 0))
                .ToList();
            var rows = sets.Select(set => new EquipmentSetDto
            {
                EquipmentSetId = set.Id,
                RecoveryChance = set.Recovery?.Chance ?? 0,
                RecoveryPercent = set.Recovery?.Percent ?? 0,
                RecoveryMinDamagePercent = set.Recovery?.MinDamagePercent ?? 0,
                SplashChance = set.Splash?.Chance ?? 0,
                SplashCardId = set.Splash?.CardId,
                SplashPercent = set.Splash?.Percent ?? 0,
                SplashRadius = set.Splash?.Radius ?? 0,
            }).ToList();
            var pieces = sets
                .SelectMany(set => set.Pieces.SelectMany(slot => slot).Select(vnum => (set.Id, VNum: vnum)))
                .Select((piece, index) => new EquipmentSetPieceDto
                {
                    EquipmentSetPieceId = (short)(index + 1),
                    EquipmentSetId = piece.Id,
                    ItemVNum = piece.VNum,
                })
                .ToList();
            var bCards = sets
                .SelectMany(set => set.Effects.Select(effect => new BCardDto
                {
                    EquipmentSetId = set.Id,
                    Type = effect.Effect.Type(),
                    SubType = effect.Effect.SubType(),
                    FirstData = effect.FirstData,
                    SecondData = effect.SecondData,
                }))
                .ToList();

            await bCardDao.TryDeleteAsync(await bCardDao.Where(b => b.EquipmentSetId != null).Select(b => b.BCardId).ToListAsync())
                .OrThrowAsync();
            await setDao.TryInsertOrUpdateAsync(rows).OrThrowAsync();
            await NumberedRows.ReplaceAsync(pieceDao, pieces, p => p.EquipmentSetPieceId);
            // Only once no piece points at them can the sets past the new list go.
            await NumberedRows.ReplaceAsync(setDao, rows, s => s.EquipmentSetId);
            await bCardDao.TryInsertOrUpdateAsync(bCards).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.EQUIPMENT_SETS_PARSED], sets.Count, pieces.Count);
        }
    }
}
