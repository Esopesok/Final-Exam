using UnityEngine;

/// <summary>
/// Basit yumusak takip kamerasi (Cinemachine gerektirmez). Main Camera'ya eklenir.
/// Parallax etkisinin gorunmesi icin kameranin hareket etmesi gerekir.
/// </summary>
public class CameraFollow2D : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector2 offset = new Vector2(0f, 1.5f);
    [Tooltip("Ne kadar kucukse o kadar hizli takip eder.")]
    [SerializeField] private float smoothTime = 0.15f;

    [Header("Sinirlar (arena kenarlari)")]
    [SerializeField] private bool useBounds = false;
    [SerializeField] private Vector2 minPosition = new Vector2(-10f, 0f);
    [SerializeField] private Vector2 maxPosition = new Vector2(10f, 5f);

    private Vector3 velocity;

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 desired = new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z);
        if (useBounds)
        {
            desired.x = Mathf.Clamp(desired.x, minPosition.x, maxPosition.x);
            desired.y = Mathf.Clamp(desired.y, minPosition.y, maxPosition.y);
        }

        transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime);
    }

    private void OnDrawGizmosSelected()
    {
        if (!useBounds) return;
        Gizmos.color = Color.cyan;
        Vector3 center = new Vector3((minPosition.x + maxPosition.x) * 0.5f, (minPosition.y + maxPosition.y) * 0.5f, 0f);
        Vector3 size = new Vector3(maxPosition.x - minPosition.x, maxPosition.y - minPosition.y, 0f);
        Gizmos.DrawWireCube(center, size);
    }
}
