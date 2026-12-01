using UnityEngine;

namespace Zhuzbai.Platformer
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class ExitGate : MonoBehaviour
    {
        private LevelSession session;
        private SpriteRenderer visual;
        private Color unlockedColor;
        private bool wasUnlocked;
        private void Start()
        {
            session = FindAnyObjectByType<LevelSession>();
            visual = GetComponent<SpriteRenderer>();
            if (visual != null) unlockedColor = visual.color;
        }
        private void Update()
        {
            if (session == null || session.Definition == null) return;
            bool unlocked = session.GateUnlocked;
            if (unlocked && !wasUnlocked && !session.Definition.CoinsOptional)
                AudioManager.Instance?.Play(GameSound.GateUnlock);
            wasUnlocked = unlocked;
            if (visual != null) visual.color = unlocked ? unlockedColor : new Color(0.45f, 0.45f, 0.55f);
        }
        private void OnTriggerEnter2D(Collider2D other)
        {
            TryFinish(other);
        }
        private void OnTriggerStay2D(Collider2D other) => TryFinish(other);
        private void TryFinish(Collider2D other)
        {
            var player = other.GetComponentInParent<PlayerFoundation>();
            if (player == null) return;
            var health = player.GetComponent<PlayerHealth>();
            if (session != null && health != null && !health.IsDead && !GameMenuController.IsGameplayBlocked)
                session.Complete(Vector2.Lerp(player.transform.position, transform.position, 0.5f));
        }
    }
}
