using System.Collections.Generic;
using UnityEngine;

namespace HowToHunt.Economy
{
    /// <summary>
    /// A camp's fire you can cook your catch on (owner, 2026-11-29): stand by it holding a carcass and press Interact.
    /// Cooked meat heals more when eaten and sells for more. Placed by the scene builder at every camp fire.
    /// </summary>
    public sealed class CookingFire : MonoBehaviour
    {
        [Tooltip("How close (metres) you must stand to cook on it.")]
        [SerializeField] private float _reach = 2.6f;

        private static readonly List<CookingFire> Registered = new List<CookingFire>();

        public void Configure(float reach) => _reach = reach;

        private void OnEnable() => Registered.Add(this);
        private void OnDisable() => Registered.Remove(this);

        /// <summary>A fire within reach of this point (plus slack), or null. Height counts half, like the stations.</summary>
        public static CookingFire Near(Vector3 point, float slack = 0f)
        {
            for (int i = 0; i < Registered.Count; i++)
            {
                CookingFire f = Registered[i];
                Vector3 d = f.transform.position - point;
                d.y *= 0.5f;
                float r = f._reach + slack;
                if (d.sqrMagnitude <= r * r) return f;
            }
            return null;
        }
    }
}
