//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;

namespace NosCore.GameObject.Services.InventoryService
{
    // A refund can outlive the player. Each bag shares a counter across its outstanding payments.
    public sealed class ItemPayment
    {
        private sealed class Confirmed
        {
            internal long Through;
        }

        private readonly Confirmed _confirmed;
        private readonly long _number;

        internal ItemPayment(ItemPayment? previous)
        {
            _confirmed = previous?._confirmed ?? new Confirmed();
            _number = (previous?._number ?? 0) + 1;
        }

        internal bool Saved => Volatile.Read(ref _confirmed.Through) >= _number;

        internal void Confirm()
        {
            lock (_confirmed)
            {
                _confirmed.Through = Math.Max(_confirmed.Through, _number);
            }
        }
    }

    // A character's items by instance id. Every write, and every read that spans several entries,
    // holds Gate, so a writer on another character's behalf cannot interleave with the owner's own.
    public sealed class Inventory : IDictionary<Guid, InventoryItemInstance>
    {
        internal ConcurrentDictionary<Guid, InventoryItemInstance> Items { get; } = new();

        internal Lock Gate { get; } = new();

        internal volatile ItemPayment? TimeSpaceEntry;
        internal ItemPayment? LastPayment { get; private set; }

        internal ItemPayment RecordPayment()
        {
            lock (Gate)
            {
                return LastPayment = new ItemPayment(LastPayment);
            }
        }

        public InventoryItemInstance this[Guid key]
        {
            get => Items[key];
            set
            {
                lock (Gate)
                {
                    Items[key] = value;
                }
            }
        }

        public ICollection<Guid> Keys => Items.Keys;

        public ICollection<InventoryItemInstance> Values => Items.Values;

        public int Count => Items.Count;

        public bool IsReadOnly => false;

        public void Add(Guid key, InventoryItemInstance value)
        {
            lock (Gate)
            {
                if (!Items.TryAdd(key, value))
                {
                    throw new ArgumentException(null, nameof(key));
                }
            }
        }

        public void Add(KeyValuePair<Guid, InventoryItemInstance> item) => Add(item.Key, item.Value);

        public void Clear()
        {
            lock (Gate)
            {
                Items.Clear();
            }
        }

        public bool Contains(KeyValuePair<Guid, InventoryItemInstance> item) =>
            ((ICollection<KeyValuePair<Guid, InventoryItemInstance>>)Items).Contains(item);

        public bool ContainsKey(Guid key) => Items.ContainsKey(key);

        public void CopyTo(KeyValuePair<Guid, InventoryItemInstance>[] array, int arrayIndex) =>
            ((ICollection<KeyValuePair<Guid, InventoryItemInstance>>)Items).CopyTo(array, arrayIndex);

        public bool Remove(Guid key)
        {
            lock (Gate)
            {
                return Items.TryRemove(key, out _);
            }
        }

        public bool Remove(KeyValuePair<Guid, InventoryItemInstance> item)
        {
            lock (Gate)
            {
                return Items.TryRemove(item);
            }
        }

        public bool TryGetValue(Guid key, [MaybeNullWhen(false)] out InventoryItemInstance value) =>
            Items.TryGetValue(key, out value);

        public IEnumerator<KeyValuePair<Guid, InventoryItemInstance>> GetEnumerator() => Items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
