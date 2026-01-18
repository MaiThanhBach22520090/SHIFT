using Fusion;
using TMPro;
using UnityEngine;

public class Tutorial : NetworkBehaviour
{
    [SerializeField] private TextMeshProUGUI text;

    public override void FixedUpdateNetwork()
    {
        if (!WorldManager.Singleton.IsFrozen)
        {
            text.SetText("PRESS SHIFT TO FREEZE WORLD");
        }
        else
        {
            text.SetText("PRESS E/Q TO SHOW HIDDEN WORLDS OR SWAP BETWEEN THEM");
        }
    }
}
