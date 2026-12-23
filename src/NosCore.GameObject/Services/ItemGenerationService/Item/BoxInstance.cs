//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
using System;
using System.Collections.Generic;

namespace NosCore.GameObject.Services.ItemGenerationService.Item
{
    public class BoxInstance : BoxInstanceDto, IItemWithOptions
    {
        public BoxInstance(Item item)
        {
            Id = Guid.NewGuid();
            Item = item;
            ItemVNum = item.VNum;
        }


        public Item Item { get; set; }

        // Those of the fairy it holds.
        public List<EquipmentOptionDto>? EquipmentOptions { get; set; }

        public bool HasChangedOptions { get; set; }

        public object Clone()
        {
            return (BoxInstance)MemberwiseClone();
        }
    }
}
