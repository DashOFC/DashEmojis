using Hazel;
using UnityEngine;

namespace EmojiMod
{
    internal static class EmojiNet
    {
        // durationTenths = duracao em decimos de segundo (40 = 4 segundos)
        public static void Send(EmojiType type, Vector2 target, byte durationTenths, bool reliable)
        {
            SendRaw((byte)type, target, durationTenths, reliable);
        }

        // Avisa os outros jogadores que o emote foi cancelado
        public static void SendCancel()
        {
            SendRaw(EmojiConfig.CancelCode, Vector2.zero, 0, true);
        }

        private static void SendRaw(byte type, Vector2 target, byte durationTenths, bool reliable)
        {
            if (!EmojiConfig.SyncWithOthers) return;

            var client = AmongUsClient.Instance;
            var lp = PlayerControl.LocalPlayer;
            if (client == null || lp == null) return;
            if (client.NetworkMode != NetworkModes.OnlineGame) return;

            try
            {
                var w = client.StartRpcImmediately(
                    lp.NetId, EmojiConfig.RpcId,
                    reliable ? SendOption.Reliable : SendOption.None, -1);
                w.Write(type);
                w.Write(target.x);
                w.Write(target.y);
                w.Write(durationTenths);
                client.FinishRpcImmediately(w);
            }
            catch (System.Exception e)
            {
                EmojiPlugin.LogSource.LogWarning("Falha ao enviar emoji: " + e.Message);
            }
        }
    }
}
