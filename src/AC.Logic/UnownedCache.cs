using System;
using System.Collections.Generic;
using System.Linq;

namespace AC.Logic
{
    /// <summary>
    /// The items not yet owned, in list order. The game keeps owned ids in a list, so a Contains per item every frame
    /// cost ~18 ms with about a thousand upgrades (50 FPS, Eren 2026-12-19). This builds the list once through a
    /// HashSet and keeps it while the source and both counts stay the same; Invalidate forces a rebuild.
    /// </summary>
    public sealed class UnownedCache<T>
    {
        private readonly Func<T, string> idOf;
        private object? source; // null until the first Get, so the first call always builds
        private int allCount;
        private int ownedCount;
        private List<T> unowned = new List<T>();

        public UnownedCache(Func<T, string> idOf) => this.idOf = idOf;

        public List<T> Get(object source, IReadOnlyCollection<T> all, IReadOnlyCollection<string> owned)
        {
            if (ReferenceEquals(source, this.source) && all.Count == allCount && owned.Count == ownedCount)
                return unowned;
            var ownedSet = new HashSet<string>(owned);
            unowned = all.Where(x => !ownedSet.Contains(idOf(x))).ToList();
            this.source = source;
            allCount = all.Count;
            ownedCount = owned.Count;
            return unowned;
        }

        public void Invalidate() => source = null;
    }
}
