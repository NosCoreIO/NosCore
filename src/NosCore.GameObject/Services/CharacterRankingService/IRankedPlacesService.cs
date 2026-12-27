//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using NosCore.Data.Dto;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterRankingService;

public interface IRankedPlacesService
{
    // The best active player characters of each server; staff and closed or banned accounts are left out.
    Task<List<CharacterRankingPlaceDto>> RankAsync(Func<CharacterDto, long> popularity, Func<CharacterDto, long> reputation,
        Func<CharacterDto, long> combatPoints);

    // Call it inside a transaction. Rankings of the same kind before the last olderKept are deleted.
    Task<bool> StoreAsync(CharacterRankingDto ranking, List<CharacterRankingPlaceDto> places, int olderKept);
}
