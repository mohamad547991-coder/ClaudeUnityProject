using UnityEngine;

namespace CuratorStudy
{
    // Head-relative movement with short collision steps and sliding along furniture.
    [DefaultExecutionOrder(100)]
    public class RoomLocomotion : MonoBehaviour
    {
        public bool SmoothEnabled = true;
        public float Speed = 1.25f;
        static readonly Collider[] overlaps = new Collider[64];

        void Update()
        {
            if (!SmoothEnabled || SessionMenu.IsOpen || !PlayerRig.IsXRRunning()) return;
            PlayerRig rig = PlayerRig.Instance;
            Vector2 input = rig.Left.Stick;
            if (input.magnitude < 0.2f) return;
            input = input.normalized * Mathf.InverseLerp(0.2f, 1f, Mathf.Min(input.magnitude, 1f));
            Vector3 direction = Quaternion.Euler(0f, rig.Cam.transform.eulerAngles.y, 0f) * new Vector3(input.x, 0f, input.y);
            Move(rig, direction * Speed * Mathf.Min(Time.deltaTime, 0.05f));
        }

        public static bool CanOccupy(Vector3 p)
        {
            if (!Teleporter.WalkArea.Contains(new Vector2(p.x, p.z))) return false;
            Vector3 floor = new Vector3(p.x, 0f, p.z);
            int count = Physics.OverlapCapsuleNonAlloc(floor + Vector3.up * 0.31f,
                floor + Vector3.up * 1.45f, 0.20f, overlaps, ~0, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length) return false;
            for (int i = 0; i < count; i++)
            {
                Collider c = overlaps[i];
                if (c.GetComponentInParent<Grabbable>() != null || c.GetComponentInParent<WorldButton>() != null) continue;
                return false;
            }
            return true;
        }

        public static void Move(PlayerRig rig, Vector3 displacement)
        {
            displacement.y = 0f;
            // Split long desktop frames as well, so movement cannot tunnel through a desk.
            int count = Mathf.Clamp(Mathf.CeilToInt(displacement.magnitude / 0.04f), 1, 100);
            Vector3 step = Vector3.ClampMagnitude(displacement, 4f) / count;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = rig.HeadPos;
                if (CanOccupy(p + step)) rig.TeleportTo(p + step);
                else
                {
                    Vector3 x = new Vector3(step.x, 0f, 0f), z = new Vector3(0f, 0f, step.z);
                    if (CanOccupy(p + x)) rig.TeleportTo(p + x);
                    if (CanOccupy(rig.HeadPos + z)) rig.TeleportTo(rig.HeadPos + z);
                }
            }
        }
    }
}
