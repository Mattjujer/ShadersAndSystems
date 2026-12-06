using UnityEngine;
using UnityEngine.InputSystem;

namespace ShadersAndSystems.Water
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class WaterDemoFloater : MonoBehaviour
    {
        public bool autopilot = true;
        public float thrust = 2.2f;
        Rigidbody body;
        Vector3 origin;
        Vector2 input;
        bool kick;

        void Awake() { body = GetComponent<Rigidbody>(); origin = transform.position; }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            input = new Vector2((keyboard.rightArrowKey.isPressed ? 1 : 0) - (keyboard.leftArrowKey.isPressed ? 1 : 0),
                (keyboard.upArrowKey.isPressed ? 1 : 0) - (keyboard.downArrowKey.isPressed ? 1 : 0));
            if (input.sqrMagnitude > 0) autopilot = false;
            if (keyboard.pKey.wasPressedThisFrame) autopilot = !autopilot;
            if (keyboard.spaceKey.wasPressedThisFrame) kick = true;
        }

        void FixedUpdate()
        {
            Vector3 acceleration = new Vector3(input.x, 0, input.y) * thrust;
            if (autopilot)
            {
                Vector3 target = origin + new Vector3(Mathf.Sin(Time.time * 0.38f) * 3.2f, 0, Mathf.Cos(Time.time * 0.38f) * 2.4f);
                Vector3 desired = Vector3.ClampMagnitude(new Vector3(target.x - transform.position.x, 0, target.z - transform.position.z), 1.9f);
                acceleration = Vector3.ClampMagnitude((desired - new Vector3(body.linearVelocity.x, 0, body.linearVelocity.z)) * 1.8f, thrust);
            }
            body.AddForce(acceleration, ForceMode.Acceleration);
            Vector3 flatVelocity = new Vector3(body.linearVelocity.x, 0, body.linearVelocity.z);
            if (flatVelocity.sqrMagnitude > 0.1f)
            {
                float yaw = Mathf.Atan2(flatVelocity.x, flatVelocity.z) * Mathf.Rad2Deg;
                body.AddTorque(Vector3.up * (Mathf.DeltaAngle(transform.eulerAngles.y, yaw) * 0.035f - body.angularVelocity.y * 0.8f), ForceMode.Acceleration);
            }
            if (kick)
            {
                body.AddForce((transform.forward * 2 + Vector3.up * 1.4f) * body.mass, ForceMode.Impulse);
                kick = false;
            }
        }
    }
}
