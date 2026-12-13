using System;

namespace SilksongCore
{
    /// <summary>Log sinks, so the core stays independent of any one plugin.</summary>
    public static class CoreLog
    {
        public static Action<string> Info = _ => { };

        public static Action<string> Warn = _ => { };
    }
}
