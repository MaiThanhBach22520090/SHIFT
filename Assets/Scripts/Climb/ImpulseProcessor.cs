using Fusion.Addons.KCC;
using UnityEngine;

public class ImpulseProcessor : KCCProcessor
{
    public float ImpulseStrength;
    [SerializeField] private bool isSphere;
    [SerializeField] private AudioSource source;

    public override void OnEnter(KCC kcc, KCCData data)
    {
        if (WorldManager.Singleton && WorldManager.Singleton.IsFrozen) return;

        Vector3 impulseDirection;
        if (isSphere)
            impulseDirection = Vector3.Normalize(kcc.Collider.ClosestPoint(transform.position) - transform.position);
        else
            impulseDirection = transform.forward;

        // Clear dynamic velocity proportionaly to impulse direction
        kcc.SetDynamicVelocity(data.DynamicVelocity - Vector3.Scale(data.DynamicVelocity, impulseDirection.normalized));

        // Add impulse
        kcc.AddExternalImpulse(impulseDirection * ImpulseStrength);

        source.Play();

    }
}
