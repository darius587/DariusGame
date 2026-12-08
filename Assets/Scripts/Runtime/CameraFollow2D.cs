using UnityEngine;

namespace Zhuzbai.Platformer
{
    [RequireComponent(typeof(Camera))]
    public sealed class CameraFollow2D : MonoBehaviour
    {
        [SerializeField] private Transform target = null;
        [SerializeField] private Vector2 offset = new Vector2(2, 1.5f);
        [SerializeField] private Vector2 minimum = new Vector2(8, 2.5f);
        [SerializeField] private Vector2 maximum = new Vector2(31, 3.5f);
        [SerializeField] private Vector2 horizontalWorldBounds = new Vector2(-1, 40);
        [SerializeField, Min(0.01f)] private float smoothTime = 0.15f;
        private Vector3 velocity;
        private Vector3 followPosition;
        private Camera view;
        private float shakeDuration;
        private float shakeRemaining;
        private float shakeAmplitude;
        private float shakePhase;

        private void Awake()
        {
            view = GetComponent<Camera>();
            followPosition = transform.position;
        }

        public void Shake(float amplitude, float seconds)
        {
            if (amplitude <= 0 || seconds <= 0) return;
            float currentAmplitude = shakeRemaining > 0 ? shakeAmplitude * shakeRemaining / shakeDuration : 0;
            if (currentAmplitude > amplitude) return;
            shakeAmplitude = amplitude;
            shakeRemaining = shakeDuration = seconds;
        }

        public void ClearShake()
        {
            if (shakeRemaining > 0) transform.position = followPosition;
            shakeRemaining = 0;
        }

        private void OnDisable() => ClearShake();

        internal void Recenter(Vector2 focus)
        {
            ClearShake();
            velocity = Vector3.zero;
            followPosition = DesiredPosition(focus);
            transform.position = followPosition;
        }

        private Vector2 HorizontalLimits()
        {
            float halfWidth = view.orthographicSize * view.aspect;
            float left = Mathf.Max(minimum.x, horizontalWorldBounds.x + halfWidth);
            return new Vector2(left, Mathf.Max(left, Mathf.Min(maximum.x, horizontalWorldBounds.y - halfWidth)));
        }

        private Vector3 DesiredPosition(Vector2 focus)
        {
            Vector2 limits = HorizontalLimits();
            return new Vector3(Mathf.Clamp(focus.x + offset.x, limits.x, limits.y),
                Mathf.Clamp(focus.y + offset.y, minimum.y, maximum.y), -10);
        }

        public Vector2 FrameCompletion(Vector2 focus)
        {
            Vector3 viewport = view.WorldToViewportPoint(focus);
            if (viewport.x < 0.1f || viewport.x > 0.9f || viewport.y < 0.12f || viewport.y > 0.82f)
            {
                followPosition = DesiredPosition(focus);
                velocity = Vector3.zero;
                transform.position = followPosition;
                viewport = view.WorldToViewportPoint(focus);
            }
            viewport.x = Mathf.Clamp(viewport.x, 0.1f, 0.9f);
            viewport.y = Mathf.Clamp(viewport.y, 0.12f, 0.82f);
            return view.ViewportToWorldPoint(viewport);
        }

        private void LateUpdate()
        {
            if (target == null || Time.deltaTime <= 0) return;
            Vector3 desired = DesiredPosition(target.position);
            followPosition = Vector3.SmoothDamp(followPosition, desired, ref velocity, smoothTime);
            Vector3 position = followPosition;
            shakeRemaining = Mathf.Max(0, shakeRemaining - Time.deltaTime);
            if (shakeRemaining > 0)
            {
                shakePhase = Mathf.Repeat(shakePhase + Time.deltaTime * 23, 1000);
                float envelope = Mathf.SmoothStep(0, 1, shakeRemaining / shakeDuration);
                Vector2 noise = new Vector2(Mathf.PerlinNoise(shakePhase, 3), Mathf.PerlinNoise(7, shakePhase)) * 2 - Vector2.one;
                Vector2 shake = Vector2.ClampMagnitude(noise, 1) * (shakeAmplitude * envelope);
                Vector2 limits = HorizontalLimits();
                position.x = Mathf.Clamp(position.x + shake.x, limits.x, limits.y);
                position.y = Mathf.Clamp(position.y + shake.y, minimum.y, maximum.y);
            }
            transform.position = position;
        }
    }
}
