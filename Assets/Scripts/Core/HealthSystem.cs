using System;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Player, Boss ve Minion'larin ortak kullandigi can sistemi.
/// - TakeDamage ile hasar alir, can 0'a inince Died olayini tetikler.
/// - "lives" > 1 ise can 0'a indiginde olmez; bir hak dusulur, can dolar ve LifeLost tetiklenir
///   (Boss Phase 2 icin kullanilacak).
/// - DamageFilter ile disaridan hasar degistirilebilir (Player'in block mekanigi).
/// - Hasar sonrasi kisa sureli dokunulmazlik (i-frames) destekler.
/// </summary>
public class HealthSystem : MonoBehaviour
{
    /// <summary>Gelen hasari degistiren fonksiyon. (hasar, kaynak pozisyonu) -> yeni hasar</summary>
    public delegate float DamageFilterHandler(float amount, Vector3 sourcePosition);

    [Header("Health")]
    [SerializeField, Min(1f)] private float maxHealth = 100f;
    [Tooltip("Kac 'can hakki' var. Player=1, Boss (Phase 2 icin)=2.")]
    [SerializeField, Min(1)] private int lives = 1;

    [Header("Damage")]
    [Tooltip("Hasar aldiktan sonra bu sure boyunca yeni hasar alinmaz (saniye).")]
    [SerializeField, Min(0f)] private float invulnerabilityDuration = 0f;
    [SerializeField] private bool debugLog = false;

    [Header("Inspector Events (UI vb. icin)")]
    public UnityEvent<float, float> onHealthChanged; // (current, max)
    public UnityEvent onDamaged;
    public UnityEvent onLifeLost;
    public UnityEvent onDeath;

    // Kod tarafi olaylar
    public event Action<float, float> HealthChanged;      // (current, max)
    public event Action<float, Vector3> Damaged;          // (uygulanan hasar, kaynak pozisyonu)
    public event Action<int> LifeLost;                    // kalan hak sayisi
    public event Action Died;

    /// <summary>Atanirsa her hasar bu fonksiyondan gecer (or. block ile azaltma).</summary>
    public DamageFilterHandler DamageFilter;

    public float CurrentHealth { get; private set; }
    public float MaxHealth => maxHealth;
    public float NormalizedHealth => maxHealth > 0f ? CurrentHealth / maxHealth : 0f;
    public int LivesRemaining { get; private set; }
    public bool IsDead { get; private set; }
    public bool IsInvulnerable => invulnerable || Time.time < invulnerableUntil;

    private float invulnerableUntil;
    private bool invulnerable;

    private void Awake()
    {
        LivesRemaining = lives;
        CurrentHealth = maxHealth;
    }

    private void Start()
    {
        // UI gibi dinleyicilerin baslangic degerini alabilmesi icin
        RaiseHealthChanged();
    }

    public void TakeDamage(float amount) => TakeDamage(amount, transform.position);

    public void TakeDamage(float amount, Vector3 sourcePosition)
    {
        if (IsDead || amount <= 0f || IsInvulnerable) return;

        if (DamageFilter != null)
            amount = Mathf.Max(0f, DamageFilter(amount, sourcePosition));

        if (invulnerabilityDuration > 0f)
            invulnerableUntil = Time.time + invulnerabilityDuration;

        if (amount > 0f)
        {
            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            RaiseHealthChanged();
        }

        if (debugLog) Debug.Log($"[{name}] {amount:0.#} hasar aldi. Can: {CurrentHealth:0.#}/{maxHealth}", this);

        Damaged?.Invoke(amount, sourcePosition);
        onDamaged?.Invoke();

        if (CurrentHealth <= 0f) HandleZeroHealth();
    }

    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f) return;
        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
        RaiseHealthChanged();
    }

    /// <summary>Dokunulmazligi elle ac/kapa (or. Boss faz gecisi sirasinda).</summary>
    public void SetInvulnerable(bool value) => invulnerable = value;

    /// <summary>Hemen oldurur (kalan haklari yok sayar).</summary>
    public void Kill()
    {
        if (IsDead) return;
        CurrentHealth = 0f;
        LivesRemaining = 0;
        RaiseHealthChanged();
        Die();
    }

    private void HandleZeroHealth()
    {
        LivesRemaining--;
        if (LivesRemaining > 0)
        {
            // Bir hak kaybedildi: can yeniden dolar (Boss Phase 2)
            CurrentHealth = maxHealth;
            RaiseHealthChanged();
            if (debugLog) Debug.Log($"[{name}] Bir hak kaybetti. Kalan: {LivesRemaining}", this);
            LifeLost?.Invoke(LivesRemaining);
            onLifeLost?.Invoke();
        }
        else
        {
            Die();
        }
    }

    private void Die()
    {
        IsDead = true;
        if (debugLog) Debug.Log($"[{name}] oldu.", this);
        Died?.Invoke();
        onDeath?.Invoke();
    }

    private void RaiseHealthChanged()
    {
        HealthChanged?.Invoke(CurrentHealth, maxHealth);
        onHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }
}
