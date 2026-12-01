using HowToHunt.Core;
using HowToHunt.Hunting;
using HowToHunt.Player;
using HowToHunt.Sim.Hunting;
using UnityEngine;

namespace HowToHunt.Summit
{
    /// <summary>
    /// The Interact prompt on the summit (EconomyHud.FeaturePrompt / FeatureInteract): wake the Yeti at its pyramid, take
    /// a jaw trap there, set the one you carry, take your set trap back. Prompt strings are built only when what they say
    /// changes (nothing allocated per frame).
    /// </summary>
    public static class RiteInteraction
    {
        private enum Kind : byte { None, Wake, Gone, TakeTrap, Recharging, SetTrap, TakeBack, OnPyramid }

        private const float PyramidReach = 3.5f, TrapReach = 2.2f;

        private static Kind _kind, _shownKind = (Kind)255;
        private static int _shownCount = -1;
        private static string _text;

        public static string Prompt()
        {
            int count;
            _kind = Evaluate(out count);
            if (_kind == Kind.None) return null;
            if (_kind == _shownKind && count == _shownCount) return _text;
            _shownKind = _kind;
            _shownCount = count;
            string key = KeyBindings.DisplayName(GameAction.Interact);
            switch (_kind)
            {
                case Kind.Wake: _text = count > 1 ? $"[{key}] Wake the Yeti ({count} hunters up here)" : $"[{key}] Wake the Yeti (alone: it will be hard)"; break;
                case Kind.Gone: _text = "The Yeti is gone. It will be back before long."; break;
                case Kind.TakeTrap: _text = $"[{key}] Take a jaw trap"; break;
                case Kind.Recharging: _text = count == 1 ? "Kill 1 more wolf or guardian for another jaw trap" : $"Kill {count} more wolves or guardians for another jaw trap"; break;
                case Kind.SetTrap: _text = $"[{key}] Set the jaw trap here (lure the Yeti onto it)"; break;
                case Kind.TakeBack: _text = $"[{key}] Take back your jaw trap"; break;
                case Kind.OnPyramid: _text = "Not on the pyramid: set your trap on the ice"; break;
            }
            return _text;
        }

        public static bool Interact()
        {
            switch (_kind)
            {
                case Kind.Wake: YetiRite.Request(RiteRequestKind.Wake); return true;
                case Kind.TakeTrap: YetiRite.Request(RiteRequestKind.TakeTrap); return true;
                case Kind.SetTrap: YetiRite.Request(RiteRequestKind.SetTrap); return true;
                case Kind.TakeBack: YetiRite.Request(RiteRequestKind.TakeBack); return true;
                default: return false;
            }
        }

        private static Kind Evaluate(out int count)
        {
            count = 0;
            RiteArena arena = RiteArena.Current;
            PlayerMotor me = PlayerMotor.Local;
            if (arena == null || me == null || !YetiRite.Enabled.Value) return Kind.None;
            PlayerHealth health = PlayerHealth.Local;
            if (health != null && health.Downed) return Kind.None;
            Vector3 feet = me.transform.position - Vector3.up * MovementCvars.Config.HullHalfExtents.Y;
            if (!arena.OnSummit(feet)) return Kind.None;
            bool atPyramid = arena.NearPyramid(feet, PyramidReach);
            switch (YetiRite.Phase)
            {
                case RitePhase.Dormant:
                    if (!atPyramid) return Kind.None;
                    count = OnTopCount(arena);
                    return Kind.Wake;
                case RitePhase.Fallen:
                    return atPyramid ? Kind.Gone : Kind.None;
            }
            if (!YetiRite.Active) return Kind.None;
            if (YetiRite.LocalCarrying)
            {
                if (!me.State.OnGround) return Kind.None;
                return arena.OverPyramid(feet, 0.6f) ? Kind.OnPyramid : Kind.SetTrap;
            }
            // Your own set trap within reach: take it back.
            var traps = YetiRite.Traps;
            for (int i = 0; i < traps.Count; i++)
                if (traps[i].Owner == me.OwnerId && traps[i].State == TrapState.Set && (traps[i].Position - feet).sqrMagnitude <= TrapReach * TrapReach)
                    return Kind.TakeBack;
            if (!atPyramid || YetiRite.LocalSet) return Kind.None;
            if (YetiRite.LocalKillsLeft > 0) { count = YetiRite.LocalKillsLeft; return Kind.Recharging; }
            return Kind.TakeTrap;
        }

        private static int OnTopCount(RiteArena arena)
        {
            int n = 0;
            var all = PlayerHealth.All;
            float hullY = MovementCvars.Config.HullHalfExtents.Y;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerHealth h = all[i];
                if (h == null || h.Downed || h.Motor == null) continue;
                if (arena.OnSummit(h.Motor.transform.position - Vector3.up * hullY)) n++;
            }
            return n;
        }
    }
}
