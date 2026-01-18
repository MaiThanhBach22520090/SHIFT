using Fusion;
using System.Collections.Generic;
using UnityEngine;


public class GameLogic : NetworkBehaviour
{
    [SerializeField] private Transform spawnpoint;
    [SerializeField] private Transform spawnpointPivot;

    public void PreparePlayers()
    {
        float spacingAngle = 360f / PlayerManager.Singleton.Players.Count;
        spawnpointPivot.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        foreach (KeyValuePair<PlayerRef, Player> player in PlayerManager.Singleton.Players)
        {
            GetNextSpawnpoint(spacingAngle, out Vector3 position, out Quaternion rotation);
            player.Value.Teleport(position, rotation);
            player.Value.IsCaged = false;
            player.Value.ResetCooldowns();
            player.Value.gameObject.SetActive(true);
        }
    }

    public void GetNextSpawnpoint(float spacingAngle, out Vector3 position, out Quaternion rotation)
    {
        position = spawnpoint.position;
        rotation = spawnpoint.rotation;
        spawnpointPivot.Rotate(0f, spacingAngle, 0f);
    }
}
