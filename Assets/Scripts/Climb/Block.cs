using Fusion;
using System.Collections.Generic;
using UnityEngine;

public class Block : NetworkBehaviour
{
    [SerializeField] private Collider boxCollider;
    [SerializeField] private List<MeshRenderer> visuals;
    [SerializeField] private ParticleSystem VFX;
    //[SerializeField] private AudioSource source;
    //[SerializeField] private AudioClip reappearSound;

    public int ReappearTick;
    private BlockManager blockManager;

    private void Start()
    {
        blockManager = GetComponentInParent<BlockManager>();
    }

    public void Disable()
    {
        blockManager.AddDisabled(this);
    }

    public void Hide(bool value)
    {
        boxCollider.enabled = !value;
        foreach (MeshRenderer meshRenderer in visuals)
        {
            meshRenderer.enabled = !value;
        }

        if (value)
        {
            //if (source) source.Play();
        }
        else
        {
            //if (source) source.PlayOneShot(reappearSound);
        }

        if (VFX) VFX.gameObject.SetActive(!value);
    }

    public void SetVisual(bool value)
    {
        foreach (MeshRenderer meshRenderer in visuals)
        {
            meshRenderer.enabled = value;
        }
    }

    public void SetCollider(bool value)
    {
        boxCollider.enabled = value;
    }

    public void SetTrigger(bool value)
    {
        boxCollider.isTrigger = value;
    }
}
