using System;
using System.IO;
using System.Reflection;

namespace SilksongCore
{
    /// <summary>
    /// Data loader with an override path: a loose file in plugins wins, otherwise a
    /// copy embedded in the assembly is used. Releases can therefore be a single
    /// DLL while players who want to edit the data still can.
    /// </summary>
    public static class EmbeddedData
    {
        public static string Read(string fileName, string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    return File.ReadAllText(path);
                }
            }
            catch (Exception error)
            {
                CoreLog.Warn?.Invoke($"Data: {fileName} file unreadable ({error.Message})");
            }

            try
            {
                Assembly assembly = typeof(EmbeddedData).Assembly;
                string suffix = "." + fileName;
                foreach (string name in assembly.GetManifestResourceNames())
                {
                    if (!name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    using (Stream stream = assembly.GetManifestResourceStream(name))
                    using (StreamReader reader = new StreamReader(stream))
                    {
                        CoreLog.Info?.Invoke($"Data: {fileName} from embedded resource");
                        return reader.ReadToEnd();
                    }
                }
            }
            catch (Exception error)
            {
                CoreLog.Warn?.Invoke($"Data: {fileName} embedded read failed ({error.Message})");
            }

            return null;
        }
    }
}
