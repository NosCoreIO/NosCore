//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.MailService
{
    // A parcel whose sending is not finished. The options of a weapon are null until they could be read from OptionsOf,
    // and StoredMailId is null until the parcel and its mail are stored.
    public sealed record HeldParcel(long CharacterId, IItemInstance Parcel, Guid OptionsOf, MailDto Mail, long? StoredMailId = null);

    public interface IParcelPostService
    {
        IReadOnlyCollection<HeldParcel> Held { get; }

        // How many parcels wait for the character, those still held included.
        Task<int> CountAsync(long characterId);

        // Puts a copy of the item in the player's parcel box and saves the player, both in one transaction. What cannot be
        // stored, or shown by the master server, is held for a retry.
        Task SendAsync(PlayerComponentBundle player, IItemInstance item, short amount);

        Task RetryAsync();
    }
}
