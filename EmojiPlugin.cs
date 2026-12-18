using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace EmojiMod
{
    [BepInPlugin("com.seunome.emojimod", "Emoji Mod", "1.0.0")]
    [BepInProcess("Among Us.exe")]
    public class EmojiPlugin : BasePlugin
    {
        public static BepInEx.Logging.ManualLogSource LogSource;

        public Harmony Harmony { get; } = new("com.seunome.emojimod");

        public override void Load()
        {
            LogSource = Log;
            Harmony.PatchAll();
            Log.LogInfo("Emoji Mod carregado!");
        }
    }
}
