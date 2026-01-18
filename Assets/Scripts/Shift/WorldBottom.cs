using Fusion;
using UnityEngine;

public class WorldBottom : NetworkBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        PlayerManager.Singleton.ReloadLevel(other);
    }
}
