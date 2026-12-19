using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace EmojiMod
{
    internal class ActiveEmoji
    {
        public PlayerControl Player;
        public EmojiType Type;
        public GameObject Go;
        public SpriteRenderer Sr;
        public float Born;
        public float Until;
        public Vector2 Target;      // usado pela mao de apontar
        public bool FollowMouse;    // so no jogador local
    }

    internal static class EmojiManager
    {
        private const float Forever = 1e9f;

        private static readonly Dictionary<byte, ActiveEmoji> _active = new Dictionary<byte, ActiveEmoji>();

        private static GameObject _btnGo;
        private static SpriteRenderer _btnSr;

        private static GameObject _wheelGo;
        private static readonly SpriteRenderer[] _wheelIcons = new SpriteRenderer[EmojiConfig.Count];
        private static bool _open;

        private static TextMeshPro _credit;
        private static Vector3 _creditBase;
        private static TextMeshPro _hint;
        private static Vector3 _hintBase;

        private static float _nextAllowed;
        private static float _lastNet;
        private static Vector2 _lastSentTarget;
        private static readonly HashSet<int> _seenActive = new HashSet<int>();
        private static string _lastAnchorLog = "";

        // ---------------------------------------------------------------- Estado do jogo

        // Estamos numa partida de verdade (nao no lobby)?
        private static bool InMatch()
        {
            if (LobbyBehaviour.Instance != null) return false;   // lobby
            if (ShipStatus.Instance == null) return false;       // sem mapa carregado
            if (IntroCutscene.Instance != null) return false;    // cena de introducao
            return true;
        }

        // Tela do mapa / sabotagem aberta?
        private static bool MapOpen()
        {
            var m = MapBehaviour.Instance;
            return m != null && m.IsOpen;
        }

        private static bool CanUse(PlayerControl lp)
        {
            if (!InMatch()) return false;
            var h = HudManager.Instance;
            if (h != null && h.IsIntroDisplayed) return false;         // jogo comecando
            if (lp.Data == null || lp.Data.IsDead) return false;
            if (lp.inVent || lp.walkingToVent) return false;           // sem emoji nos dutos
            if (MeetingHud.Instance != null) return false;             // sem emoji na reuniao
            if (ExileController.Instance != null) return false;        // sem emoji na ejecao
            if (Minigame.Instance != null) return false;               // sem emoji em task
            if (MapOpen()) return false;                               // sem emoji no mapa / sabotagem
            return true;
        }

        // Camada que so a camera da interface desenha (o botao nao aparece no mapa)
        private static int UiLayer(HudManager hud)
        {
            int pref = LayerMask.NameToLayer("UI");
            if (hud == null || hud.UICamera == null || Camera.main == null) return pref >= 0 ? pref : 5;

            int only = hud.UICamera.cullingMask & ~Camera.main.cullingMask;
            if (pref >= 0 && (only & (1 << pref)) != 0) return pref;
            for (int i = 0; i < 32; i++)
                if ((only & (1 << i)) != 0) return i;
            return pref >= 0 ? pref : 5;
        }

        // Camada que so a camera do jogo desenha (emojis e roda nao aparecem na interface)
        private static int WorldLayer(HudManager hud)
        {
            if (hud == null || hud.UICamera == null || Camera.main == null) return 0;

            int only = Camera.main.cullingMask & ~hud.UICamera.cullingMask;
            if ((only & 1) != 0) return 0;
            for (int i = 0; i < 32; i++)
                if ((only & (1 << i)) != 0) return i;
            return 0;
        }

        private static bool ChatOpen(HudManager hud)
        {
            return hud.Chat != null && hud.Chat.IsOpenOrOpening;
        }

        // ---------------------------------------------------------------- Loop principal

        public static void Tick()
        {
            var hud = HudManager.Instance;
            var lp = PlayerControl.LocalPlayer;
            if (hud == null || lp == null || lp.Data == null || hud.UICamera == null) return;

            EmojiNet.Tick();   // avisa quem tem o mod (so funciona entre jogadores com o mod)

            // Fora da partida (lobby, etc.): nada aparece
            if (!InMatch())
            {
                if (_active.Count > 0 || _open) ClearAll();
                HideButton();
                HideHint();
                return;
            }

            bool can = CanUse(lp);

            // Mao de apontar: cancela com a tecla X, ou sozinha se voce nao pode mais usar emotes
            ActiveEmoji mine;
            bool pointing = _active.TryGetValue(lp.PlayerId, out mine) && mine.Type == EmojiType.Apontar;
            if (pointing && (!can || (Input.GetKeyDown(EmojiConfig.CancelKey) && !ChatOpen(hud))))
            {
                CancelPointing(lp);
                pointing = false;
            }

            UpdateWorldEmojis(lp);
            UpdateHint(hud, pointing && can);

            if (!can)
            {
                HideButton();
                return;
            }

            // Impostor: em cima do botao de matar. Tripulante: em cima do botao de usar.
            bool impostor = lp.Data.Role != null && lp.Data.Role.IsImpostor;
            Transform anchor = ChooseAnchor(hud, impostor);
            if (anchor == null)
            {
                HideButton();
                return;
            }
            ShowButton(hud, anchor);

            if (_open) UpdateWheelTransform(lp);
            if (_open) UpdateWheelHover();

            if (Input.GetMouseButtonDown(0))
            {
                Vector3 ui = hud.UICamera.ScreenToWorldPoint(Input.mousePosition);

                if (_open)
                {
                    Vector3 world = Camera.main.ScreenToWorldPoint(Input.mousePosition);
                    int idx = HitWheel(world);
                    CloseWheel();
                    if (idx >= 0) Select(lp, idx);
                }
                else if (Hit(_btnSr, ui))
                {
                    OpenWheel(lp);
                }
            }

            // A mao de apontar do jogador local segue o mouse: avisa os outros jogadores
            // (so envia quando o mouse mexe de verdade, ou a cada 0,5s para manter a mao na tela dos outros)
            if (pointing && _active.TryGetValue(lp.PlayerId, out mine) && mine.FollowMouse)
            {
                float moved = (mine.Target - _lastSentTarget).magnitude;
                float since = Time.time - _lastNet;
                if ((moved > 0.3f && since > 0.15f) || since > 0.5f)
                {
                    _lastNet = Time.time;
                    _lastSentTarget = mine.Target;
                    EmojiNet.Send(EmojiType.Apontar, mine.Target, 8, false);
                }
            }
        }

        private static bool Hit(SpriteRenderer sr, Vector3 world)
        {
            if (sr == null || !sr.gameObject.activeInHierarchy) return false;
            Bounds b = sr.bounds;
            return world.x >= b.min.x && world.x <= b.max.x && world.y >= b.min.y && world.y <= b.max.y;
        }

        // ---------------------------------------------------------------- Textos (credito e aviso)

        private static TextMeshPro MakeLabel(HudManager hud, string name, float fontSize)
        {
            // Clona o texto de um botao so para herdar a fonte do jogo
            var src = hud.KillButton != null ? hud.KillButton.buttonLabelText : null;
            if (src == null) return null;

            var t = Object.Instantiate(src, hud.transform);
            t.gameObject.name = name;
            t.gameObject.layer = UiLayer(hud);
            t.alignment = TextAlignmentOptions.Center;
            t.enableWordWrapping = false;
            t.fontSize = fontSize;

            var translator = t.GetComponent<TextTranslatorTMP>();
            if (translator != null) Object.Destroy(translator);
            return t;
        }

        // "Feito por Dash" (Dash em ciano), fixo em cima do botao de emoji
        private static void UpdateCredit(HudManager hud, Transform parent, Vector3 buttonLocalPos, float scale)
        {
            if (_credit == null)
            {
                _credit = MakeLabel(hud, "EmojiCredit", EmojiConfig.CreditFontSize);
                if (_credit == null) return;
                _credit.text = "Feito por <color=#00FFFF>Dash</color>";
                _creditBase = _credit.transform.localScale;
            }

            _credit.gameObject.SetActive(true);
            _credit.gameObject.layer = UiLayer(hud);
            if (_credit.transform.parent != parent) _credit.transform.SetParent(parent, false);

            _credit.transform.localPosition = new Vector3(
                buttonLocalPos.x, buttonLocalPos.y + EmojiConfig.CreditOffsetY * scale, buttonLocalPos.z - 0.1f);
            _credit.transform.localScale = _creditBase * scale;
        }

        // "Aperte X para cancelar o emote" em baixo da tela
        private static void UpdateHint(HudManager hud, bool show)
        {
            if (!show)
            {
                HideHint();
                return;
            }

            if (_hint == null)
            {
                _hint = MakeLabel(hud, "EmojiHint", EmojiConfig.HintFontSize);
                if (_hint == null) return;
                _hint.text = "Aperte " + EmojiConfig.CancelKey + " para cancelar o emote";
                _hintBase = _hint.transform.localScale;
            }

            _hint.gameObject.SetActive(true);

            float uiSize = hud.UICamera.orthographicSize;
            float k = uiSize / EmojiConfig.BaseCameraSize;
            float zPos = hud.KillButton != null ? hud.KillButton.transform.localPosition.z : -10f;
            _hint.transform.localPosition = new Vector3(0f, -uiSize * EmojiConfig.HintY, zPos);
            _hint.transform.localScale = _hintBase * k;
        }

        private static void HideHint()
        {
            if (_hint != null) _hint.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- Botao que abre a roda

        // O botao de emoji fica sempre durante a partida: nao depende do botao de Usar/Matar estar visivel
        // (o de Usar so aparece perto de uma task).
        private static Transform CandidateAnchor(Transform t)
        {
            if (t == null) return null;

            int id = t.gameObject.GetInstanceID();
            bool active = t.gameObject.activeInHierarchy;
            if (active) _seenActive.Add(id);
            else RefreshInactive(t);

            // So usa a posicao se ela for confiavel: botao ja apareceu alguma vez, ou tem posicao definida
            Vector3 lp = t.localPosition;
            bool placed = active || _seenActive.Contains(id) || Mathf.Abs(lp.x) + Mathf.Abs(lp.y) > 0.01f;
            if (!placed) return null;

            // Interface escondida (o container do botao esta desligado)
            if (t.parent != null && !t.parent.gameObject.activeInHierarchy) return null;
            return t;
        }

        // Botao desligado nao recebe o ajuste de posicao do jogo: pede o ajuste na mao
        private static void RefreshInactive(Transform t)
        {
            try
            {
                var ap = t.GetComponent<AspectPosition>();
                if (ap != null) ap.AdjustPosition();
            }
            catch (System.Exception)
            {
            }
        }

        private static Transform ChooseAnchor(HudManager hud, bool impostor)
        {
            Transform kill = hud.KillButton != null ? hud.KillButton.transform : null;
            Transform use = hud.UseButton != null ? hud.UseButton.transform : null;

            Transform anchor = CandidateAnchor(impostor ? kill : use);
            if (anchor == null && impostor) anchor = CandidateAnchor(use);   // reserva

            // Registra no log (so quando muda) para ajudar a achar problemas
            string msg = "impostor=" + impostor + " ancora=" + (anchor != null ? anchor.name : "nenhuma")
                         + " matarAtivo=" + (kill != null && kill.gameObject.activeInHierarchy)
                         + " usarAtivo=" + (use != null && use.gameObject.activeInHierarchy);
            if (msg != _lastAnchorLog)
            {
                _lastAnchorLog = msg;
                EmojiPlugin.LogSource.LogInfo(msg);
            }
            return anchor;
        }

        // Se algum botao (ex.: o do detetive) estiver no lugar do emoji, sobe o botao de emoji para cima dele
        private static void AvoidOverlap(HudManager hud, float worldSize, float ps)
        {
            var others = new Component[]
            {
                hud.UseButton, hud.KillButton, hud.ReportButton,
                hud.SabotageButton, hud.AbilityButton, hud.ImpostorVentButton
            };

            for (int iter = 0; iter < 6; iter++)
            {
                Vector3 c = _btnGo.transform.position;
                float half = worldSize * 0.5f;
                float minX = c.x - half, maxX = c.x + half, minY = c.y - half;
                float maxY = c.y + half;

                float shift = 0f;
                foreach (var comp in others)
                {
                    if (comp == null || !comp.gameObject.activeInHierarchy) continue;

                    var srs = comp.GetComponentsInChildren<SpriteRenderer>();
                    for (int i = 0; i < srs.Length; i++)
                    {
                        var sr = srs[i];
                        if (sr == null || sr.sprite == null || !sr.gameObject.activeInHierarchy) continue;

                        Bounds b = sr.bounds;
                        if (b.size.x > 2.5f || b.size.y > 2.5f) continue;   // ignora imagens enormes (fundos)

                        bool overlap = minX < b.max.x && maxX > b.min.x && minY < b.max.y && maxY > b.min.y;
                        if (!overlap) continue;

                        float need = b.max.y + 0.06f - minY;
                        if (need > shift) shift = need;
                    }
                }

                if (shift <= 0f || shift > 3f) break;

                Vector3 lp = _btnGo.transform.localPosition;
                _btnGo.transform.localPosition = new Vector3(lp.x, lp.y + shift / ps, lp.z);
            }
        }

        private static void ShowButton(HudManager hud, Transform anchor)
        {
            if (_btnGo == null)
            {
                _btnGo = new GameObject("EmojiButton");
                _btnSr = _btnGo.AddComponent<SpriteRenderer>();
                _btnSr.sprite = EmojiSprites.Get(EmojiConfig.ButtonIcon);
                _btnSr.sortingOrder = 200;
            }

            _btnGo.SetActive(true);
            _btnGo.layer = UiLayer(hud);   // so a camera da interface desenha

            // O botao fica na mesma hierarquia do botao de Usar / Matar (como "irmao" dele),
            // entao se move junto com a interface e fica fixo na tela.
            Transform parent = anchor.parent;
            if (_btnGo.transform.parent != parent) _btnGo.transform.SetParent(parent, false);

            float s = Mathf.Clamp(Mathf.Abs(anchor.lossyScale.x), 0.5f, 2f);
            float ps = parent != null ? Mathf.Max(0.0001f, Mathf.Abs(parent.lossyScale.x)) : 1f;
            float k = s / ps;

            Vector3 lp = anchor.localPosition;
            Vector3 pos = new Vector3(lp.x, lp.y + EmojiConfig.ButtonOffsetY * k, lp.z - 0.5f);
            _btnGo.transform.localPosition = pos;
            _btnGo.transform.localScale = Vector3.one * (EmojiConfig.ButtonSize * k);

            AvoidOverlap(hud, EmojiConfig.ButtonSize * s, ps);

            UpdateCredit(hud, parent, _btnGo.transform.localPosition, k);
        }

        private static void HideButton()
        {
            CloseWheel();
            if (_btnGo != null) _btnGo.SetActive(false);
            if (_credit != null) _credit.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- Roda de emojis (em volta do personagem)

        private static void OpenWheel(PlayerControl lp)
        {
            if (_wheelGo == null) BuildWheel();
            _wheelGo.SetActive(true);
            _open = true;
            UpdateWheelTransform(lp);
        }

        private static void CloseWheel()
        {
            _open = false;
            if (_wheelGo != null) _wheelGo.SetActive(false);
        }

        private static void BuildWheel()
        {
            int layer = WorldLayer(HudManager.Instance);
            _wheelGo = new GameObject("EmojiWheel");
            _wheelGo.layer = layer;
            Object.DontDestroyOnLoad(_wheelGo);

            var bg = new GameObject("bg");
            bg.layer = layer;
            bg.transform.SetParent(_wheelGo.transform, false);
            var bgSr = bg.AddComponent<SpriteRenderer>();
            bgSr.sprite = EmojiSprites.Circle();
            bgSr.sortingOrder = EmojiConfig.WheelSortingOrder - 1;
            bg.transform.localScale = Vector3.one * (EmojiConfig.WheelRadius * 2f + EmojiConfig.WheelIconSize + 0.4f);

            for (int i = 0; i < EmojiConfig.Count; i++)
            {
                var go = new GameObject("icon" + i);
                go.layer = layer;
                go.transform.SetParent(_wheelGo.transform, false);

                float ang = (90f - i * (360f / EmojiConfig.Count)) * Mathf.Deg2Rad;
                go.transform.localPosition = new Vector3(
                    Mathf.Cos(ang) * EmojiConfig.WheelRadius,
                    Mathf.Sin(ang) * EmojiConfig.WheelRadius, -0.1f);
                go.transform.localScale = Vector3.one * EmojiConfig.WheelIconSize;

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = EmojiSprites.Get(i);
                sr.sortingOrder = EmojiConfig.WheelSortingOrder;
                _wheelIcons[i] = sr;
            }
        }

        // A roda acompanha o personagem e mantem o mesmo tamanho na tela, mesmo com zoom
        private static void UpdateWheelTransform(PlayerControl lp)
        {
            if (_wheelGo == null || Camera.main == null) return;
            Vector3 p = lp.transform.position;
            float k = Camera.main.orthographicSize / EmojiConfig.BaseCameraSize;
            _wheelGo.transform.position = new Vector3(p.x, p.y, -5f);
            _wheelGo.transform.localScale = Vector3.one * k;
        }

        private static int HitWheel(Vector3 world)
        {
            for (int i = 0; i < EmojiConfig.Count; i++)
                if (_wheelIcons[i] != null && Hit(_wheelIcons[i], world)) return i;
            return -1;
        }

        // O emoji sob o mouse aumenta um pouco
        private static void UpdateWheelHover()
        {
            if (Camera.main == null) return;
            Vector3 world = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            int hover = HitWheel(world);
            for (int i = 0; i < EmojiConfig.Count; i++)
            {
                if (_wheelIcons[i] == null) continue;
                float k = i == hover ? 1.22f : 1f;
                _wheelIcons[i].transform.localScale = Vector3.one * (EmojiConfig.WheelIconSize * k);
            }
        }

        // ---------------------------------------------------------------- Escolha do emoji

        private static void Select(PlayerControl lp, int idx)
        {
            if (Time.time < _nextAllowed) return;
            _nextAllowed = Time.time + EmojiConfig.Cooldown;

            var type = (EmojiType)idx;

            if (type == EmojiType.Apontar)
            {
                // A mao segue o mouse e fica ate apertar a tecla de cancelar
                Vector2 target = MouseWorld();
                var e = Show(lp, type, target, Forever);
                e.FollowMouse = true;
                EmojiNet.Send(type, target, 8, true);
                return;
            }

            Show(lp, type, Vector2.zero, EmojiConfig.ShowTime);
            EmojiNet.Send(type, Vector2.zero, (byte)(EmojiConfig.ShowTime * 10f), true);
        }

        private static Vector2 MouseWorld()
        {
            Vector3 w = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            return new Vector2(w.x, w.y);
        }

        // ---------------------------------------------------------------- Emojis no mapa

        public static void ShowRemote(PlayerControl pc, EmojiType type, Vector2 target, float duration)
        {
            if (pc == null || pc.AmOwner) return;
            if (!InMatch()) return;

            ActiveEmoji existing;
            if (type == EmojiType.Apontar && _active.TryGetValue(pc.PlayerId, out existing) && existing.Type == type)
            {
                // atualizacao da mao de apontar: so move o alvo e estende o tempo
                existing.Target = target;
                existing.Until = Time.time + duration + 0.3f;
                return;
            }
            Show(pc, type, target, type == EmojiType.Apontar ? duration + 0.3f : duration);
        }

        public static void CancelRemote(PlayerControl pc)
        {
            if (pc == null || pc.AmOwner) return;
            Remove(pc.PlayerId);
        }

        private static void CancelPointing(PlayerControl lp)
        {
            Remove(lp.PlayerId);
            EmojiNet.SendCancel();
        }

        private static ActiveEmoji Show(PlayerControl pc, EmojiType type, Vector2 target, float duration)
        {
            ActiveEmoji e;
            if (_active.TryGetValue(pc.PlayerId, out e))
            {
                if (e.Type == type && type == EmojiType.Apontar)
                {
                    e.Target = target;
                    e.Until = Time.time + duration;
                    return e;
                }
                Remove(pc.PlayerId);
            }

            e = new ActiveEmoji
            {
                Player = pc,
                Type = type,
                Target = target,
                Born = Time.time,
                Until = Time.time + duration,
            };
            e.Go = new GameObject("Emoji_" + type);
            e.Go.layer = WorldLayer(HudManager.Instance);
            e.Sr = e.Go.AddComponent<SpriteRenderer>();
            e.Sr.sprite = EmojiSprites.Get((int)type);
            e.Sr.sortingOrder = EmojiConfig.WorldSortingOrder;   // sempre na frente de tudo no mapa
            e.Go.transform.localScale = Vector3.zero;
            _active[pc.PlayerId] = e;
            return e;
        }

        private static void Remove(byte id)
        {
            ActiveEmoji e;
            if (!_active.TryGetValue(id, out e)) return;
            if (e.Go != null) Object.Destroy(e.Go);
            _active.Remove(id);
        }

        public static void ClearAll()
        {
            foreach (var e in _active.Values)
                if (e.Go != null) Object.Destroy(e.Go);
            _active.Clear();
            CloseWheel();
            HideHint();
        }

        // Um emoji de outro jogador so aparece se voce consegue ver aquele jogador
        // (dentro do seu raio de visao e sem parede no meio). Assim ele nao entrega onde o jogador esta.
        private static bool CanSee(PlayerControl lp, Vector2 point)
        {
            try
            {
                Vector2 a = lp.GetTruePosition();
                Vector2 d = point - a;
                float dist = d.magnitude;

                float radius = ShipStatus.Instance.CalculateLightRadius(lp.Data);
                if (dist > radius * 1.05f) return false;
                if (dist < 0.05f) return true;

                return !PhysicsHelpers.AnyNonTriggersBetween(a, d.normalized, dist, Constants.ShadowMask);
            }
            catch (System.Exception)
            {
                return true;
            }
        }

        private static void UpdateWorldEmojis(PlayerControl lp)
        {
            if (_active.Count == 0) return;

            float now = Time.time;
            List<byte> dead = null;

            foreach (var kv in _active)
            {
                var e = kv.Value;
                var pc = e.Player;

                if (pc == null || pc.Data == null || pc.Data.IsDead || now >= e.Until || e.Go == null)
                {
                    if (dead == null) dead = new List<byte>();
                    dead.Add(kv.Key);
                    continue;
                }

                bool pointing = e.Type == EmojiType.Apontar;
                Vector3 p = pc.transform.position;

                bool visible = pc.AmOwner || CanSee(lp, new Vector2(p.x, p.y));
                e.Go.SetActive(visible);
                if (!visible) continue;

                float age = now - e.Born;
                float left = e.Until - now;

                // Entrada com "pulinho" e saida suave
                float t = Mathf.Clamp01(age / 0.2f);
                float pop = 1f + 2.2f * Mathf.Pow(t - 1f, 3f) + 1.2f * Mathf.Pow(t - 1f, 2f);
                float size = pointing ? EmojiConfig.PointIconSize : EmojiConfig.WorldIconSize;
                e.Go.transform.localScale = Vector3.one * (size * Mathf.Max(0.01f, pop));
                e.Sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(left / 0.4f));

                if (pointing)
                {
                    if (e.FollowMouse) e.Target = MouseWorld();

                    Vector2 dir = e.Target - new Vector2(p.x, p.y);
                    if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
                    dir.Normalize();

                    float angle;
                    if (dir.x >= 0f)
                    {
                        e.Sr.flipX = false;
                        angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                    }
                    else
                    {
                        e.Sr.flipX = true;
                        angle = Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg;
                    }

                    e.Go.transform.position = new Vector3(
                        p.x + dir.x * EmojiConfig.PointDistance,
                        p.y + dir.y * EmojiConfig.PointDistance + EmojiConfig.PointOffsetY,
                        -5f);
                    e.Go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                }
                else
                {
                    // Fica acima do personagem e acompanha ele
                    float bob = Mathf.Sin(age * 4f) * 0.04f;
                    e.Go.transform.position = new Vector3(p.x, p.y + EmojiConfig.HeadOffsetY + bob, -5f);
                    e.Go.transform.rotation = Quaternion.identity;
                }
            }

            if (dead != null)
                foreach (var id in dead) Remove(id);
        }
    }
}
