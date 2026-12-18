using System.Collections.Generic;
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
        public Vector2 Target;      // usado pelo emoji de apontar
        public bool FollowMouse;    // so no jogador local, no PC
    }

    internal static class EmojiManager
    {
        private static readonly Dictionary<byte, ActiveEmoji> _active = new Dictionary<byte, ActiveEmoji>();

        private static GameObject _btnGo;
        private static SpriteRenderer _btnSr;

        private static GameObject _wheelGo;
        private static readonly SpriteRenderer[] _wheelIcons = new SpriteRenderer[EmojiConfig.Count];
        private static bool _open;

        private static float _nextAllowed;
        private static bool _pointArmed;     // celular: esperando o toque para apontar
        private static float _armUntil;
        private static float _lastNet;

        private static bool IsMobile => Application.isMobilePlatform;

        // ---------------------------------------------------------------- Loop principal

        public static void Tick()
        {
            var hud = HudManager.Instance;
            var lp = PlayerControl.LocalPlayer;
            if (hud == null || lp == null || lp.Data == null || hud.UICamera == null) return;

            UpdateWorldEmojis(hud);

            bool canUse = !lp.Data.IsDead
                          && MeetingHud.Instance == null
                          && ExileController.Instance == null
                          && Minigame.Instance == null;

            if (!canUse)
            {
                CloseWheel();
                if (_btnGo != null) _btnGo.SetActive(false);
                _pointArmed = false;
                return;
            }

            // Impostor: em cima do botao de matar. Tripulante: em cima do botao de usar.
            bool impostor = lp.Data.Role != null && lp.Data.Role.IsImpostor;
            Transform anchor = impostor ? hud.KillButton.transform : hud.UseButton.transform;
            EnsureButton(anchor);

            Vector2 screenPos;
            bool down = PointerDown(out screenPos);

            if (_open) UpdateWheelHover(hud);

            if (down)
            {
                Vector3 ui = hud.UICamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 0f));

                if (_open)
                {
                    int idx = HitWheel(ui);
                    CloseWheel();
                    if (idx >= 0) Select(lp, idx);
                }
                else if (_btnGo.activeInHierarchy && Hit(_btnSr, ui))
                {
                    OpenWheel(hud, anchor);
                }
                else if (IsMobile)
                {
                    HandleMobileTap(hud, lp, screenPos, ui);
                }
            }

            // Apontar no PC: o emoji do jogador local segue o mouse
            ActiveEmoji mine;
            if (_active.TryGetValue(lp.PlayerId, out mine) && mine.FollowMouse && Time.time - _lastNet > 0.12f)
            {
                _lastNet = Time.time;
                EmojiNet.Send(EmojiType.Apontar, mine.Target, 8, false);
            }
        }

        // ---------------------------------------------------------------- Entrada (mouse e toque)

        private static bool PointerDown(out Vector2 pos)
        {
            pos = Vector2.zero;
            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    if (t.phase == TouchPhase.Began)
                    {
                        pos = t.position;
                        return true;
                    }
                }
                return false;
            }
            if (Input.GetMouseButtonDown(0))
            {
                pos = Input.mousePosition;
                return true;
            }
            return false;
        }

        private static bool Hit(SpriteRenderer sr, Vector3 world)
        {
            if (sr == null || !sr.gameObject.activeInHierarchy) return false;
            Bounds b = sr.bounds;
            return world.x >= b.min.x && world.x <= b.max.x && world.y >= b.min.y && world.y <= b.max.y;
        }

        // ---------------------------------------------------------------- Botao de emoji

        private static void EnsureButton(Transform anchor)
        {
            if (_btnGo == null)
            {
                _btnGo = new GameObject("EmojiButton");
                _btnSr = _btnGo.AddComponent<SpriteRenderer>();
                _btnSr.sprite = EmojiSprites.Get(EmojiConfig.ButtonIcon);
                _btnSr.sortingOrder = 200;
            }

            _btnGo.SetActive(true);

            if (_btnGo.transform.parent != anchor)
            {
                _btnGo.transform.SetParent(anchor, false);
                _btnGo.layer = anchor.gameObject.layer;
            }

            // Compensa a escala do botao-pai para o tamanho final ficar certo
            float s = Mathf.Max(0.0001f, anchor.lossyScale.x);
            _btnGo.transform.localScale = Vector3.one * (EmojiConfig.ButtonSize / s);
            _btnGo.transform.localPosition = new Vector3(0f, EmojiConfig.ButtonOffsetY / s, -0.5f);
        }

        // ---------------------------------------------------------------- Roda de emojis

        private static void OpenWheel(HudManager hud, Transform anchor)
        {
            if (_wheelGo == null) BuildWheel(anchor.gameObject.layer);

            Vector3 cam = hud.UICamera.transform.position;
            _wheelGo.transform.position = new Vector3(cam.x, cam.y, _btnGo.transform.position.z - 1f);
            _wheelGo.SetActive(true);
            _open = true;
        }

        private static void CloseWheel()
        {
            _open = false;
            if (_wheelGo != null) _wheelGo.SetActive(false);
        }

        private static void BuildWheel(int layer)
        {
            _wheelGo = new GameObject("EmojiWheel");
            _wheelGo.layer = layer;
            Object.DontDestroyOnLoad(_wheelGo);

            var bg = new GameObject("bg");
            bg.layer = layer;
            bg.transform.SetParent(_wheelGo.transform, false);
            var bgSr = bg.AddComponent<SpriteRenderer>();
            bgSr.sprite = EmojiSprites.Circle();
            bgSr.sortingOrder = 400;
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
                sr.sortingOrder = 401;
                _wheelIcons[i] = sr;
            }
        }

        private static int HitWheel(Vector3 ui)
        {
            for (int i = 0; i < EmojiConfig.Count; i++)
                if (_wheelIcons[i] != null && Hit(_wheelIcons[i], ui)) return i;
            return -1;
        }

        // No PC, o emoji sob o mouse aumenta um pouco
        private static void UpdateWheelHover(HudManager hud)
        {
            if (IsMobile || Input.touchCount > 0) return;
            Vector3 ui = hud.UICamera.ScreenToWorldPoint(Input.mousePosition);
            int hover = HitWheel(ui);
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
                if (IsMobile)
                {
                    // Celular: espera um toque na tela (fora dos botoes e do joystick)
                    _pointArmed = true;
                    _armUntil = Time.time + 6f;
                }
                else
                {
                    // PC: a mao segue o mouse
                    Vector2 target = MouseWorld();
                    var e = Show(lp, type, target, EmojiConfig.PointTime);
                    e.FollowMouse = true;
                    EmojiNet.Send(type, target, 8, true);
                }
                return;
            }

            Show(lp, type, Vector2.zero, EmojiConfig.ShowTime);
            EmojiNet.Send(type, Vector2.zero, (byte)(EmojiConfig.ShowTime * 10f), true);
        }

        // Celular: toque na tela define para onde a mao aponta
        private static void HandleMobileTap(HudManager hud, PlayerControl lp, Vector2 screenPos, Vector3 ui)
        {
            if (!_pointArmed || Time.time > _armUntil) return;

            // Andando (joystick em uso): ignora
            if (hud.joystick != null && hud.joystick.DeltaL.sqrMagnitude > 0.04f) return;

            // Toque em cima de algum botao da tela: ignora
            if (IsOverHudButton(hud, ui)) return;

            Vector2 target = Camera.main.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 0f));
            Show(lp, EmojiType.Apontar, target, EmojiConfig.PointTime);
            EmojiNet.Send(EmojiType.Apontar, target, (byte)(EmojiConfig.PointTime * 10f), true);
            _armUntil = Time.time + EmojiConfig.PointTime; // permite apontar de novo enquanto a mao esta na tela
        }

        private static bool IsOverHudButton(HudManager hud, Vector3 ui)
        {
            var list = new Component[] { hud.UseButton, hud.KillButton, hud.ReportButton, hud.SabotageButton };
            foreach (var c in list)
            {
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                var srs = c.GetComponentsInChildren<SpriteRenderer>();
                for (int i = 0; i < srs.Length; i++)
                    if (Hit(srs[i], ui)) return true;
            }
            return _btnSr != null && Hit(_btnSr, ui);
        }

        private static Vector2 MouseWorld()
        {
            Vector3 w = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            return new Vector2(w.x, w.y);
        }

        // ---------------------------------------------------------------- Emojis no mundo

        public static void ShowRemote(PlayerControl pc, EmojiType type, Vector2 target, float duration)
        {
            if (pc == null || pc.AmOwner) return;

            ActiveEmoji existing;
            if (type == EmojiType.Apontar && _active.TryGetValue(pc.PlayerId, out existing) && existing.Type == type)
            {
                // atualizacao da mao de apontar: so move o alvo e estende o tempo
                existing.Target = target;
                existing.Until = Time.time + duration + 0.3f;
                return;
            }
            Show(pc, type, target, duration);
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

            e = new ActiveEmoji { Player = pc, Type = type, Target = target, Born = Time.time, Until = Time.time + duration };
            e.Go = new GameObject("Emoji_" + type);
            e.Sr = e.Go.AddComponent<SpriteRenderer>();
            e.Sr.sprite = EmojiSprites.Get((int)type);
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
            _pointArmed = false;
            CloseWheel();
        }

        private static void UpdateWorldEmojis(HudManager hud)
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

                float age = now - e.Born;
                float left = e.Until - now;

                // Entrada com "pulinho" e saida suave
                float t = Mathf.Clamp01(age / 0.2f);
                float pop = 1f + 2.2f * Mathf.Pow(t - 1f, 3f) + 1.2f * Mathf.Pow(t - 1f, 2f);
                float scale = EmojiConfig.WorldIconSize * Mathf.Max(0.01f, pop);
                e.Go.transform.localScale = Vector3.one * scale;
                e.Sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(left / 0.4f));

                // Fica sempre por cima do personagem, mas abaixo da sombra (nao aparece no escuro)
                var body = pc.GetComponentInChildren<SpriteRenderer>();
                if (body != null)
                {
                    e.Sr.sortingLayerID = body.sortingLayerID;
                    int order = body.sortingOrder + 50;
                    if (hud.ShadowQuad != null && hud.ShadowQuad.sortingLayerID == body.sortingLayerID
                        && order >= hud.ShadowQuad.sortingOrder)
                        order = hud.ShadowQuad.sortingOrder - 1;
                    e.Sr.sortingOrder = order;
                }

                Vector3 p = pc.transform.position;

                if (e.Type == EmojiType.Apontar)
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
                        p.y + dir.y * EmojiConfig.PointDistance + 0.25f,
                        p.z - 0.1f);
                    e.Go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                }
                else
                {
                    float bob = Mathf.Sin(age * 4f) * 0.05f;
                    e.Go.transform.position = new Vector3(p.x, p.y + EmojiConfig.HeadOffsetY + bob, p.z - 0.1f);
                    e.Go.transform.rotation = Quaternion.identity;
                }
            }

            if (dead != null)
                foreach (var id in dead) Remove(id);
        }
    }
}
