//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.SaveService
{
    public interface ISaveService
    {
        // False when nothing was stored: the save rolled back and the database keeps the previous state.
        Task<bool> SaveAsync(ClientSession session);

        // Only the destination should see the extra surrender, and only if the hand-over commits.
        Task<bool> SaveWithSurrenderAsync(ClientSession session, CharacterDto fighter);

        // Writes alongside in the save's own transaction, before the character, so either both are stored or neither
        // is. When it answers false the whole save is rolled back.
        Task<bool> SaveAsync(ClientSession session, Func<Task<bool>> alongside);

        // Stores both characters in one transaction, for what one gave the other. The caller holds both players' turns.
        Task<bool> SaveTogetherAsync(PlayerComponentBundle first, PlayerComponentBundle second);
    }
}
