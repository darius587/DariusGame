using UnityEngine;

namespace Zhuzbai.Platformer
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class MenuSafeArea : MonoBehaviour
    {
        [SerializeField] private RectTransform cornerButtons = null;
        private RectTransform rect;
        private Rect previous;
        private Vector2Int previousSize;
        private float previousBannerHeight;
        private void Awake() => rect = (RectTransform)transform;
        private void LateUpdate()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size.x <= 0 || size.y <= 0) return;
            Rect safe = Screen.safeArea;
            float bannerHeight = AdService.Instance != null && gameObject.scene.name == "MainMenu" ? AdService.Instance.BannerHeight : 0;
            if (safe == previous && size == previousSize && bannerHeight == previousBannerHeight) return;
            Rect usable = safe;
            usable.yMin = Mathf.Max(usable.yMin, bannerHeight);
            ApplyAnchors(rect, usable, size);
            if (cornerButtons != null)
            {
                var position = cornerButtons.anchoredPosition;
                position.y = rect.rect.width < 760 ? -124 : -24;
                cornerButtons.anchoredPosition = position;
            }
            previous = safe;
            previousSize = size;
            previousBannerHeight = bannerHeight;
        }

        internal static void ApplyAnchors(RectTransform target, Rect safe, Vector2Int size)
        {
            // A view change can report a safe area from a different screen size.
            bool fitsScreen = safe.width > 0 && safe.height > 0 &&
                safe.xMin >= 0 && safe.yMin >= 0 && safe.xMax <= size.x && safe.yMax <= size.y;
            target.anchorMin = fitsScreen ? new Vector2(safe.xMin / size.x, safe.yMin / size.y) : Vector2.zero;
            target.anchorMax = fitsScreen ? new Vector2(safe.xMax / size.x, safe.yMax / size.y) : Vector2.one;
            target.offsetMin = target.offsetMax = Vector2.zero;
        }
    }
}
