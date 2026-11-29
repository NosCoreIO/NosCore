//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.ItemStorage
{
    public static class SlotStorageHelper
    {
        public static short? FindFreeSlot<TItem>(
            IEnumerable<TItem> items,
            Func<TItem, short> slotSelector,
            int maxSlots)
            where TItem : class
        {
            if (maxSlots <= 0 || maxSlots > short.MaxValue)
            {
                return null;
            }

            var occupiedSlots = new HashSet<short>(items.Select(slotSelector));

            for (short slot = 0; slot < maxSlots; slot++)
            {
                if (!occupiedSlots.Contains(slot))
                {
                    return slot;
                }
            }

            return null;
        }
    }
}
