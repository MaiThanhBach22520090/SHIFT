using Fusion.Addons.KCC;
using System.Collections;
using UnityEngine;

public class TeleportProcessor : KCCProcessor
{
    [SerializeField] private Transform Target;
    [SerializeField] private float exitCooldown = 0.5f; // Prevent immediate exit

    private float _lastTeleportTime = -1f;

    public override void OnEnter(KCC kcc, KCCData data)
    {
        if (kcc.TryGetComponent<Player>(out Player player) && !player.Teleported)
        {
            player.Teleported = true;
            Debug.Log("Teleported...");

            // Record teleport time
            _lastTeleportTime = Time.time;

            // Teleport
            kcc.SetPosition(Target.position);

            // Start delayed reset
            StartCoroutine(DelayedReset(player));
        }
    }

    public override void OnExit(KCC kcc, KCCData data)
    {
        // Prevent immediate exit after teleport
        if (Time.time - _lastTeleportTime < exitCooldown)
        {
            Debug.Log("Ignoring immediate exit after teleport");
            return;
        }

        if (kcc.TryGetComponent<Player>(out Player player))
        {
            player.Teleported = false;
        }
    }

    private IEnumerator DelayedReset(Player player)
    {
        yield return new WaitForSeconds(exitCooldown);
        player.Teleported = false;
        Debug.Log("Teleport cooldown ended");
    }

    public void Teleport(KCC kcc, Vector3 position)
    {
        kcc.SetPosition(position);
    }
}