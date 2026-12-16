using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Animator parametrelerini guvenli sekilde ayarlar: Animator Controller'da olmayan bir
/// parametre varsa sessizce atlanir (her karede "Parameter does not exist" uyarisi cikmaz).
/// Animator'u adim adim kurarken isimizi kolaylastirir.
/// </summary>
public class SafeAnimator
{
    private readonly Animator animator;
    private readonly HashSet<int> parameters = new HashSet<int>();
    private RuntimeAnimatorController cachedController;

    public Animator Animator => animator;

    public SafeAnimator(Animator animator)
    {
        this.animator = animator;
        Refresh();
    }

    private void Refresh()
    {
        parameters.Clear();
        cachedController = animator != null ? animator.runtimeAnimatorController : null;
        if (cachedController == null) return;
        foreach (var p in animator.parameters) parameters.Add(p.nameHash);
    }

    private bool Has(int hash)
    {
        if (animator == null) return false;
        if (animator.runtimeAnimatorController != cachedController) Refresh();
        return parameters.Contains(hash);
    }

    public void SetFloat(int hash, float value) { if (Has(hash)) animator.SetFloat(hash, value); }
    public void SetBool(int hash, bool value) { if (Has(hash)) animator.SetBool(hash, value); }
    public void SetTrigger(int hash) { if (Has(hash)) animator.SetTrigger(hash); }
    public void ResetTrigger(int hash) { if (Has(hash)) animator.ResetTrigger(hash); }
}
