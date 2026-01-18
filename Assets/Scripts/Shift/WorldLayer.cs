using Fusion;
using System.Collections.Generic;

public class WorldLayer : NetworkBehaviour
{
    private List<Block> blocks = new List<Block>();
    private bool isActive = false;
    private bool collidersEnabled = true;

    public override void Spawned()
    {
        // Collect all blocks in children
        blocks.Clear();
        var blockComponents = GetComponentsInChildren<Block>(true);
        foreach (var component in blockComponents)
        {
            if (component != null)
            {
                blocks.Add(component);
            }
        }

        // Initially hide all blocks
        SetActive(false);
    }

    public void SetActive(bool active)
    {
        isActive = active;
        UpdateBlockStates();
    }

    public void SetCollider(bool enabled)
    {
        collidersEnabled = enabled;
        UpdateBlockStates();
    }

    private void UpdateBlockStates()
    {
        foreach (Block block in blocks)
        {
            if (block != null)
            {
                // Hide if not active
                block.Hide(!isActive);
                if (block.TryGetComponent<PushableBox>(out PushableBox box))
                {
                    box.SetKinematic(true);
                }
                if (isActive)
                {
                    if (collidersEnabled)
                    {
                        block.SetTrigger(false);
                        if (box) box.SetKinematic(false);

                    }
                    else
                    {
                        block.SetTrigger(true); // Allow player to pass through
                        if (box) box.SetKinematic(true);
                    }
                }
            }
        }
    }
}