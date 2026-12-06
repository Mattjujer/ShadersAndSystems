using UnityEngine;
using UnityEngine.InputSystem;

namespace ShadersAndSystems.Sky
{
    public sealed class SkyDemoCamera : MonoBehaviour
    {
        public float speed = 18;
        Vector3 start;
        Quaternion rotation;
        float yaw, pitch;
        void OnEnable() { start = transform.position; rotation = transform.rotation; ResetAngles(); }
        void ResetAngles() { yaw = transform.eulerAngles.y; pitch = Mathf.DeltaAngle(0,transform.eulerAngles.x); }
        void Update()
        {
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue(); yaw += delta.x * 0.12f; pitch = Mathf.Clamp(pitch-delta.y*0.12f,-85,85);
                transform.rotation = Quaternion.Euler(pitch,yaw,0);
            }
            var k = Keyboard.current; if (k == null) return;
            Vector3 move = new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),
                (k.eKey.isPressed?1:0)-(k.qKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
            transform.position += (transform.right*move.x+Vector3.up*move.y+transform.forward*move.z).normalized
                * speed * (k.leftShiftKey.isPressed?3:1) * Time.deltaTime;
            if (k.rKey.wasPressedThisFrame) { transform.SetPositionAndRotation(start,rotation); ResetAngles(); }
        }
    }
}
