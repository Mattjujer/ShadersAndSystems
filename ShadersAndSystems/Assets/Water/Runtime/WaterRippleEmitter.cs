using UnityEngine;

namespace ShadersAndSystems.Water
{
    /// <summary>Distance/time-throttled wake emitter; also works with objects moved directly by Transform.</summary>
    [DisallowMultipleComponent]
    public sealed class WaterRippleEmitter : MonoBehaviour
    {
        public WaterSurface water;
        [Min(0.1f)] public float minimumInterval = 0.18f;
        [Min(0.1f)] public float minimumDistance = 0.28f;
        [Range(0, 0.12f)] public float strength = 0.09f;
        [Min(0.1f)] public float contactRadius = 0.6f;
        [Header("Toon splashes")]
        [Min(0.3f)] public float impactSpeedThreshold = 1.05f;
        [Min(0.2f)] public float spraySpeedThreshold = 1.6f;
        [Min(0.06f)] public float sprayInterval = 0.12f;
        Vector3 previousPosition, lastEmission;
        Vector3 lastWakePoint;
        float lastTime;
        Collider bodyCollider;
        Rigidbody body;
        bool touchingWater, initializedContact;
        float lastImpactTime, lastSprayTime;

        void OnEnable()
        {
            previousPosition = lastEmission = transform.position;
            lastTime = -10;
            bodyCollider = GetComponent<Collider>();
            body = GetComponent<Rigidbody>();
            touchingWater = initializedContact = false;
            lastImpactTime = lastSprayTime = -10;
        }

        void FixedUpdate()
        {
            Vector3 position = transform.position;
            if (!water || !water.isActiveAndEnabled) water = WaterSurface.FindSurface(position);
            Vector3 velocity = (position - previousPosition) / Mathf.Max(Time.fixedDeltaTime, 0.001f);
            previousPosition = position;
            if (!water || !water.ContainsXZ(position))
            {
                touchingWater = false;
                initializedContact = false;
                return;
            }
            water.SampleSurface(position, out float waterHeight, out Vector3 waterNormal, out Vector3 waterVelocity);
            Vector3 actualVelocity = body ? body.linearVelocity : velocity;
            Vector3 relativeVelocity = actualVelocity - waterVelocity;
            float bottom = bodyCollider ? bodyCollider.bounds.min.y : position.y - contactRadius;
            float gap = bottom - waterHeight;
            if (!initializedContact) { touchingWater = gap <= 0.025f; initializedContact = true; }
            if (gap > 0.12f) touchingWater = false;
            if (!touchingWater && gap <= 0.025f)
            {
                touchingWater = true;
                float closingSpeed = -Vector3.Dot(relativeVelocity, waterNormal);
                if (closingSpeed > impactSpeedThreshold && Time.time - lastImpactTime > 0.45f)
                {
                    Vector3 contact = new Vector3(position.x, waterHeight, position.z);
                    water.EmitRipple(contact, strength * Mathf.Clamp01(closingSpeed * 0.35f));
                    float radius = bodyCollider ? Mathf.Max(bodyCollider.bounds.extents.x, bodyCollider.bounds.extents.z) : contactRadius;
                    if (water.splashes) water.splashes.EmitImpact(contact, closingSpeed, Mathf.Clamp(radius, 0.15f, 1.5f));
                    lastImpactTime = Time.time;
                }
            }
            float relativePlanarSpeed = new Vector2(relativeVelocity.x, relativeVelocity.z).magnitude;
            if (touchingWater && relativePlanarSpeed > spraySpeedThreshold && Time.time - lastSprayTime >= sprayInterval)
            {
                if (water.splashes) water.splashes.EmitSpray(position, relativeVelocity, contactRadius);
                lastSprayTime = Time.time;
            }
            bool wet = Mathf.Abs(position.y - waterHeight) < contactRadius;
            if (!wet) return;
            Vector2 planarVelocity = new Vector2(velocity.x, velocity.z);
            if (planarVelocity.sqrMagnitude < 0.12f * 0.12f || Time.time - lastTime < minimumInterval) return;
            Vector2 distance = new Vector2(position.x - lastEmission.x, position.z - lastEmission.z);
            if (distance.sqrMagnitude < minimumDistance * minimumDistance) return;
            Vector3 direction = new Vector3(velocity.x, 0, velocity.z).normalized;
            Vector3 behind = position - direction * contactRadius * 1.2f;
            // Connected world-space segments retain the travelled path when steering or stopping.
            if (Time.time - lastTime > 1 || (behind - lastWakePoint).sqrMagnitude > 9)
                lastWakePoint = behind - direction * minimumDistance;
            water.EmitWake(lastWakePoint, behind, velocity,
                strength * Mathf.Clamp(planarVelocity.magnitude * 0.55f, 0.2f, 1), contactRadius * 0.8f);
            lastWakePoint = behind;
            lastEmission = position;
            lastTime = Time.time;
        }
    }
}
