using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Oyuncu kontrolcusu: sag/sol hareket, ziplama, yakin dovus (melee) saldirisi,
/// block (hasar azaltma), hurt (sersemleme + geri itilme) ve olum.
///
/// Kontroller (Input System - klavye/fare):
///   Hareket : A / D  veya  Sol / Sag ok
///   Zipla   : Space, W veya Yukari ok
///   Saldir  : J  veya  Sol fare tusu
///   Block   : K, Sol Shift  veya  Sag fare tusu (basili tut)
///
/// Animator parametreleri (isimler birebir ayni olmali):
///   Speed (Float), VerticalVelocity (Float), IsGrounded (Bool), IsBlocking (Bool), IsDead (Bool),
///   Attack (Trigger), Hurt (Trigger), Die (Trigger)
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(HealthSystem))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 7f;
    [SerializeField] private float jumpForce = 14f;
    [Tooltip("Platformdan dustukten sonra hala ziplanabilen sure.")]
    [SerializeField] private float coyoteTime = 0.1f;
    [Tooltip("Yere degmeden hemen once basilan ziplamanin hatirlanma suresi.")]
    [SerializeField] private float jumpBufferTime = 0.1f;
    [Tooltip("Zipla tusu erken birakilirsa yukari hiz bu oranla carpilir (degisken zipla yuksekligi).")]
    [SerializeField, Range(0f, 1f)] private float jumpCutMultiplier = 0.5f;
    [Tooltip("Duserken yercekimi carpani (daha tok bir zipla hissi).")]
    [SerializeField, Min(1f)] private float fallGravityMultiplier = 1.6f;

    [Header("Ground Check")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private Vector2 groundCheckSize = new Vector2(0.5f, 0.1f);
    [SerializeField] private LayerMask groundLayer;

    [Header("Melee Attack")]
    [SerializeField] private Transform attackPoint;
    [SerializeField] private float attackRadius = 0.8f;
    [SerializeField] private float attackDamage = 20f;
    [Tooltip("Iki saldiri arasi minimum sure.")]
    [SerializeField] private float attackCooldown = 0.45f;
    [Tooltip("Saldiri basladiktan kac saniye sonra hasar verilir (animasyondaki vurus karesiyle esle).")]
    [SerializeField] private float attackHitDelay = 0.15f;
    [Tooltip("Saldiri animasyonunun toplam suresi (bu sure boyunca hareket yavaslar).")]
    [SerializeField] private float attackDuration = 0.4f;
    [SerializeField, Range(0f, 1f)] private float attackMoveMultiplier = 0.2f;
    [SerializeField] private LayerMask enemyLayers;

    [Header("Block")]
    [Tooltip("Block yaparken alinan hasar carpani (0 = tam engelleme, 0.2 = %80 azaltma).")]
    [SerializeField, Range(0f, 1f)] private float blockDamageMultiplier = 0.2f;
    [Tooltip("Sadece onden gelen saldirilari engelle.")]
    [SerializeField] private bool blockOnlyFromFront = true;
    [SerializeField, Range(0f, 1f)] private float blockMoveMultiplier = 0f;
    [SerializeField] private float blockKnockback = 3f;

    [Header("Hurt")]
    [SerializeField] private float hurtStunDuration = 0.35f;
    [SerializeField] private Vector2 hurtKnockback = new Vector2(6f, 5f);

    [Header("Visual")]
    [Tooltip("Sprite varsayilan olarak saga bakiyorsa isaretli birak.")]
    [SerializeField] private bool spriteFacesRight = true;

    [Header("Effects (opsiyonel - Particle adiminda baglanacak)")]
    [SerializeField] private ParticleSystem attackParticles;
    [SerializeField] private ParticleSystem hitParticlesPrefab;
    [SerializeField] private ParticleSystem blockParticles;

    // --- Animator parametre hash'leri ---
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int VerticalVelocityHash = Animator.StringToHash("VerticalVelocity");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int IsBlockingHash = Animator.StringToHash("IsBlocking");
    private static readonly int IsDeadHash = Animator.StringToHash("IsDead");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int HurtHash = Animator.StringToHash("Hurt");
    private static readonly int DieHash = Animator.StringToHash("Die");

    private Rigidbody2D rb;
    private HealthSystem health;
    private SafeAnimator anim;

    private float moveInput;
    private bool jumpHeld;
    private bool blockHeld;
    private float lastGroundedTime = -999f;
    private float lastJumpPressedTime = -999f;
    private float nextAttackTime;
    private float stunnedUntil;
    private float baseGravityScale;
    private bool lastHitBlocked;
    private Coroutine attackRoutine;

    private readonly List<Collider2D> hitBuffer = new List<Collider2D>();
    private readonly HashSet<HealthSystem> damagedThisSwing = new HashSet<HealthSystem>();

    public bool IsGrounded { get; private set; }
    public bool IsAttacking { get; private set; }
    public bool IsBlocking { get; private set; }
    public bool IsDead => health != null && health.IsDead;
    public bool IsStunned => Time.time < stunnedUntil;
    /// <summary>+1 = saga, -1 = sola bakiyor.</summary>
    public int FacingDirection { get; private set; } = 1;
    public HealthSystem Health => health;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<HealthSystem>();
        anim = new SafeAnimator(GetComponentInChildren<Animator>());
        baseGravityScale = rb.gravityScale;
    }

    private void OnEnable()
    {
        health.DamageFilter += FilterDamage;
        health.Damaged += OnDamaged;
        health.Died += OnDied;
    }

    private void OnDisable()
    {
        health.DamageFilter -= FilterDamage;
        health.Damaged -= OnDamaged;
        health.Died -= OnDied;
    }

    private void Update()
    {
        if (IsDead) return;

        ReadInput();
        CheckGround();

        bool canAct = !IsStunned;

        // Block: sadece yerdeyken ve saldirmiyorken
        IsBlocking = canAct && blockHeld && IsGrounded && !IsAttacking;

        if (canAct)
        {
            HandleJump();
            HandleFacing();
        }

        UpdateAnimator();
    }

    private void FixedUpdate()
    {
        // Gravity ayari (duserken daha hizli)
        rb.gravityScale = rb.linearVelocity.y < -0.01f ? baseGravityScale * fallGravityMultiplier : baseGravityScale;

        // Olu ya da sersemlemis iken hizi ezmiyoruz (knockback calissin)
        if (IsDead || IsStunned) return;

        float multiplier = 1f;
        if (IsBlocking) multiplier = blockMoveMultiplier;
        else if (IsAttacking && IsGrounded) multiplier = attackMoveMultiplier;

        rb.linearVelocity = new Vector2(moveInput * moveSpeed * multiplier, rb.linearVelocity.y);
    }

    // ---------------- Input ----------------

    private void ReadInput()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;

        float x = 0f;
        bool jumpPressed = false, jumpReleased = false, attackPressed = false;
        jumpHeld = false;
        blockHeld = false;

        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;

            jumpPressed = kb.spaceKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame;
            jumpReleased = kb.spaceKey.wasReleasedThisFrame || kb.wKey.wasReleasedThisFrame || kb.upArrowKey.wasReleasedThisFrame;
            jumpHeld = kb.spaceKey.isPressed || kb.wKey.isPressed || kb.upArrowKey.isPressed;

            attackPressed = kb.jKey.wasPressedThisFrame;
            blockHeld = kb.kKey.isPressed || kb.leftShiftKey.isPressed;
        }

        if (mouse != null)
        {
            attackPressed |= mouse.leftButton.wasPressedThisFrame;
            blockHeld |= mouse.rightButton.isPressed;
        }

        moveInput = x;

        if (jumpPressed) lastJumpPressedTime = Time.time;
        if (jumpReleased && rb.linearVelocity.y > 0f)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * jumpCutMultiplier);

        if (attackPressed) TryAttack();
    }

    private void CheckGround()
    {
        Vector2 point = groundCheck != null ? (Vector2)groundCheck.position : (Vector2)transform.position;
        IsGrounded = Physics2D.OverlapBox(point, groundCheckSize, 0f, groundLayer) != null && rb.linearVelocity.y <= 0.01f;
        if (IsGrounded) lastGroundedTime = Time.time;
    }

    // ---------------- Movement ----------------

    private void HandleJump()
    {
        bool buffered = Time.time - lastJumpPressedTime <= jumpBufferTime;
        bool coyote = Time.time - lastGroundedTime <= coyoteTime;

        if (buffered && coyote && !IsBlocking && !IsAttacking)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            lastJumpPressedTime = -999f;
            lastGroundedTime = -999f;
            IsGrounded = false;
        }
    }

    private void HandleFacing()
    {
        if (IsAttacking || IsBlocking) return; // saldiri/block sirasinda yon kilitli
        if (moveInput > 0.01f) SetFacing(1);
        else if (moveInput < -0.01f) SetFacing(-1);
    }

    private void SetFacing(int dir)
    {
        if (dir == FacingDirection) return;
        FacingDirection = dir;
        Vector3 s = transform.localScale;
        float sign = spriteFacesRight ? dir : -dir;
        s.x = Mathf.Abs(s.x) * sign;
        transform.localScale = s;
    }

    // ---------------- Attack ----------------

    private void TryAttack()
    {
        if (IsDead || IsStunned || IsAttacking || IsBlocking || Time.time < nextAttackTime) return;
        attackRoutine = StartCoroutine(AttackRoutine());
    }

    private IEnumerator AttackRoutine()
    {
        IsAttacking = true;
        nextAttackTime = Time.time + attackCooldown;
        anim.SetTrigger(AttackHash);

        yield return new WaitForSeconds(attackHitDelay);
        DoMeleeHit();

        float rest = Mathf.Max(0f, attackDuration - attackHitDelay);
        if (rest > 0f) yield return new WaitForSeconds(rest);

        IsAttacking = false;
        attackRoutine = null;
    }

    private void DoMeleeHit()
    {
        if (attackPoint == null) { Debug.LogWarning("PlayerController: Attack Point atanmamis!", this); return; }

        if (attackParticles != null) attackParticles.Play();

        var filter = new ContactFilter2D { useTriggers = true };
        filter.SetLayerMask(enemyLayers);
        hitBuffer.Clear();
        damagedThisSwing.Clear();
        Physics2D.OverlapCircle(attackPoint.position, attackRadius, filter, hitBuffer);

        foreach (var col in hitBuffer)
        {
            var target = col.GetComponentInParent<HealthSystem>();
            if (target == null || target == health || target.IsDead) continue;
            if (!damagedThisSwing.Add(target)) continue; // ayni hedefe tek vurus

            target.TakeDamage(attackDamage, transform.position);

            if (hitParticlesPrefab != null)
            {
                Vector2 hitPoint = col.ClosestPoint(attackPoint.position);
                var fx = Instantiate(hitParticlesPrefab, hitPoint, Quaternion.identity);
                fx.Play();
                Destroy(fx.gameObject, fx.main.duration + fx.main.startLifetime.constantMax);
            }
        }
    }

    private void CancelAttack()
    {
        if (attackRoutine != null) StopCoroutine(attackRoutine);
        attackRoutine = null;
        IsAttacking = false;
        anim.ResetTrigger(AttackHash);
    }

    // ---------------- Damage / Block / Death ----------------

    private float FilterDamage(float amount, Vector3 sourcePosition)
    {
        lastHitBlocked = false;
        if (!IsBlocking) return amount;

        if (blockOnlyFromFront)
        {
            float dx = sourcePosition.x - transform.position.x;
            bool fromFront = Mathf.Abs(dx) < 0.05f || Mathf.Sign(dx) == FacingDirection;
            if (!fromFront) return amount;
        }

        lastHitBlocked = true;
        return amount * blockDamageMultiplier;
    }

    private void OnDamaged(float amount, Vector3 sourcePosition)
    {
        if (health.CurrentHealth <= 0f) return; // olum OnDied icinde islenecek

        float dirAway = Mathf.Sign(transform.position.x - sourcePosition.x);
        if (Mathf.Approximately(dirAway, 0f)) dirAway = -FacingDirection;

        if (lastHitBlocked)
        {
            // Engellendi: hurt animasyonu yok, sadece hafif geri kayma
            rb.linearVelocity = new Vector2(dirAway * blockKnockback, rb.linearVelocity.y);
            stunnedUntil = Time.time + 0.1f;
            if (blockParticles != null) blockParticles.Play();
            return;
        }

        CancelAttack();
        IsBlocking = false;
        stunnedUntil = Time.time + hurtStunDuration;
        rb.linearVelocity = new Vector2(dirAway * hurtKnockback.x, hurtKnockback.y);
        anim.SetTrigger(HurtHash);
    }

    private void OnDied()
    {
        CancelAttack();
        IsBlocking = false;
        moveInput = 0f;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        anim.SetBool(IsBlockingHash, false);
        anim.SetBool(IsDeadHash, true);
        anim.SetTrigger(DieHash);
    }

    // ---------------- Animator ----------------

    private void UpdateAnimator()
    {
        float speed = (IsBlocking || IsStunned) ? 0f : Mathf.Abs(rb.linearVelocity.x);
        anim.SetFloat(SpeedHash, speed);
        anim.SetFloat(VerticalVelocityHash, rb.linearVelocity.y);
        anim.SetBool(IsGroundedHash, IsGrounded);
        anim.SetBool(IsBlockingHash, IsBlocking);
    }

    // ---------------- Gizmos ----------------

    private void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(groundCheck.position, groundCheckSize);
        }
        if (attackPoint != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(attackPoint.position, attackRadius);
        }
    }
}
