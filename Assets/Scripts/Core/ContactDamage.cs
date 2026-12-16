using UnityEngine;

/// <summary>
/// Dokunana hasar veren basit bilesen. 1. Adim'da hurt/block/olum testi icin
/// kullanilir; ileride minyonlarin temas hasari icin de kullanacagiz.
/// Collider2D (Is Trigger acik ya da kapali) ile calisir.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class ContactDamage : MonoBehaviour
{
    [SerializeField] private float damage = 10f;
    [Tooltip("Ayni hedefe tekrar hasar vermeden once beklenecek sure.")]
    [SerializeField] private float damageInterval = 1f;
    [SerializeField] private LayerMask targetLayers = ~0;

    private float nextDamageTime;
    private HealthSystem ownHealth;

    private void Awake() => ownHealth = GetComponentInParent<HealthSystem>();

    private void OnTriggerStay2D(Collider2D other) => TryDamage(other);
    private void OnCollisionStay2D(Collision2D collision) => TryDamage(collision.collider);

    private void TryDamage(Collider2D other)
    {
        if (Time.time < nextDamageTime) return;
        if (ownHealth != null && ownHealth.IsDead) return;
        if ((targetLayers.value & (1 << other.gameObject.layer)) == 0) return;

        var target = other.GetComponentInParent<HealthSystem>();
        if (target == null || target == ownHealth || target.IsDead) return;

        target.TakeDamage(damage, transform.position);
        nextDamageTime = Time.time + damageInterval;
    }
}
