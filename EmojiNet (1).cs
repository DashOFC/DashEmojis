using System.Collections.Generic;
using Hazel;
using UnityEngine;

namespace EmojiMod
{
    // Regras de seguranca (para ninguem ser expulso da sala):
    //  - Nunca enviamos nada para quem nao tem o mod.
    //  - Nunca enviamos nada para o host, a nao ser que o host tenha dito que tem o mod.
    //  - As mensagens vao direto para cada jogador com o mod (nao para a sala toda).
    //  - O "oi" inicial so e enviado para jogadores que NAO sao o host.
    internal static class EmojiNet
    {
        // clientes (ids) que ja avisaram que tem o mod
        private static readonly HashSet<int> _modded = new HashSet<int>();
        private static readonly Dictionary<int, int> _attempts = new Dictionary<int, int>();
        private static readonly Dictionary<int, float> _nextTry = new Dictionary<int, float>();
        private static float _nextCheck;

        private const int MaxHelloAttempts = 3;

        private static bool Online()
        {
            var c = AmongUsClient.Instance;
            return c != null && c.NetworkMode != NetworkModes.FreePlay;
        }

        // Chamado todo frame; so trabalha a cada 1 segundo
        public static void Tick()
        {
            if (!EmojiConfig.SyncWithOthers || !Online()) return;
            if (Time.time < _nextCheck) return;
            _nextCheck = Time.time + 1f;

            var client = AmongUsClient.Instance;
            var lp = PlayerControl.LocalPlayer;
            if (lp == null || client.allClients == null) return;

            var present = new HashSet<int>();
            for (int i = 0; i < client.allClients.Count; i++)
            {
                var cd = client.allClients[i];
                if (cd == null) continue;

                int id = cd.Id;
                present.Add(id);

                if (id == client.ClientId) continue;                 // eu mesmo
                if (_modded.Contains(id)) continue;                  // ja sei que tem o mod
                if (id == client.HostId) continue;                   // host: so depois que ele avisar que tem o mod

                int tries;
                _attempts.TryGetValue(id, out tries);
                if (tries >= MaxHelloAttempts) continue;

                float next;
                if (_nextTry.TryGetValue(id, out next) && Time.time < next) continue;

                _attempts[id] = tries + 1;
                _nextTry[id] = Time.time + 4f * (tries + 1);
                SendTo(id, EmojiConfig.HelloId, 1, Vector2.zero, 0, true);
            }

            // esquece quem saiu da sala
            _modded.RemoveWhere(id => !present.Contains(id));
            var gone = new List<int>();
            foreach (var id in _attempts.Keys)
                if (!present.Contains(id)) gone.Add(id);
            foreach (var id in gone)
            {
                _attempts.Remove(id);
                _nextTry.Remove(id);
            }
        }

        // Alguem avisou que tem o mod
        public static void OnHello(PlayerControl sender)
        {
            if (sender == null || sender.AmOwner) return;

            int id = sender.OwnerId;
            bool isNew = _modded.Add(id);
            if (isNew) SendTo(id, EmojiConfig.HelloId, 1, Vector2.zero, 0, true);   // responde uma unica vez
        }

        public static void Clear()
        {
            _modded.Clear();
            _attempts.Clear();
            _nextTry.Clear();
        }

        // durationTenths = duracao em decimos de segundo (40 = 4 segundos)
        public static void Send(EmojiType type, Vector2 target, byte durationTenths, bool reliable)
        {
            SendToAllModded((byte)type, target, durationTenths, reliable);
        }

        // Avisa os outros jogadores com o mod que o emote foi cancelado
        public static void SendCancel()
        {
            SendToAllModded(EmojiConfig.CancelCode, Vector2.zero, 0, true);
        }

        private static void SendToAllModded(byte type, Vector2 target, byte durationTenths, bool reliable)
        {
            if (!EmojiConfig.SyncWithOthers || !Online() || _modded.Count == 0) return;

            var ids = new List<int>(_modded);
            foreach (var id in ids)
                SendTo(id, EmojiConfig.RpcId, type, target, durationTenths, reliable);
        }

        private static void SendTo(int clientId, byte callId, byte type, Vector2 target, byte durationTenths, bool reliable)
        {
            var client = AmongUsClient.Instance;
            var lp = PlayerControl.LocalPlayer;
            if (client == null || lp == null || !Online()) return;
            if (clientId == client.ClientId) return;

            // Nunca manda para o host se ele nao tiver o mod (host comum expulsa quem manda mensagens desconhecidas)
            if (clientId == client.HostId && !_modded.Contains(clientId)) return;

            try
            {
                var w = client.StartRpcImmediately(
                    lp.NetId, callId,
                    reliable ? SendOption.Reliable : SendOption.None, clientId);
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
