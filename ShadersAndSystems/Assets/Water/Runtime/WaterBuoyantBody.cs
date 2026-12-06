using UnityEngine;

namespace ShadersAndSystems.Water
{
    /// <summary>Five-point spring buoyancy on the same CPU/GPU wave function. Requires a collider on the body.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody))]
    public sealed class WaterBuoyantBody : MonoBehaviour
    {
        public WaterSurface water;
        [Tooltip("Half-width and half-length of the support points in local metres.")]
        public Vector2 footprint = new Vector2(0.5f, 0.5f);
        public float supportHeight = -0.25f;
        [Min(0.05f)] public float draft = 0.25f;
        [Range(0, 15)] public float verticalDamping = 7;
        [Range(0, 5)] public float waterDrag = 0.8f;
        [Range(0, 5)] public float angularDrag = 1.3f;
        [Range(0, 15)] public float uprightStability = 5;
        [Range(0, 1)] public float waveAlignment = 0.85f;
        [Range(0, 2)] public float flowInfluence = 0.9f;
        Rigidbody body;
        public bool IsSubmerged { get; private set; }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.centerOfMass = new Vector3(0, -0.25f, 0);
            body.maxAngularVelocity = 4;
        }

        void FixedUpdate()
        {
            if (!water || !water.isActiveAndEnabled) water = WaterSurface.FindSurface(transform.position);
            IsSubmerged = false;
            if (!water || body.isKinematic) return;
            float gravity = Physics.gravity.magnitude;
            int wet = 0;
            Vector3 surfaceNormal = Vector3.zero;
            for (int i = 0; i < 5; i++)
            {
                Vector3 local = i == 4 ? new Vector3(0, supportHeight, 0) :
                    new Vector3((i % 2 == 0 ? -1 : 1) * footprint.x, supportHeight, (i < 2 ? -1 : 1) * footprint.y);
                Vector3 point = transform.TransformPoint(local);
                if (!water.ContainsXZ(point)) continue;
                water.SampleSurface(point, out float height, out Vector3 normal, out Vector3 surfaceVelocity);
                float immersion = height - point.y;
                if (immersion <= 0) continue;
                wet++;
                surfaceNormal += normal;
                // Damp relative to the moving water, so gentle waves carry and rock the body.
                Vector3 velocity = body.GetPointVelocity(point) - surfaceVelocity * flowInfluence;
                float lift = Mathf.Clamp(gravity * immersion / Mathf.Max(draft, 0.05f) - velocity.y * verticalDamping,
                    -gravity, gravity * 4);
                Vector3 drag = -new Vector3(velocity.x, 0, velocity.z) * waterDrag * Mathf.Clamp01(immersion / draft);
                body.AddForceAtPosition((Vector3.up * lift + drag) * (body.mass / 5), point, ForceMode.Force);
            }
            IsSubmerged = wet > 0;
            if (wet > 0)
            {
                Vector3 targetUp = Vector3.Lerp(Vector3.up, surfaceNormal / wet, waveAlignment).normalized;
                body.AddTorque((Vector3.Cross(transform.up, targetUp) * uprightStability -
                    body.angularVelocity * angularDrag) * (wet / 5f), ForceMode.Acceleration);
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            for (int i = 0; i < 4; i++)
                Gizmos.DrawWireSphere(transform.TransformPoint(new Vector3((i % 2 == 0 ? -1 : 1) * footprint.x,
                    supportHeight, (i < 2 ? -1 : 1) * footprint.y)), 0.06f);
        }
    }
}
