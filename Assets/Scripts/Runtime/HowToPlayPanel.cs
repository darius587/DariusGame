using UnityEngine;
using UnityEngine.UI;

namespace Zhuzbai.Platformer
{
    public sealed class HowToPlayPanel : MonoBehaviour
    {
        [SerializeField] private Text objective = null;
        private void OnEnable()
        {
            var definition = FindAnyObjectByType<LevelDefinition>();
            if (objective != null && definition != null)
                objective.text = $"LEVEL {definition.LevelNumber} — {definition.LevelName.ToUpperInvariant()}\n\n{definition.Objective}";
            var goals = transform.Find("Goals");
            if (goals != null && definition != null)
                goals.GetComponent<Text>().text = definition.IsBossLevel ?
                    "Hit Shadow King with 15 energy blasts. Dodge aimed shots and jump over low waves in Phase 2. Retry restarts the fight. An available rewarded ad can revive you once." :
                    definition.Data != null && definition.Data.sceneName == "EnemyAI" ?
                    "Collect all three coins to open the exit. Break the Shooter's line of sight behind cover. Jump over the Charger or use the raised route." :
                    definition.CoinsOptional ?
                    "Reach the exit to finish the level. Collect optional coins to improve your score. Avoid falls, enemies, rocks, and bombs." :
                    "Collect the required coins and reach the unlocked exit.";
        }
    }
}
