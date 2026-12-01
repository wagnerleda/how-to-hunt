using HowToHunt.Core;
using HowToHunt.Economy;
using HowToHunt.Hunting;
using HowToHunt.Player;
using UnityEngine;

namespace HowToHunt.Rope
{
    /// <summary>
    /// The Interact prompt for ropes (EconomyHud.TeammatePrompt / TeammateInteract): rope up with the teammate you look
    /// at, untie from your partner, or hoist the partner hanging off your rope. Prompt strings are built only when what
    /// they say changes (nothing allocated per frame).
    /// </summary>
    public static class RopeInteraction
    {
        private enum Kind : byte { None, Tie, Untie, Hoist, NeedRope }

        private const float AimCos = 0.906f; // within about 25 degrees of where you look

        private static Kind _kind;
        private static int _target = -1;
        private static Kind _shownKind;
        private static int _shownTarget = -2;
        private static string _text;

        public static string Prompt()
        {
            Evaluate(out _kind, out _target);
            if (_kind == Kind.None) return null;
            if (_kind != _shownKind || _target != _shownTarget)
            {
                _shownKind = _kind;
                _shownTarget = _target;
                string key = KeyBindings.DisplayName(GameAction.Interact);
                string name = Ropes.NameOf(_target);
                switch (_kind)
                {
                    case Kind.Tie: _text = $"[{key}] Rope up with {name}"; break;
                    case Kind.Untie: _text = $"[{key}] Untie the rope from {name}"; break;
                    case Kind.Hoist: _text = $"[Hold {key}] Hoist {name} (stay crouched)"; break;
                    default: _text = $"Buy a climbing rope at an outfitter to rope up with {name}"; break;
                }
            }
            return _text;
        }

        public static bool Interact()
        {
            switch (_kind)
            {
                case Kind.Tie: Ropes.Request(_target, true); return true;
                case Kind.Untie: Ropes.Request(_target, false); return true;
                case Kind.Hoist: return true; // held: the movement command carries it to the host
                default: return false;
            }
        }

        /// <summary>What Interact would do now, and with whom.</summary>
        private static void Evaluate(out Kind kind, out int target)
        {
            kind = Kind.None;
            target = -1;
            PlayerMotor me = PlayerMotor.Local;
            Camera cam = Camera.main;
            if (me == null || cam == null) return;
            int slot = Ropes.SlotOf(me.OwnerId);
            if (slot >= 0)
            {
                RopePair pair = Ropes.All[slot];
                PlayerMotor partner = Ropes.Motor(pair.Other(me.OwnerId));
                if (partner == null) return;
                // Your partner is below you on the rope (hanging or on the snow under the ledge): hoist them.
                if (me.State.OnGround && Ropes.Below(partner, me))
                {
                    kind = Kind.Hoist;
                    target = partner.OwnerId;
                    return;
                }
                if (Aimed(me, cam) == partner && !Ropes.Hangs(me, partner, pair.Length) && !Ropes.Hangs(partner, me, pair.Length))
                {
                    kind = Kind.Untie;
                    target = partner.OwnerId;
                }
                return;
            }
            PlayerMotor other = Aimed(me, cam);
            if (other == null || Ropes.SlotOf(other.OwnerId) >= 0) return;
            target = other.OwnerId;
            if (EconomyNet.Owns(EconomyNet.Local, UpgradeEffect.ClimbingRope)) kind = Kind.Tie;
            else if (ColdArea.Contains(me.transform.position)) kind = Kind.NeedRope; // a hint, only where ropes matter
        }

        /// <summary>The teammate on their feet you look at, within reach (null: none).</summary>
        private static PlayerMotor Aimed(PlayerMotor me, Camera cam)
        {
            Vector3 eye = cam.transform.position, fwd = cam.transform.forward;
            float reach = Ropes.Reach.Value;
            PlayerMotor best = null;
            float bestCos = AimCos;
            var all = PlayerMotor.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerMotor m = all[i];
                if (m == null || m == me) continue;
                PlayerHealth h = m.GetComponent<PlayerHealth>();
                if (h != null && h.Downed) continue;
                Vector3 to = m.transform.position - eye;
                float d = to.magnitude;
                if (d > reach + 0.5f || d < 0.01f) continue;
                float c = Vector3.Dot(to / d, fwd);
                if (c > bestCos) { bestCos = c; best = m; }
            }
            return best;
        }
    }
}
