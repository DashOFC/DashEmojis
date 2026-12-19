using HarmonyLib;
using Hazel;
using UnityEngine;

namespace EmojiMod
{
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    internal static class HudManagerUpdatePatch
    {
        private static bool _logged;

        public static void Postfix()
        {
            try
            {
                EmojiManager.Tick();
            }
            catch (System.Exception e)
            {
                // Mostra o erro uma unica vez no log, em vez de a cada frame
                if (!_logged)
                {
                    _logged = true;
                    EmojiPlugin.LogSource.LogError("Erro no Emoji Mod: " + e);
                }
            }
        }
    }

    // Recebe o emoji enviado por outro jogador (que tambem tem o mod)
    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.HandleRpc))]
    internal static class HandleRpcPatch
    {
        public static bool Prefix(PlayerControl __instance, byte callId, MessageReader reader)
        {
            if (callId == EmojiConfig.HelloId)
            {
                EmojiNet.OnHello(__instance);
                return false;
            }
            if (callId != EmojiConfig.RpcId) return true;

            try
            {
                byte rawType = reader.ReadByte();
                float x = reader.ReadSingle();
                float y = reader.ReadSingle();
                float dur = reader.ReadByte() / 10f;

                if (rawType == EmojiConfig.CancelCode)
                    EmojiManager.CancelRemote(__instance);
                else
                    EmojiManager.ShowRemote(__instance, (EmojiType)rawType, new Vector2(x, y), dur);
            }
            catch (System.Exception e)
            {
                EmojiPlugin.LogSource.LogWarning("Emoji invalido recebido: " + e.Message);
            }
            return false;
        }
    }

    // Limpa tudo quando uma reuniao comeca
    [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    internal static class MeetingStartPatch
    {
        public static void Prefix() => EmojiManager.ClearAll();
    }
}
