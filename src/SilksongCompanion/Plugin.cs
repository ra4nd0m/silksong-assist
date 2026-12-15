using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace SilksongCompanion
{
    /// <summary>
    /// A progress companion that stays out of the combat mod: it reads the same
    /// placement data and live save state through SilksongCore, and shows what is
    /// still missing without touching a single game hook.
    /// </summary>
    [BepInPlugin("elena.silksong.companion", "Silksong Companion", "0.2.0")]
    public class CompanionPlugin : BaseUnityPlugin
    {
        internal static CompanionPlugin Instance;

        internal static ManualLogSource Log;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            SilksongCore.CoreLog.Info = message => Logger.LogInfo(message);
            SilksongCore.CoreLog.Warn = message => Logger.LogWarning(message);

            SilksongCore.MenuRegistry.Register(new SilksongCore.MenuPage("Progress", ProgressPage.Build));
            Logger.LogInfo("Silksong Companion loaded. Progress tab registered.");
        }
    }
}
