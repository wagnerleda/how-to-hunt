using HowToHunt.Core;
using HowToHunt.Hunting;
using HowToHunt.Player;
using TMPro;
using UnityEngine;

namespace HowToHunt.Rope
{
    /// <summary>
    /// What the rope asks of you, under the crosshair: hanging, push forward to climb (your partner can hoist you);
    /// your partner hanging and you standing, crouch to hold them. Roping up and untying are announced. The line is
    /// rewritten only when what it says changes.
    /// </summary>
    public sealed class RopeHud : MonoBehaviour
    {
        private enum Line : byte { None, Hanging, Crouch }

        private static readonly Color Calm = new Color(0.95f, 0.92f, 0.82f, 1f);
        private static readonly Color Urgent = new Color(1f, 0.55f, 0.35f, 1f);

        private TextMeshProUGUI _text;
        private Line _shown;
        private int _shownPartner = -1;

        private void Awake()
        {
            _text = Hud.Text("Rope", new Vector2(0.5f, 0.5f), new Vector2(0f, -250f), 26f, TextAlignmentOptions.Center, Calm);
            _text.rectTransform.sizeDelta = new Vector2(1100f, 40f);
            _text.raycastTarget = false;
            _text.outlineWidth = 0.2f;
            _text.outlineColor = new Color32(20, 16, 12, 255);
            _text.gameObject.SetActive(false);
            Ropes.PairChanged += OnPairChanged;
        }

        private void OnDestroy() => Ropes.PairChanged -= OnPairChanged;

        private static void OnPairChanged(RopePair pair, bool roped)
        {
            PlayerMotor me = PlayerMotor.Local;
            if (me == null || !pair.Has(me.OwnerId)) return;
            string name = Ropes.NameOf(pair.Other(me.OwnerId));
            HuntFeedback.Message(roped ? $"Roped to {name}. If one of you falls, the other crouches to hold." : $"Untied from {name}.");
        }

        private void Update()
        {
            Line line = Line.None;
            int partnerId = -1;
            PlayerMotor me = PlayerMotor.Local;
            int slot = me != null ? Ropes.SlotOf(me.OwnerId) : -1;
            if (slot >= 0)
            {
                RopePair pair = Ropes.All[slot];
                partnerId = pair.Other(me.OwnerId);
                PlayerMotor partner = Ropes.Motor(partnerId);
                if (partner != null)
                {
                    if (Ropes.Hangs(me, partner, pair.Length)) line = Line.Hanging;
                    else if (me.State.OnGround && !me.State.Ducked && Ropes.Hangs(partner, me, pair.Length)) line = Line.Crouch;
                }
            }
            if (line == _shown && partnerId == _shownPartner) return;
            _shown = line;
            _shownPartner = partnerId;
            _text.gameObject.SetActive(line != Line.None);
            if (line == Line.None) return;
            string name = Ropes.NameOf(partnerId);
            if (line == Line.Hanging)
            {
                _text.color = Calm;
                _text.SetText($"Hanging on the rope: hold {KeyBindings.DisplayName(GameAction.Forward)} to climb ({name} can hoist you)");
            }
            else
            {
                _text.color = Urgent;
                _text.SetText($"{name} is hanging on your rope: CROUCH to hold them!");
            }
        }
    }
}
