using Fusion;
using Fusion.Addons.KCC;
using UnityEngine;

public class PushableBox : NetworkBehaviour
{
    [SerializeField] private Vector3 checkOffset = new Vector3(0, 0.5f, 0);

    private Rigidbody rb;

    public override void Spawned()
    {
        rb = GetComponent<Rigidbody>();
    }

    public bool CanBePushed()
    {
        // First check if there's a player on top
        if (IsPlayerOnTop())
        {
            return false;
        }

        // Additional checks (optional)
        if (rb.isKinematic)
        {
            return false;
        }

        return true;
    }

    private bool IsPlayerOnTop()
    {
        // Create a box or sphere check above the box
        Vector3 checkPosition = transform.position + checkOffset * transform.localScale.y;
        Vector3 halfExtents = new Vector3(transform.localScale.x * 0.5f, 0.5f, transform.localScale.z * 0.5f);
        Collider[] hits = Physics.OverlapBox(checkPosition, halfExtents, transform.rotation);

        foreach (var hit in hits)
        {
            if (hit.GetComponent<Player>() != null)
            {
                return true;
            }
        }

        return false;
    }

    // Optional: Visualize the check area in the editor
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Vector3 checkPosition = transform.position + checkOffset * transform.localScale.y;
        Vector3 halfExtents = new Vector3(transform.localScale.x * 1f, 0.5f, transform.localScale.z * 1f);
        Gizmos.DrawWireCube(checkPosition, halfExtents);
    }

    public void SetKinematic(bool kinematic)
    {
        if (rb != null)
        {
            rb.isKinematic = kinematic;
        }
    }

    public void Push(Vector3 direction, Player player)
    {
        player.TryGetComponent<KCC>(out KCC kcc);
        transform.Translate(direction * kcc.Data.RealSpeed * 0.5f * Runner.DeltaTime);
    }
}