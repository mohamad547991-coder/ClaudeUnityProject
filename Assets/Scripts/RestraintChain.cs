using UnityEngine;

namespace CuratorStudy
{
    [DefaultExecutionOrder(400)]
    public sealed class RestraintChain : MonoBehaviour
    {
        Transform left, right;
        Transform[] links;
        public void Configure(Transform a, Transform b, Transform[] chain)
        { left = a; right = b; links = chain; }

        void LateUpdate()
        {
            if (left == null || right == null || links == null) return;
            Vector3 direction = right.position - left.position;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.right, direction.normalized);
            for (int i = 0; i < links.Length; i++)
            {
                float t = (i + 1f) / (links.Length + 1f);
                links[i].SetPositionAndRotation(Vector3.Lerp(left.position, right.position, t) -
                    Vector3.up * Mathf.Sin(t * Mathf.PI) * .025f,
                    rotation * Quaternion.Euler(i % 2 * 90f, 0f, 0f));
            }
        }
    }
}
