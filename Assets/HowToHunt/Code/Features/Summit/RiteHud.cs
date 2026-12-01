using HowToHunt.Core;
using HowToHunt.Hunting;
using HowToHunt.Player;
using HowToHunt.Sim.Hunting;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HowToHunt.Summit
{
    /// <summary>
    /// The Yeti's rite on screen: a big announcement for each moment ("HIDE BEHIND A PILLAR!"), a line about your jaw
    /// trap while the fight is on, and the frost on your view while you are chilled or frozen. Texts change only when
    /// what they say changes; no allocation per frame.
    /// </summary>
    public sealed class RiteHud : MonoBehaviour
    {
        private const float ShowSeconds = 3.6f, FadeSeconds = 0.6f, AnnounceRange = 220f;
        private static readonly Color TitleColor = new Color(0.82f, 0.95f, 1f, 1f), SubColor = new Color(0.95f, 0.92f, 0.82f, 1f);
        private static readonly Color Warn = new Color(1f, 0.78f, 0.5f, 1f);
        private static readonly Color Frost = new Color(0.78f, 0.92f, 1f, 1f);

        private TextMeshProUGUI _title, _sub, _trap;
        private Image _frost;
        private float _shownAt = -100f;
        private bool _rainSaid, _frostSaid;
        private int _trapLine = -1, _trapKills = -1;

        private void Awake()
        {
            _title = Hud.Text("Rite Title", new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), 52f, TextAlignmentOptions.Center, TitleColor);
            _title.rectTransform.sizeDelta = new Vector2(1400f, 80f);
            UiFonts.Use(_title).fontSize = 58f * Hud.TextScale;
            _title.outlineWidth = 0.3f;
            _title.outlineColor = new Color32(10, 18, 28, 255);
            _sub = Hud.Text("Rite Subtitle", new Vector2(0.5f, 0.5f), new Vector2(0f, 135f), 28f, TextAlignmentOptions.Center, SubColor);
            _sub.rectTransform.sizeDelta = new Vector2(1400f, 44f);
            _sub.outlineWidth = 0.2f;
            _sub.outlineColor = new Color32(10, 14, 20, 255);
            _trap = Hud.Text("Rite Trap", new Vector2(0.5f, 0f), new Vector2(0f, 150f), 24f, TextAlignmentOptions.Center, SubColor);
            _trap.rectTransform.sizeDelta = new Vector2(1000f, 36f);
            _trap.outlineWidth = 0.2f;
            _trap.outlineColor = new Color32(10, 14, 20, 255);
            foreach (TextMeshProUGUI t in new[] { _title, _sub, _trap }) { t.raycastTarget = false; t.gameObject.SetActive(false); }

            _frost = Hud.Rect("Rite Frost", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(Frost.r, Frost.g, Frost.b, 0f));
            RectTransform rt = _frost.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _frost.raycastTarget = false;
            _frost.transform.SetAsFirstSibling(); // under the rest of the HUD
            _frost.gameObject.SetActive(false);

            YetiRite.Cued += OnCue;
            YetiRite.Changed += OnChanged;
        }

        private void OnDestroy()
        {
            YetiRite.Cued -= OnCue;
            YetiRite.Changed -= OnChanged;
        }

        private void OnChanged()
        {
            if (YetiRite.Phase == RitePhase.Waking) { _rainSaid = false; _frostSaid = false; }
        }

        private void OnCue(RiteCue cue, Vector3 at, float seconds)
        {
            Camera cam = Camera.main;
            if (cam == null || (cam.transform.position - at).sqrMagnitude > AnnounceRange * AnnounceRange) return;
            string interact = KeyBindings.DisplayName(GameAction.Interact);
            switch (cue)
            {
                case RiteCue.Wake: Announce("THE YETI AWAKENS", $"Take a jaw trap at the pyramid ({interact}) and lure it on: its heart is bared", false); break;
                case RiteCue.Wolves: Announce("THE PACK ANSWERS", "Frost wolves come over the edge: their kills recharge your trap", false); break;
                case RiteCue.Rain:
                    if (_rainSaid) break;
                    _rainSaid = true;
                    Announce("ICE FALLS FROM THE STORM", "Watch for the shadows, or shoot the ice before it lands", false);
                    break;
                case RiteCue.Frost:
                    if (_frostSaid) break;
                    _frostSaid = true;
                    Announce("FROST UNDER YOUR FEET", "Get out of the white rings before they burst", false);
                    break;
                case RiteCue.RoarCharge: Announce("HIDE BEHIND A PILLAR!", "The Yeti draws the storm in", true); break;
                case RiteCue.Guardians: Announce("THE ICE GUARDIANS RISE", "The Yeti watches from its pyramid: bring its guardians down", true); break;
                case RiteCue.GuardiansDown: Announce("THE SACRED FIRE BURNS", "Go to a brazier by the pyramid: healed and warm", false); break;
                case RiteCue.Trapped: Announce("ITS HEART IS BARED!", "Shoot the glowing heart", true); break;
                case RiteCue.FinalPhase: Announce("THE YETI IS ENRAGED", "One last stand", true); break;
                case RiteCue.Victory: Announce("THE YETI HAS FALLEN", "The storm dies down", false); break;
                case RiteCue.Reset: Announce("THE YETI RETURNS TO ITS WATCH", "Wake it again at the pyramid when you are ready", false); break;
            }
        }

        private void Announce(string title, string sub, bool urgent)
        {
            _title.SetText(title);
            _title.color = urgent ? Warn : TitleColor;
            _sub.SetText(sub);
            _shownAt = Time.time;
            _title.gameObject.SetActive(true);
            _sub.gameObject.SetActive(true);
        }

        private void Update()
        {
            // The announcement fades out.
            float e = Time.time - _shownAt;
            if (_title.gameObject.activeSelf)
            {
                if (e > ShowSeconds) { _title.gameObject.SetActive(false); _sub.gameObject.SetActive(false); }
                else
                {
                    float a = 1f - Mathf.Clamp01((e - (ShowSeconds - FadeSeconds)) / FadeSeconds);
                    _title.alpha = a;
                    _sub.alpha = a;
                }
            }
            TrapLine();
            FrostView();
        }

        private void TrapLine()
        {
            int line = 0, kills = 0;
            RiteArena arena = RiteArena.Current;
            PlayerMotor me = PlayerMotor.Local;
            if (arena != null && me != null && YetiRite.Active && YetiRite.Phase != RitePhase.Waking
                && arena.OnSummit(me.transform.position - Vector3.up * MovementCvars.Config.HullHalfExtents.Y, 6f))
            {
                if (YetiRite.LocalCarrying) line = 1;
                else if (YetiRite.LocalSet) line = 2;
                else if (YetiRite.LocalKillsLeft > 0) { line = 3; kills = YetiRite.LocalKillsLeft; }
                else line = 4;
            }
            if (line == _trapLine && kills == _trapKills) return;
            _trapLine = line;
            _trapKills = kills;
            _trap.gameObject.SetActive(line != 0);
            switch (line)
            {
                case 1: _trap.SetText("Jaw trap in hand: set it in the Yeti's path"); break;
                case 2: _trap.SetText("Your jaw trap is set"); break;
                case 3: _trap.SetText(kills == 1 ? "Jaw trap: 1 more kill to take another" : $"Jaw trap: {kills} more kills to take another"); break;
                case 4: _trap.SetText("A jaw trap waits for you at the pyramid"); break;
            }
        }

        /// <summary>Frost creeps over the view while you are chilled, and covers it while you are frozen.</summary>
        private void FrostView()
        {
            PlayerMotor me = PlayerMotor.Local;
            float target = 0f;
            if (me != null)
            {
                var s = me.State;
                if (s.FrozenTime > 0f) target = 0.45f;
                else if (s.ChillTime > 0f) target = 0.14f + 0.08f * Mathf.Clamp01(s.ChillTime);
            }
            Color c = _frost.color;
            float a = Mathf.MoveTowards(c.a, target, Time.deltaTime * (target > c.a ? 3f : 0.8f));
            if (Mathf.Abs(a - c.a) < 0.0005f) return;
            c.a = a;
            _frost.color = c;
            bool on = a > 0.005f;
            if (_frost.gameObject.activeSelf != on) _frost.gameObject.SetActive(on);
        }
    }
}
