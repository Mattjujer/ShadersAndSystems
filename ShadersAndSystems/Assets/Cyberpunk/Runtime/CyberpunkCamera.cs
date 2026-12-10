using UnityEngine;
using UnityEngine.InputSystem;

namespace ShadersAndSystems.Cyberpunk
{
    public sealed class CyberpunkCamera : MonoBehaviour
    {
        public float speed = 4;
        Vector3 initialPosition;
        Quaternion initialRotation;
        float yaw, pitch;
        void OnEnable() { initialPosition = transform.position; initialRotation = transform.rotation; Angles(); }
        void Angles() { yaw = transform.eulerAngles.y; pitch = Mathf.DeltaAngle(0, transform.eulerAngles.x); }
        void Update()
        {
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            { transform.SetPositionAndRotation(initialPosition, initialRotation); Angles(); }
            // Movement requires RMB so the opening composition remains still until the viewer explores.
            if (mouse == null || !mouse.rightButton.isPressed) return;
            var delta = mouse.delta.ReadValue();
            yaw += delta.x * 0.12f; pitch = Mathf.Clamp(pitch - delta.y * 0.12f, -80, 80);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            if (keyboard == null) return;
            Vector3 motion = new Vector3((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                (keyboard.eKey.isPressed ? 1 : 0) - (keyboard.qKey.isPressed ? 1 : 0),
                (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
            transform.position += (transform.rotation * motion).normalized * speed * (keyboard.leftShiftKey.isPressed ? 2.5f : 1) * Time.deltaTime;
        }
    }
}
