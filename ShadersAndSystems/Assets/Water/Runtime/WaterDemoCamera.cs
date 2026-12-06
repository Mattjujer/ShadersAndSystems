using UnityEngine;
using UnityEngine.InputSystem;

namespace ShadersAndSystems.Water
{
    /// <summary>Free camera for comparing the same scene above and below the surface.</summary>
    public sealed class WaterDemoCamera : MonoBehaviour
    {
        public float movementSpeed = 6;
        public float lookSensitivity = 0.12f;
        Vector3 initialPosition;
        Quaternion initialRotation;
        float yaw, pitch;

        void OnEnable()
        {
            initialPosition = transform.position;
            initialRotation = transform.rotation;
            ResetAngles();
        }

        void ResetAngles()
        {
            yaw = transform.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0, transform.eulerAngles.x);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                yaw += delta.x * lookSensitivity;
                pitch = Mathf.Clamp(pitch - delta.y * lookSensitivity, -85, 85);
                transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            }
            if (keyboard == null) return;
            Vector3 movement = new Vector3(
                (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                (keyboard.eKey.isPressed ? 1 : 0) - (keyboard.qKey.isPressed ? 1 : 0),
                (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
            float speed = movementSpeed * (keyboard.leftShiftKey.isPressed ? 3 : 1);
            transform.position += (transform.right * movement.x + Vector3.up * movement.y + transform.forward * movement.z).normalized * speed * Time.deltaTime;
            if (keyboard.rKey.wasPressedThisFrame)
            {
                transform.SetPositionAndRotation(initialPosition, initialRotation);
                ResetAngles();
            }
            if (keyboard.tabKey.wasPressedThisFrame)
            {
                Vector3 p = transform.position;
                p.y = p.y > 0 ? -2.5f : 3.2f;
                transform.position = p;
            }
        }

        void OnGUI()
        {
            GUI.color = new Color(1, 1, 1, 0.85f);
            GUI.Box(new Rect(16, Screen.height - 68, Mathf.Min(Screen.width - 32, 870), 52),
                "WASD camara | Q/E bajar/subir | Click derecho mirar | Shift rapido | Tab sumergirse | R reiniciar\n" +
                "Flechas: mover balsa | P: piloto automatico | Espacio: impulso y salto");
        }
    }
}
