using Fusion;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class WorldManager : NetworkBehaviour
{
    #region Serialized Fields
    [SerializeField] public int currentSceneIndex;

    [Header("World Lists")]
    [SerializeField] private List<WorldLayer> sharedWorlds = new List<WorldLayer>();
    [SerializeField] private List<WorldLayer> player1Worlds = new List<WorldLayer>();
    [SerializeField] private List<WorldLayer> player2Worlds = new List<WorldLayer>();

    [Header("Audio")]
    [SerializeField] private AudioClip switchSound;
    [SerializeField] private AudioClip freezeSound;
    private AudioSource source;

    [Header("Visual Effects")]
    [SerializeField] private Material freezeMaterial;

    [Header("Settings")]
    [SerializeField] private float switchCooldown = 1f;
    [SerializeField] public List<SceneProcessor> goalList = new List<SceneProcessor>();
    #endregion

    #region Networked Properties
    [Networked] public int ActiveSharedWorldIndex { get; private set; } = 0;
    [Networked] public int ActivePlayer1WorldIndex { get; private set; } = 0;
    [Networked] public int ActivePlayer2WorldIndex { get; private set; } = 0;
    [Networked] public NetworkBool IsFrozen { get; private set; }
    [Networked] private TickTimer SwitchCooldownTimer { get; set; }
    [Networked] private PlayerRef LastSwitcher { get; set; }

    [Networked, Capacity(2)]
    private NetworkArray<PlayerRef> AssignedPlayers => default;
    #endregion

    #region Public Properties
    public List<PlayerRef> Players { get; private set; } = new List<PlayerRef>();
    public List<WorldLayer> WorldLayers => sharedWorlds;
    public List<WorldLayer> Player1WorldLayers => player1Worlds;
    public List<WorldLayer> Player2WorldLayers => player2Worlds;
    #endregion

    #region Singleton
    private static WorldManager _singleton;
    public static WorldManager Singleton => _singleton;
    #endregion

    public int currentGoal;

    #region Unity Lifecycle
    public override void Spawned()
    {
        InitializeSingleton();
        InitializeVisualEffects();
        InitializeAllWorlds();
        AssignPlayersWithDelay();
        currentGoal = 0;
    }

    private void OnDestroy()
    {
        CleanupSingleton();
    }
    #endregion

    #region Initialization
    private void InitializeSingleton()
    {
        if (_singleton == null)
        {
            _singleton = this;
        }
        else
        {
            Runner.Despawn(Object);
            Debug.LogError("Multiple WorldManagers detected!");
        }

        source = GetComponent<AudioSource>();
    }

    private void InitializeVisualEffects()
    {
        if (freezeMaterial != null)
        {
            freezeMaterial.SetFloat("_Alpha", 0f);
        }
    }

    private void InitializeAllWorlds()
    {
        // Activate first world in each list
        ActivateWorldSet(sharedWorlds, 0);
        ActivateWorldSet(player1Worlds, 0);
        ActivateWorldSet(player2Worlds, 0);
    }


    private async void AssignPlayersWithDelay()
    {
        await Task.Delay(TimeSpan.FromSeconds(1));
        RefreshPlayerAssignments();
    }
    #endregion

    #region Player Management
    private void RefreshPlayerAssignments()
    {
        Players.Clear();

        if (PlayerManager.Singleton == null || PlayerManager.Singleton.Players.Count == 0)
            return;

        int index = 0;
        foreach (var playerEntry in PlayerManager.Singleton.Players)
        {
            Players.Add(playerEntry.Key);

            // Update networked array for player assignments
            if (index < AssignedPlayers.Length)
            {
                AssignedPlayers.Set(index, playerEntry.Key);
            }

            index++;

            if (index >= 2) break; // Only support 2 players
        }

        Debug.Log($"Assigned {Players.Count} players to world control");
    }

    public PlayerRef GetPlayerByIndex(int index)
    {
        if (index >= 0 && index < Players.Count)
            return Players[index];
        return default;
    }

    public bool IsPlayerAssigned(PlayerRef player, int expectedIndex)
    {
        return expectedIndex >= 0 && expectedIndex < Players.Count && Players[expectedIndex] == player;
    }
    #endregion

    #region Public API - World Switching
    public void RequestNextWorld(PlayerRef requester)
    {
        if (!CanSwitchWorld()) return;

        // Handle shared world switching
        if (sharedWorlds.Count > 0)
        {
            int nextSharedWorld = (ActiveSharedWorldIndex + 1) % sharedWorlds.Count;
            RPC_RequestSwitchWorld(requester, nextSharedWorld, WorldType.Shared);
        }

        // Handle player-specific world switching
        if (IsPlayerAssigned(requester, 0) && player1Worlds.Count > 0)
        {
            int nextPlayer1World = (ActivePlayer1WorldIndex + 1) % player1Worlds.Count;
            RPC_RequestSwitchWorld(requester, nextPlayer1World, WorldType.Player1);
        }
        else if (IsPlayerAssigned(requester, 1) && player2Worlds.Count > 0)
        {
            int nextPlayer2World = (ActivePlayer2WorldIndex + 1) % player2Worlds.Count;
            RPC_RequestSwitchWorld(requester, nextPlayer2World, WorldType.Player2);
        }
    }

    public void RequestPrevWorld(PlayerRef requester)
    {
        if (!CanSwitchWorld()) return;

        Debug.Log("Switch World");

        // Handle shared world switching
        if (sharedWorlds.Count > 0)
        {
            int prevSharedWorld = (ActiveSharedWorldIndex - 1 + sharedWorlds.Count) % sharedWorlds.Count;
            RPC_RequestSwitchWorld(requester, prevSharedWorld, WorldType.Shared);
        }

        // Handle player-specific world switching
        if (IsPlayerAssigned(requester, 0) && player1Worlds.Count > 0)
        {
            int prevPlayer1World = (ActivePlayer1WorldIndex - 1 + player1Worlds.Count) % player1Worlds.Count;
            RPC_RequestSwitchWorld(requester, prevPlayer1World, WorldType.Player1);
        }
        else if (IsPlayerAssigned(requester, 1) && player2Worlds.Count > 0)
        {
            int prevPlayer2World = (ActivePlayer2WorldIndex - 1 + player2Worlds.Count) % player2Worlds.Count;
            RPC_RequestSwitchWorld(requester, prevPlayer2World, WorldType.Player2);
        }
    }

    public void RequestFreezeWorld(PlayerRef requester)
    {
        RPC_RequestFreezeWorld(requester);
    }

    private bool CanSwitchWorld()
    {
        return SwitchCooldownTimer.ExpiredOrNotRunning(Runner);
    }

    public void RequestDisable(string gameObject)
    {
        RPC_DisableObject(gameObject);
    }

    #endregion

    #region RPC Handlers - Requests from Clients
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_RequestSwitchWorld(PlayerRef requester, int targetIndex, WorldType worldType)
    {
        if (!IsFrozen || !SwitchCooldownTimer.ExpiredOrNotRunning(Runner))
            return;

        SwitchCooldownTimer = TickTimer.CreateFromSeconds(Runner, switchCooldown);
        LastSwitcher = requester;

        switch (worldType)
        {
            case WorldType.Shared:
                if (IsValidIndex(sharedWorlds, targetIndex) && targetIndex != ActiveSharedWorldIndex)
                {
                    ActiveSharedWorldIndex = targetIndex;
                    RPC_OnSharedWorldSwitched(requester, targetIndex);
                }
                break;

            case WorldType.Player1:
                if (IsValidIndex(player1Worlds, targetIndex) && targetIndex != ActivePlayer1WorldIndex)
                {
                    ActivePlayer1WorldIndex = targetIndex;
                    RPC_OnPlayer1WorldSwitched(requester, targetIndex);
                }
                break;

            case WorldType.Player2:
                if (IsValidIndex(player2Worlds, targetIndex) && targetIndex != ActivePlayer2WorldIndex)
                {
                    ActivePlayer2WorldIndex = targetIndex;
                    RPC_OnPlayer2WorldSwitched(requester, targetIndex);
                }
                break;
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_RequestFreezeWorld(PlayerRef requester)
    {
        if (!SwitchCooldownTimer.ExpiredOrNotRunning(Runner) || PlayerManager.Singleton.CheckPlayerStuck())
            return;

        SwitchCooldownTimer = TickTimer.CreateFromSeconds(Runner, switchCooldown);
        IsFrozen = !IsFrozen;
        LastSwitcher = requester;

        RPC_OnWorldFrozen(requester, IsFrozen);
    }
    #endregion

    #region RPC Handlers - State Updates to Clients

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_OnSharedWorldSwitched(PlayerRef switcher, int newWorldIndex)
    {
        ActivateWorldSet(sharedWorlds, newWorldIndex);
        PlaySound(switchSound);
        ShowNotification(switcher, $"switched to Shared World {newWorldIndex + 1}");
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_OnPlayer1WorldSwitched(PlayerRef switcher, int newWorldIndex)
    {
        ActivateWorldSet(player1Worlds, newWorldIndex);
        PlaySound(switchSound);
        ShowNotification(switcher, $"switched to Player 1 World {newWorldIndex + 1}");
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_OnPlayer2WorldSwitched(PlayerRef switcher, int newWorldIndex)
    {
        ActivateWorldSet(player2Worlds, newWorldIndex);
        PlaySound(switchSound);
        ShowNotification(switcher, $"switched to Player 2 World {newWorldIndex + 1}");
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_OnWorldFrozen(PlayerRef freezer, bool frozen)
    {
        UpdateWorldColliders(!frozen);
        UpdateFreezeEffect(frozen);
        TogglePlayerMovement(frozen);
        if (IsFrozen) PlaySound(freezeSound);

        string state = frozen ? "FROZEN" : "UNFROZEN";
        ShowNotification(freezer, $"{state} the world");
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_DisableObject(string name)
    {
        GameObject target = GameObject.Find(name);
        if (target == null) return;
        target.SetActive(false);
    }

    #endregion

    #region World Management
    private void ActivateWorldSet(List<WorldLayer> worldSet, int activeIndex)
    {
        for (int i = 0; i < worldSet.Count; i++)
        {
            if (worldSet[i] != null)
            {
                worldSet[i].SetActive(i == activeIndex);
            }
        }
    }

    private void UpdateWorldColliders(bool enabled)
    {
        UpdateWorldCollider(sharedWorlds, ActiveSharedWorldIndex, enabled);
        UpdateWorldCollider(player1Worlds, ActivePlayer1WorldIndex, enabled);
        UpdateWorldCollider(player2Worlds, ActivePlayer2WorldIndex, enabled);
    }

    private void UpdateWorldCollider(List<WorldLayer> worldSet, int activeIndex, bool enabled)
    {
        if (IsValidIndex(worldSet, activeIndex) && worldSet[activeIndex] != null)
        {
            worldSet[activeIndex].SetCollider(enabled);
        }
    }

    private bool IsValidIndex(List<WorldLayer> worldSet, int index)
    {
        return index >= 0 && index < worldSet.Count;
    }
    #endregion

    #region Audio & Visual Effects
    private void PlaySound(AudioClip clip)
    {
        if (clip != null)
        {
            source.PlayOneShot(clip);
        }
    }

    private void UpdateFreezeEffect(bool frozen)
    {
        if (freezeMaterial != null)
        {
            freezeMaterial.SetFloat("_Alpha", frozen ? 0.1f : 0f);
        }
    }

    private void TogglePlayerMovement(bool frozen)
    {
        if (frozen)
        {
            PlayerManager.Singleton.FreezeAllPlayer();
            Debug.Log("World frozen");
        }
        else
        {
            PlayerManager.Singleton.UnFreezeAllPlayer();
            Debug.Log("World unfrozen");
        }
    }
    #endregion

    #region UI Notifications
    private void ShowNotification(PlayerRef player, string message)
    {
        string playerName = GetPlayerName(player);
        Debug.Log($"{playerName} {message}");
        // UIManager.Singleton?.ShowNotification($"{playerName} {message}");
    }

    private string GetPlayerName(PlayerRef player)
    {
        if (Runner.TryGetPlayerObject(player, out NetworkObject playerObj))
        {
            if (playerObj.TryGetComponent<Player>(out Player playerComponent))
            {
                return playerComponent.Name;
            }
        }
        return "Someone";
    }
    #endregion

    #region Cleanup
    private void CleanupSingleton()
    {
        if (_singleton == this)
        {
            _singleton = null;
        }
    }
    #endregion

    #region Helper Enums
    private enum WorldType : byte
    {
        Shared = 0,
        Player1 = 1,
        Player2 = 2
    }
    #endregion
}