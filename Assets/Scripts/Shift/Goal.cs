using Fusion;
using UnityEngine;

public class Goal : NetworkBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        PlayerManager.Singleton.LevelFinish(other);
    }
}
