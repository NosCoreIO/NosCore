//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.Dto;
using NosCore.Data.WebApi;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.InventoryService
{
    // A parcel copy that could not be written. Options are null until they could be read from OptionsOf.
    // Mail is null when the parcel mail may already have been sent, so a retry only stores the copy.
    public sealed record HeldParcel(long CharacterId, IItemInstance Parcel, Guid OptionsOf,
        List<EquipmentOptionDto>? Options, MailRequest? Mail);

    public interface IParcelRecoveryService
    {
        IReadOnlyCollection<HeldParcel> Held { get; }

        void Hold(HeldParcel parcel);

        // Stores each held copy and sends its mail; a copy that still cannot be stored stays held.
        Task RetryAsync();
    }
}
