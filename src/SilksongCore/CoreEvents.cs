using System;

namespace SilksongCore
{
    /// <summary>
    /// A tiny event surface so plugins can react to game state instead of each
    /// patching the same methods. Producers raise; consumers subscribe; nobody
    /// needs to know who else is listening.
    /// </summary>
    public static class CoreEvents
    {
        /// <summary>Fired when a save has been read from disk and parsed.</summary>
        public static event Action SaveLoaded;

        /// <summary>Fired after the hero takes a hit, with the damage that landed.</summary>
        public static event Action<int> HeroDamaged;

        public static void RaiseSaveLoaded()
        {
            SaveLoaded?.Invoke();
        }

        public static void RaiseHeroDamaged(int damage)
        {
            HeroDamaged?.Invoke(damage);
        }
    }
}
