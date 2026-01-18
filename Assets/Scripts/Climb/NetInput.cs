using Fusion;
using UnityEngine;

public enum InputButton
{
    Jump,
    UseAbility,
    Grapple,
    Glide,
    NextWorld,
    PrevWorld,
    Freeze,
    CameraRight,
    CameraLeft,
}

public struct NetInput : INetworkInput
{
    public NetworkButtons Buttons;
    public Vector2 Direction;
    public Vector2 LookDelta;
    public AbilityMode AbilityMode;
}
