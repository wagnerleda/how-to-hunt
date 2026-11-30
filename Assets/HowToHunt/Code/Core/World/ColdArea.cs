using System.Collections.Generic;
using UnityEngine;

namespace HowToHunt.Core
{
    /// <summary>
    /// A place where the cold kills (owner, 2026-11-30: "without a down jacket you freeze and die" in the Mountains).
    /// An axis-aligned box placed by the scene builder; the host's PlayerHealth asks <see cref="Contains"/> for every
    /// hunter. Not networked: every machine has the same areas.
    /// </summary>
    public sealed class ColdArea : MonoBehaviour
    {
        [SerializeField] private Bounds _area;

        private static readonly List<ColdArea> Registered = new List<ColdArea>(4);

        public void Configure(Bounds area) => _area = area;

        private void OnEnable() => Registered.Add(this);
        private void OnDisable() => Registered.Remove(this);

        /// <summary>Is this point inside any cold area?</summary>
        public static bool Contains(Vector3 point)
        {
            for (int i = 0; i < Registered.Count; i++)
                if (Registered[i]._area.Contains(point)) return true;
            return false;
        }
    }
}
