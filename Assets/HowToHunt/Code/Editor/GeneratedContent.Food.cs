using System.Collections.Generic;
using HowToHunt.Hunting;
using UnityEditor;

namespace HowToHunt.Editor
{
    /// <summary>
    /// What each catch is worth as food (owner, 2026-11-29: eat some prey to get health back; cooked over a camp fire
    /// it gives more and sells for more). Raw health per carcass; 0 = not food. Bigger animals feed more, small or
    /// bony ones less; butterflies aren't food. Cooked: x sv_cooked_heal.
    /// </summary>
    public static partial class GeneratedContent
    {
        private static readonly Dictionary<string, float> FoodHealth = new Dictionary<string, float>
        {
            { "prey.butterfly", 0f },
            { "prey.rabbit", 8f }, { "prey.jackrabbit", 8f }, { "prey.squirrel", 5f }, { "prey.fox", 8f },
            { "prey.deer", 18f }, { "prey.boar", 20f }, { "prey.coyote", 12f }, { "prey.old_bear", 40f },
            { "prey.lizard", 4f }, { "prey.scorpion", 3f }, { "prey.rattlesnake", 6f }, { "prey.coral_snake", 4f },
            { "prey.snow_hare", 9f }, { "prey.ptarmigan", 6f }, { "prey.mountain_goat", 20f }, { "prey.snow_fox", 8f },
            { "prey.grey_wolf", 14f }, { "prey.yeti", 45f }, { "prey.frost_wolf", 12f }, { "prey.ice_guardian", 0f },
        };

        private static void BuildFood()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:PreyDefinition", new[] { ContentDir + "/Prey" }))
            {
                var p = AssetDatabase.LoadAssetAtPath<PreyDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (p == null) continue;
                float food = FoodHealth.TryGetValue(p.Key, out float f) ? f : 0f;
                if (food == 0f && !FoodHealth.ContainsKey(p.Key)) UnityEngine.Debug.LogWarning($"[HowToHunt] {p.Key} has no food value (not edible)");
                p.FoodHealth = food;
                EditorUtility.SetDirty(p);
            }
        }
    }
}
